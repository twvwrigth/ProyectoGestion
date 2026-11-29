using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Admin,Encargado,Vendedor,Cajero")]
public class IndexModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _autorizaciones;

    public IndexModel(MiApplicationDbContext context, AutorizacionService autorizaciones)
    {
        _context = context;
        _autorizaciones = autorizaciones;
    }

    public CajaTurno? CajaAbierta { get; set; }
    public List<MovimientoCaja> MovimientosTurno { get; set; } = new();
    public List<Venta> VentasTurno { get; set; } = new();

    // SCRUM-12 HU-19: pedido con adeudo que llega desde el tablero para liquidar en caja.
    public Pedido? PedidoALiquidar { get; set; }
    // SCRUM-23 HU-17: reparación lista que llega desde el tablero de
    // reparaciones para cobrar en caja.
    public Reparacion? ReparacionACobrar { get; set; }

    // Filtros del historial de ventas, copiados de Empleados: se ligan
    // por GET y se aplican en el servidor al enviar el formulario
    // (Buscar / Aplicar Filtros).
    [BindProperty(SupportsGet = true)]
    public string? BuscarCliente { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? FiltroEstadoVenta { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? FiltroFormaPagoVenta { get; set; }

    // Ventas del turno ya filtradas para el historial. Los saldos y el
    // corte usan VentasTurno (solo Activas), no esta lista.
    public List<Venta> VentasFiltradas { get; set; } = new();

    // Cancelaciones de venta ya aprobadas y vigentes, por folio: el motivo
    // ya está guardado en la autorización y no se vuelve a pedir.
    public Dictionary<int, Autorizacion> AutorizacionesAprobadasVenta { get; set; } = new();

    // Total de ventas del turno (activas y canceladas), para distinguir
    // "no hay ventas" de "ninguna coincide con los filtros".
    public int TotalVentasTurno { get; set; }

    public decimal TotalIngresosEfectivo { get; set; }
    public decimal TotalIngresosTarjeta { get; set; }
    public decimal TotalIngresosTransferencia { get; set; }
    public decimal TotalEntradasExtra { get; set; }
    public decimal TotalSalidasExtra { get; set; }
    public decimal EfectivoEsperadoEnCaja { get; set; }

    [BindProperty] public decimal FondoInicial { get; set; }
    [BindProperty] public string TipoMovimiento { get; set; } = "Entrada";
    [BindProperty] public decimal MontoMovimiento { get; set; }
    [BindProperty] public string MotivoMovimiento { get; set; } = string.Empty;

    // HU-03: autorización del encargado para retiros (Salida).
    [BindProperty] public int? IdAutorizacion { get; set; }
    [BindProperty] public string? UsuarioEncargado { get; set; }
    [BindProperty] public string? ClaveEncargado { get; set; }

    // Las cancelaciones y devoluciones NO son "movimientos extra": no se
    // listan en Movimientos Extra del Turno ni se suman en TotalSalidasExtra
    // (su efecto ya está en el neto de las ventas). Se reconocen por el
    // Motivo que les ponía el código que los creaba; las nuevas ya no
    // crean MovimientoCaja (decisión 6a: el reembolso no crea salida).
    private static bool EsMovimientoDeReembolso(MovimientoCaja m) =>
        (m.Motivo ?? "").StartsWith("Reembolso por") ||
        (m.Motivo ?? "").StartsWith("Cancelación de venta") ||
        (m.Motivo ?? "").StartsWith("Devolución de venta");

    // Neto que una venta aporta al saldo: total menos lo reembolsado.
    // Una cancelada vale 0 (su cobro se revirtió completo) y una
    // devuelta parcial aporta lo que quedó en caja.
    private static decimal NetoVenta(Venta v, Dictionary<int, decimal> reembolsos)
    {
        decimal reembolsado = v.Estado == "Cancelada"
            ? v.Total
            : (reembolsos.TryGetValue(v.FolioVenta, out var r) ? r : 0m);
        return Math.Max(0m, v.Total - reembolsado);
    }

    // Reparte el neto de cada venta activa entre Efectivo/Tarjeta/
    // Transferencia según sus filas PagoVenta (un pago Combinado se
    // reparte proporcionalmente, no se pierde). Si la venta no tiene
    // filas PagoVenta (ventas viejas), el neto cae en su FormaPago.
    private static (decimal efectivo, decimal tarjeta, decimal transferencia) NetosPorFormaPago(
        IEnumerable<Venta> ventas, Dictionary<int, decimal> reembolsos)
    {
        decimal efectivo = 0m, tarjeta = 0m, transferencia = 0m;
        foreach (var v in ventas)
        {
            decimal neto = NetoVenta(v, reembolsos);
            if (neto <= 0m)
                continue;

            var pagos = v.Pagos ?? new List<PagoVenta>();
            decimal totalPagos = pagos.Sum(p => p.Monto);
            if (totalPagos > 0m)
            {
                foreach (var p in pagos)
                {
                    decimal parte = decimal.Round(neto * p.Monto / totalPagos, 2);
                    if (p.FormaPago == "Efectivo") efectivo += parte;
                    else if (p.FormaPago == "Tarjeta") tarjeta += parte;
                    else if (p.FormaPago == "Transferencia") transferencia += parte;
                }
            }
            else if (v.FormaPago == "Efectivo") efectivo += neto;
            else if (v.FormaPago == "Tarjeta") tarjeta += neto;
            else if (v.FormaPago == "Transferencia") transferencia += neto;
        }
        return (efectivo, tarjeta, transferencia);
    }

    // SCRUM-12 HU-19 / SCRUM-23 HU-17: folioPedido y folioReparacion
    // opcionales, los mandan el tablero de pedidos / reparaciones.
    public async Task<IActionResult> OnGetAsync(int? folioPedido, int? folioReparacion)
    {
        if (User.IsInRole("Optometrista"))
            return RedirectToPage("/listaEspera");

        if (User.IsInRole("Laboratorista"))
            return RedirectToPage("/TrabajoLaboratorista");

        // SCRUM-12 HU-19: si viene un folio, cargar el pedido para mostrar su saldo a liquidar.
        if (folioPedido.HasValue)
        {
            PedidoALiquidar = await _context.Pedidos
                .Include(p => p.IdClienteNavigation)
                .FirstOrDefaultAsync(p => p.FolioPedido == folioPedido.Value);

            if (PedidoALiquidar == null)
            {
                TempData["ErrorMessage"] = $"No se encontró el pedido #{folioPedido.Value}.";
            }
            else if (PedidoALiquidar.SaldoPendiente <= 0)
            {
                TempData["ErrorMessage"] = $"El pedido #{PedidoALiquidar.FolioPedido} ya no tiene saldo pendiente.";
                PedidoALiquidar = null;
            }
        }

        // SCRUM-23 HU-17: si viene un folio de reparación, cargarla para
        // mostrar su cobro. Solo se cobra en estado "Lista".
        if (folioReparacion.HasValue)
        {
            ReparacionACobrar = await _context.Reparaciones
                .Include(r => r.IdClienteNavigation)
                .FirstOrDefaultAsync(r => r.FolioReparacion == folioReparacion.Value);

            if (ReparacionACobrar == null)
            {
                TempData["ErrorMessage"] = $"No se encontró la reparación #{folioReparacion.Value}.";
            }
            else if (ReparacionACobrar.Estado != "Lista")
            {
                TempData["ErrorMessage"] = $"La reparación #{ReparacionACobrar.FolioReparacion} no se puede cobrar porque está en '{ReparacionACobrar.Estado}'. Se cobra cuando esté 'Lista'.";
                ReparacionACobrar = null;
            }
            else if ((ReparacionACobrar.PrecioEstimado ?? 0) <= 0)
            {
                TempData["ErrorMessage"] = $"La reparación #{ReparacionACobrar.FolioReparacion} no tiene precio estimado para cobrar.";
                ReparacionACobrar = null;
            }
        }

        await CargarEstadoCajaAsync();

        // Cancelaciones ya aprobadas y vigentes (últimas 2 h): el modal de
        // cada venta muestra el motivo guardado y no lo vuelve a pedir.
        if (TryObtenerIdEmpleado(out int idEmp) && VentasFiltradas.Any())
        {
            var foliosRef = VentasFiltradas.Select(v => $"VTA-{v.FolioVenta}").ToList();
            var limite = DateTime.Now.AddHours(-2);
            var aprobadas = await _context.Autorizaciones
                .AsNoTracking()
                .Where(a => a.IdEmpleadoSolicita == idEmp
                         && a.TipoAccion == "CancelacionVenta"
                         && a.Estado == "Aprobada" && !a.Usada
                         && a.FechaResolucion != null && a.FechaResolucion >= limite
                         && foliosRef.Contains(a.FolioReferencia!))
                .OrderByDescending(a => a.FechaResolucion)
                .ToListAsync();
            AutorizacionesAprobadasVenta = aprobadas
                .GroupBy(a => a.FolioReferencia!)
                .ToDictionary(
                    g => int.Parse(g.Key.Substring("VTA-".Length)),
                    g => g.First());
        }

        return Page();
    }

    // Filtros del historial de ventas (copiado de Empleados): la
    // búsqueda es por cliente; "completada" = venta activa.
    private List<Venta> FiltrarVentas(IEnumerable<Venta>? ventas)
    {
        var lista = (ventas ?? Enumerable.Empty<Venta>()).ToList();
        if (!string.IsNullOrWhiteSpace(BuscarCliente))
        {
            var texto = BuscarCliente.Trim();
            lista = lista.Where(v => (v.IdClienteNavigation?.Nombre ?? "")
                .Contains(texto, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(FiltroEstadoVenta) && FiltroEstadoVenta != "todas")
        {
            lista = FiltroEstadoVenta == "completada"
                ? lista.Where(v => v.Estado == "Activa").ToList()
                : lista.Where(v => v.Estado.Equals(FiltroEstadoVenta, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(FiltroFormaPagoVenta) && FiltroFormaPagoVenta != "todas")
        {
            lista = lista.Where(v => v.FormaPago == FiltroFormaPagoVenta).ToList();
        }
        return lista;
    }

    private async Task CargarEstadoCajaAsync()
    {
        CajaAbierta = await _context.CajaTurno
            .AsNoTracking()
            .Include(c => c.IdEmpleadoNavigation)
            .FirstOrDefaultAsync(c => c.Estado == "Abierta");

        if (CajaAbierta == null)
            return;

        MovimientosTurno = await _context.MovimientoCaja
            .AsNoTracking()
            .Where(m => m.IdCajaTurno == CajaAbierta.IdCajaTurno)
            .OrderByDescending(m => m.Fecha)
            .ToListAsync();

        VentasTurno = await _context.Venta
            .AsNoTracking()
            .Include(v => v.IdClienteNavigation)
            .Include(v => v.IdProductoNavigation)
            .Include(v => v.DetallesVenta)
                .ThenInclude(d => d.IdProductoNavigation)
            .Include(v => v.Pagos)
            .Where(v => v.IdCajaTurno == CajaAbierta.IdCajaTurno)
            .OrderByDescending(v => v.FolioVenta)
            .ToListAsync();

        // Los saldos usan solo las ventas Activas y su NETO (total menos
        // lo reembolsado): una cancelada aporta $0 y una devuelta parcial
        // solo lo que quedó en caja. No se resta ningún MovimientoCaja de
        // reembolso: la decisión 6a los eliminó (el grupo 1 quita su
        // creación en Devoluciones) y, si quedara uno viejo, se excluye
        // de TotalSalidasExtra por su Motivo.
        TotalVentasTurno = VentasTurno.Count;
        VentasFiltradas = FiltrarVentas(VentasTurno);
        VentasTurno = VentasTurno.Where(v => v.Estado == "Activa").ToList();

        var folios = VentasTurno.Select(v => v.FolioVenta).ToList();
        var reembolsos = await _context.Devoluciones
            .AsNoTracking()
            .Where(d => folios.Contains(d.FolioVenta))
            .GroupBy(d => d.FolioVenta)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Monto));

        (TotalIngresosEfectivo, TotalIngresosTarjeta, TotalIngresosTransferencia) =
            NetosPorFormaPago(VentasTurno, reembolsos);

        TotalEntradasExtra = MovimientosTurno.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
        TotalSalidasExtra = MovimientosTurno
            .Where(m => m.Tipo == "Salida" && !EsMovimientoDeReembolso(m))
            .Sum(m => m.Monto);

        EfectivoEsperadoEnCaja = CajaAbierta.FondoInicial + TotalIngresosEfectivo + TotalEntradasExtra - TotalSalidasExtra;
    }

    public async Task<IActionResult> OnPostAbrirCajaAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        if (FondoInicial < 0m)
        {
            TempData["ErrorMessage"] = "El fondo inicial no puede ser negativo.";
            return RedirectToPage();
        }

        bool yaAbierta = await _context.CajaTurno.AnyAsync(c => c.Estado == "Abierta");
        if (yaAbierta)
        {
            TempData["ErrorMessage"] = "Ya existe una caja abierta en este momento.";
            return RedirectToPage();
        }

        _context.CajaTurno.Add(new CajaTurno
        {
            IdEmpleado = empleadoId,
            FechaApertura = DateTime.Now,
            FondoInicial = decimal.Round(FondoInicial, 2),
            Estado = "Abierta"
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Caja abierta con fondo inicial de ${FondoInicial:0.00}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRegistrarMovimientoAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "No hay ninguna caja abierta.";
            return RedirectToPage();
        }

        // IDX-4: solo el dueño del turno o un Admin/Encargado puede
        // registrar movimientos en esta caja.
        bool esAdminOEncargado = User.IsInRole("Admin") || User.IsInRole("Encargado");
        if (caja.IdEmpleado != empleadoId && !esAdminOEncargado)
        {
            TempData["ErrorMessage"] = "No tienes permisos para registrar movimientos en la caja de otro usuario.";
            return RedirectToPage();
        }

        if (MontoMovimiento <= 0m || string.IsNullOrWhiteSpace(MotivoMovimiento) || (TipoMovimiento != "Entrada" && TipoMovimiento != "Salida"))
        {
            TempData["ErrorMessage"] = "Ingresa un tipo, monto mayor a 0 y motivo válido.";
            return RedirectToPage();
        }

        // IDX-3 (HU-03): los retiros de efectivo (Salida) exigen
        // autorización del encargado y quedan en Bitacora. Las entradas
        // no la exigen.
        ResultadoAutorizacion? resAuth = null;
        if (TipoMovimiento == "Salida")
        {
            resAuth = await _autorizaciones.ValidarOConsumirAutorizacionAsync(
                idEmpleadoSolicita: empleadoId,
                esEncargadoActual: esAdminOEncargado,
                tipoAccion: "RetiroEfectivo",
                folioReferencia: $"CAJA-{caja.IdCajaTurno}",
                motivo: MotivoMovimiento.Trim(),
                detalle: $"Retiro de efectivo por ${MontoMovimiento:0.00}.",
                usuarioEncargado: UsuarioEncargado,
                contrasenaEncargado: ClaveEncargado,
                idAutorizacionPrevia: IdAutorizacion);

            if (!resAuth.Autorizado)
            {
                TempData["ErrorMessage"] = resAuth.Mensaje;
                return RedirectToPage();
            }
        }

        _context.MovimientoCaja.Add(new MovimientoCaja
        {
            IdCajaTurno = caja.IdCajaTurno,
            Tipo = TipoMovimiento,
            Monto = decimal.Round(MontoMovimiento, 2),
            Motivo = MotivoMovimiento.Trim(),
            Fecha = DateTime.Now
        });

        if (TipoMovimiento == "Salida")
        {
            _autorizaciones.RegistrarBitacoraSinGuardar(
                idEmpleado: empleadoId,
                idEncargado: resAuth!.IdEncargadoAutoriza ?? empleadoId,
                tipoAccion: "RetiroEfectivo",
                folioReferencia: $"CAJA-{caja.IdCajaTurno}",
                cambioRealizado: $"Retiro de efectivo por ${MontoMovimiento:0.00} de la caja #{caja.IdCajaTurno}. Motivo: {MotivoMovimiento.Trim()}",
                motivo: MotivoMovimiento.Trim());
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Movimiento de {TipoMovimiento.ToLower()} por ${MontoMovimiento:0.00} registrado.";
        return RedirectToPage();
    }

    // =========================================================================
    // SCRUM-12 HU-19: Liquidar el saldo pendiente de un pedido desde caja.
    // Crea la Venta ligada al pedido por el total del SaldoPendiente, deja el
    // saldo en 0 y marca el pedido como Entregado. La Venta ligada a la caja
    // abierta ES el movimiento de caja (el corte la suma en sus netos), por
    // eso NO se crea además un MovimientoCaja, que duplicaría el monto.
    // A diferencia del original, se crea también la fila PagoVenta: los
    // saldos v7 se calculan por Pagos y sin ella la liquidación contaría $0.
    // Al éxito redirige al TableroPedidos (contrato con el grupo 4).
    // =========================================================================
    public async Task<IActionResult> OnPostLiquidarPedidoAsync(int folioPedido, string formaPago)
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "No se pudo liquidar. No hay ninguna caja abierta.";
            return RedirectToPage();
        }

        bool esAdmin = User.IsInRole("Admin") || User.IsInRole("Encargado");
        if (caja.IdEmpleado != empleadoId && !esAdmin)
        {
            TempData["ErrorMessage"] = "No tienes permisos para liquidar pedidos en la caja de otro usuario.";
            return RedirectToPage(new { folioPedido });
        }

        var pedido = await _context.Pedidos.FindAsync(folioPedido);
        if (pedido == null)
        {
            TempData["ErrorMessage"] = $"No se encontró el pedido #{folioPedido}.";
            return RedirectToPage();
        }

        // No se liquida (ni se marca Entregado) un pedido que no esté
        // "Listo para entrega", aunque se llegue directo con ?folioPedido=N.
        if (pedido.Estado != "Listo para entrega")
        {
            TempData["ErrorMessage"] = $"El pedido #{pedido.FolioPedido} no se puede liquidar porque está en '{pedido.Estado}'. Solo se liquida cuando esté 'Listo para entrega'.";
            return RedirectToPage(new { folioPedido });
        }

        if (pedido.SaldoPendiente <= 0)
        {
            TempData["ErrorMessage"] = $"El pedido #{pedido.FolioPedido} ya no tiene saldo pendiente.";
            return RedirectToPage(new { folioPedido });
        }

        // La venta exige un producto (IdProducto NOT NULL). La liquidación no
        // vende un artículo, así que usa el producto genérico del script;
        // no descuenta existencias.
        var productoLiquidacion = await _context.Productos
            .FirstOrDefaultAsync(p => p.Nombre == "Liquidación pedido");
        if (productoLiquidacion == null)
        {
            TempData["ErrorMessage"] = "Falta el producto genérico 'Liquidación pedido' en el catálogo.";
            return RedirectToPage(new { folioPedido });
        }

        if (string.IsNullOrWhiteSpace(formaPago)) formaPago = "Efectivo";
        if (formaPago != "Efectivo" && formaPago != "Tarjeta" && formaPago != "Transferencia")
        {
            TempData["ErrorMessage"] = "Forma de pago no válida.";
            return RedirectToPage(new { folioPedido });
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var venta = new Venta
            {
                IdCliente = pedido.IdCliente,
                IdProducto = productoLiquidacion.IdProducto,
                Cantidad = 1,
                PrecioVenta = pedido.SaldoPendiente,
                Total = pedido.SaldoPendiente,
                IdCajaTurno = caja.IdCajaTurno,
                IdPedido = pedido.FolioPedido,
                Fecha = DateOnly.FromDateTime(DateTime.Today),
                IdEmpleado = empleadoId,
                FormaPago = formaPago
            };
            _context.Venta.Add(venta);
            await _context.SaveChangesAsync();

            _context.PagoVenta.Add(new PagoVenta
            {
                FolioVenta = venta.FolioVenta,
                FormaPago = formaPago,
                Monto = decimal.Round(pedido.SaldoPendiente, 2)
            });
            _context.Tickets.Add(new Ticket { FolioVenta = venta.FolioVenta });

            pedido.SaldoPendiente = 0;
            pedido.Estado = "Entregado";
            pedido.FechaEntregaReal = DateTime.Now;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} liquidado por ${venta.Total:0.00} ({formaPago}) y marcado como Entregado.";
            return RedirectToPage("/TableroPedidos");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"No se pudo liquidar el pedido: {ex.InnerException?.Message ?? ex.Message}";
        }

        return RedirectToPage(new { folioPedido });
    }

    // =========================================================================
    // SCRUM-23 HU-17: Cobrar una reparación lista en caja.
    // Crea la Venta por el PrecioEstimado, ligada a la caja abierta, y
    // marca la reparación como Entregada (ReparacionExito = true). Igual
    // que la liquidación: la Venta ES el movimiento de caja (sin
    // MovimientoCaja adicional) y se crea la fila PagoVenta para que los
    // saldos v7 la cuenten. Al éxito redirige a Reparaciones (contrato
    // con el grupo 4).
    // =========================================================================
    public async Task<IActionResult> OnPostCobrarReparacionAsync(int folioReparacion, string formaPago)
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "No se pudo cobrar. No hay ninguna caja abierta.";
            return RedirectToPage();
        }

        bool esAdmin = User.IsInRole("Admin") || User.IsInRole("Encargado");
        if (caja.IdEmpleado != empleadoId && !esAdmin)
        {
            TempData["ErrorMessage"] = "No tienes permisos para cobrar reparaciones en la caja de otro usuario.";
            return RedirectToPage(new { folioReparacion });
        }

        var reparacion = await _context.Reparaciones.FindAsync(folioReparacion);
        if (reparacion == null)
        {
            TempData["ErrorMessage"] = $"No se encontró la reparación #{folioReparacion}.";
            return RedirectToPage();
        }

        if (reparacion.Estado != "Lista")
        {
            TempData["ErrorMessage"] = $"La reparación #{reparacion.FolioReparacion} no se puede cobrar porque está en '{reparacion.Estado}'. Se cobra cuando esté 'Lista'.";
            return RedirectToPage(new { folioReparacion });
        }

        if ((reparacion.PrecioEstimado ?? 0) <= 0)
        {
            TempData["ErrorMessage"] = $"La reparación #{reparacion.FolioReparacion} no tiene precio estimado para cobrar.";
            return RedirectToPage(new { folioReparacion });
        }

        var productoReparacion = await _context.Productos
            .FirstOrDefaultAsync(pr => pr.Nombre == "Reparación");
        if (productoReparacion == null)
        {
            TempData["ErrorMessage"] = "Falta el producto genérico 'Reparación' en el catálogo.";
            return RedirectToPage(new { folioReparacion });
        }

        if (string.IsNullOrWhiteSpace(formaPago)) formaPago = "Efectivo";
        if (formaPago != "Efectivo" && formaPago != "Tarjeta" && formaPago != "Transferencia")
        {
            TempData["ErrorMessage"] = "Forma de pago no válida.";
            return RedirectToPage(new { folioReparacion });
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var venta = new Venta
            {
                IdCliente = reparacion.IdCliente,
                IdProducto = productoReparacion.IdProducto,
                Cantidad = 1,
                PrecioVenta = reparacion.PrecioEstimado!.Value,
                Total = reparacion.PrecioEstimado!.Value,
                IdCajaTurno = caja.IdCajaTurno,
                Fecha = DateOnly.FromDateTime(DateTime.Today),
                IdEmpleado = empleadoId,
                FormaPago = formaPago
            };
            _context.Venta.Add(venta);
            await _context.SaveChangesAsync();

            _context.PagoVenta.Add(new PagoVenta
            {
                FolioVenta = venta.FolioVenta,
                FormaPago = formaPago,
                Monto = decimal.Round(reparacion.PrecioEstimado!.Value, 2)
            });
            _context.Tickets.Add(new Ticket { FolioVenta = venta.FolioVenta });

            reparacion.Estado = "Entregada";
            reparacion.FechaEntrega = DateOnly.FromDateTime(DateTime.Today);
            reparacion.ReparacionExito = true;

            await _context.SaveChangesAsync();

            _context.HistorialReparacions.Add(new HistorialReparacion
            {
                FolioReparacion = reparacion.FolioReparacion,
                IdEmpleado = empleadoId,
                Estado = "Entregada",
                FechaCambio = DateTime.Now,
                Comentario = $"Cobrada en caja (venta #{venta.FolioVenta}, ${venta.Total:0.00} {formaPago})."
            });
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Reparación #{reparacion.FolioReparacion} cobrada por ${venta.Total:0.00} ({formaPago}) y marcada como Entregada.";
            return RedirectToPage("/Reparaciones");
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"No se pudo cobrar la reparación: {ex.InnerException?.Message ?? ex.Message}";
        }

        return RedirectToPage(new { folioReparacion });
    }

    // Cancelar una venta del turno. Acción sensible (HU-03): pasa por
    // autorización como en Devoluciones (ValidarOConsumirAutorizacionAsync
    // con usuario/clave/folio del encargado, o autorización directa si el
    // que cancela ya es Encargado/Admin) y queda en Bitacora.
    // La cancelación NO crea un MovimientoCaja de salida: no debe aparecer
    // en "Movimientos Extra del Turno" ni sumarse en TotalSalidasExtra. El
    // saldo queda correcto porque VentasTurno solo incluye ventas Activas:
    // al cancelarse, la venta deja de contar en los ingresos del turno.
    public async Task<IActionResult> OnPostCancelarVentaAsync(
        int folioVenta, string? motivo = null,
        string? usuarioEncargado = null, string? claveEncargado = null, int? idAutorizacion = null)
    {
        if (!TryObtenerIdEmpleado(out int idEmpleadoActual))
            return RedirectToPage("/login");

        var venta = await _context.Venta.FindAsync(folioVenta);
        if (venta == null)
        {
            TempData["ErrorMessage"] = "No se encontró la venta.";
            return RedirectToPage();
        }
        if (venta.Estado != "Activa")
        {
            TempData["ErrorMessage"] = "La venta ya no está activa (está cancelada o devuelta).";
            return RedirectToPage();
        }
        if (venta.IdPedido != null)
        {
            TempData["ErrorMessage"] = "La venta es de liquidación de un pedido y no se puede cancelar. Usa una devolución.";
            return RedirectToPage();
        }

        // Si la cancelación ya fue aprobada, el motivo está guardado en la
        // autorización: no se vuelve a pedir. Si no hay aprobada vigente,
        // el motivo es obligatorio (queda en la solicitud nueva).
        var authAprobada = await _autorizaciones.BuscarAprobadaVigenteAsync(
            idEmpleadoActual, "CancelacionVenta", $"VTA-{folioVenta}");
        string motivoFinal = !string.IsNullOrWhiteSpace(motivo)
            ? motivo.Trim()
            : authAprobada?.Motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(motivoFinal))
        {
            TempData["ErrorMessage"] = "El motivo de la cancelación es obligatorio.";
            return RedirectToPage();
        }

        var resAuth = await _autorizaciones.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: idEmpleadoActual,
            esEncargadoActual: User.IsInRole("Encargado") || User.IsInRole("Admin"),
            tipoAccion: "CancelacionVenta",
            folioReferencia: $"VTA-{folioVenta}",
            motivo: motivoFinal,
            detalle: $"Venta folio {folioVenta}",
            usuarioEncargado: usuarioEncargado,
            contrasenaEncargado: claveEncargado,
            idAutorizacionPrevia: idAutorizacion);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        var cajaAbierta = await _context.CajaTurno
            .FirstOrDefaultAsync(c => c.Estado == "Abierta" && c.FechaCierre == null);
        if (cajaAbierta == null)
        {
            TempData["ErrorMessage"] = "No hay una caja abierta para revertir el cobro. Abre la caja primero.";
            return RedirectToPage();
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            // Regresar al inventario TODOS los productos de la venta
            // (líneas de DetalleVenta). Si la venta no tiene líneas
            // (ventas viejas o de reparación), se usa el producto y la
            // cantidad de la venta como antes.
            var lineas = await _context.DetalleVenta
                .Where(d => d.FolioVenta == folioVenta)
                .ToListAsync();
            if (lineas.Any())
            {
                foreach (var linea in lineas)
                {
                    var prodLinea = await _context.Productos.FindAsync(linea.IdProducto);
                    if (prodLinea != null)
                    {
                        prodLinea.Existencia = (prodLinea.Existencia ?? 0) + linea.Cantidad;
                    }
                }
            }
            else
            {
                var producto = await _context.Productos.FindAsync(venta.IdProducto);
                if (producto != null)
                {
                    producto.Existencia = (producto.Existencia ?? 0) + venta.Cantidad;
                }
            }

            venta.Estado = "Cancelada";
            venta.MotivoCancelacion = motivoFinal;
            venta.FechaCancelacion = DateTime.Now;

            _autorizaciones.RegistrarBitacoraSinGuardar(
                idEmpleado: idEmpleadoActual,
                idEncargado: resAuth.IdEncargadoAutoriza ?? idEmpleadoActual,
                tipoAccion: "CancelacionVenta",
                folioReferencia: folioVenta.ToString(),
                cambioRealizado: $"Cancelación autorizada: {motivoFinal} (total ${venta.Total:0.00}, inventario restaurado).",
                motivo: motivoFinal);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = $"Venta folio {folioVenta} cancelada. Se revirtió el cobro y el inventario.";
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al cancelar: {ex.InnerException?.Message ?? ex.Message}";
        }
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}