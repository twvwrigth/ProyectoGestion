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

[Authorize(Roles = "Encargado,Vendedor")]
public class DevolucionesModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public DevolucionesModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Devolucion> DevolucionesHistorial { get; set; } = new();

    // Filtros del historial, copiados de Empleados: se ligan por GET y se aplican
    // en el servidor al enviar el formulario (Buscar / Aplicar Filtros).
    // La búsqueda cubre folio de venta, producto, motivo y quien la registró.
    [BindProperty(SupportsGet = true)]
    public string? BuscarDevolucion { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? FiltroFormaPagoDevolucion { get; set; }

    // Filtro nuevo: si la devolución fue de una venta o de un pedido
    // (cancelación con devolución del anticipo: la venta del anticipo
    // trae IdPedido).
    [BindProperty(SupportsGet = true)]
    public string? FiltroOrigen { get; set; }

    public bool HayFiltrosActivos =>
        !string.IsNullOrWhiteSpace(BuscarDevolucion) ||
        (!string.IsNullOrWhiteSpace(FiltroFormaPagoDevolucion) && FiltroFormaPagoDevolucion != "todas") ||
        (!string.IsNullOrWhiteSpace(FiltroOrigen) && FiltroOrigen != "todos");

    [BindProperty] public int FolioVenta { get; set; }
    [BindProperty] public string TipoOperacion { get; set; } = "CancelacionTotal";
    [BindProperty] public string Motivo { get; set; } = string.Empty;
    [BindProperty] public string MetodoReembolso { get; set; } = "Efectivo";
    [BindProperty] public decimal MontoReembolsado { get; set; }
    [BindProperty] public bool ReingresarInventario { get; set; } = true;
    [BindProperty] public int? IdProductoCambio { get; set; }

    // D1: líneas seleccionadas en el modal (checkbox + cantidad por línea).
    [BindProperty] public List<LineaDevolucion> Lineas { get; set; } = new();

    // D5 (decisión 5a): gate PuedeDevolver del original — la devolución exige
    // caja abierta Y que quien devuelve sea el dueño de la caja abierta
    // (CajaAbierta.IdEmpleado) o un Encargado/Admin. Sin eso, la vista muestra
    // la tarjeta de bloqueo y el servidor rechaza el POST.
    public CajaTurno? CajaAbierta { get; set; }
    public int CurrentUserId { get; set; }
    public bool EsAdminOEncargado { get; set; }
    public bool PuedeDevolver => CajaAbierta != null
        && (CajaAbierta.IdEmpleado == CurrentUserId || EsAdminOEncargado);

    // Una línea seleccionada para devolver en el formulario.
    public class LineaDevolucion
    {
        public int IdDetalleVenta { get; set; }
        public int Cantidad { get; set; }
    }

    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    public async Task OnGetAsync()
    {
        // D5: datos del gate (dueño de la caja abierta / encargado).
        if (TryObtenerIdEmpleado(out int empleadoActual))
        {
            CurrentUserId = empleadoActual;
            EsAdminOEncargado = User.IsInRole("Admin") || User.IsInRole("Encargado");
            CajaAbierta = await _context.CajaTurno
                .AsNoTracking()
                .Include(c => c.IdEmpleadoNavigation)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta");
        }

        var historialQuery = _context.Devoluciones
            .AsNoTracking()
            .Include(d => d.IdEmpleadoNavigation)
            .Include(d => d.IdEncargadoAutorizaNavigation)
            .Include(d => d.FolioVentaNavigation)
                .ThenInclude(v => v.IdProductoNavigation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(BuscarDevolucion))
        {
            var texto = BuscarDevolucion.Trim();
            var esFolio = int.TryParse(texto, out var folio);
            historialQuery = historialQuery.Where(d =>
                (esFolio && d.FolioVenta == folio) ||
                d.Motivo.Contains(texto) ||
                d.IdEmpleadoNavigation.Nombre.Contains(texto) ||
                d.IdEncargadoAutorizaNavigation != null && d.IdEncargadoAutorizaNavigation.Nombre.Contains(texto) ||
                d.FolioVentaNavigation.IdProductoNavigation.Nombre.Contains(texto));
        }
        if (!string.IsNullOrWhiteSpace(FiltroFormaPagoDevolucion) && FiltroFormaPagoDevolucion != "todas")
        {
            historialQuery = historialQuery.Where(d => d.FormaPagoDevolucion == FiltroFormaPagoDevolucion);
        }
        if (!string.IsNullOrWhiteSpace(FiltroOrigen) && FiltroOrigen != "todos")
        {
            if (FiltroOrigen == "pedido")
                historialQuery = historialQuery.Where(d => d.FolioVentaNavigation.IdPedido != null);
            else if (FiltroOrigen == "venta")
                historialQuery = historialQuery.Where(d => d.FolioVentaNavigation.IdPedido == null);
        }

        DevolucionesHistorial = await historialQuery
            .OrderByDescending(d => d.IdDevolucion)
            .Take(50)
            .ToListAsync();
    }

    // D1 (restaurado del original): buscar una venta por folio para la
    // devolución — devuelve la venta con sus líneas (DetalleVenta) para
    // elegir qué devolver y el monto sugerido.
    public async Task<JsonResult> OnGetBuscarVentaAsync(int folioVenta)
    {
        var venta = await _context.Venta
            .Include(v => v.IdClienteNavigation)
            .Include(v => v.IdProductoNavigation)
            .Include(v => v.DetallesVenta)
                .ThenInclude(d => d.IdProductoNavigation)
            .FirstOrDefaultAsync(v => v.FolioVenta == folioVenta);
        if (venta == null)
        {
            return new JsonResult(new { success = false, error = "No se encontró una venta con ese folio." });
        }
        if (venta.Estado != "Activa")
        {
            return new JsonResult(new { success = false, error = "La venta no está activa (está cancelada o ya devuelta)." });
        }
        if (venta.IdPedido != null)
        {
            return new JsonResult(new { success = false, error = "La venta es de liquidación de un pedido; para esos casos no aplica la devolución de venta." });
        }

        var lineas = venta.DetallesVenta.Select(d => new
        {
            idDetalleVenta = d.IdDetalleVenta,
            producto = d.IdProductoNavigation?.Nombre ?? "-",
            cantidad = d.Cantidad,
            precioUnitario = d.PrecioUnitario,
            subtotal = d.Subtotal - d.Descuento
        }).ToList();

        // Ventas sin líneas (reparaciones o ventas viejas): se muestra
        // el producto único de la venta como una sola línea.
        if (!lineas.Any())
        {
            lineas.Add(new
            {
                idDetalleVenta = 0,
                producto = venta.IdProductoNavigation?.Nombre ?? "-",
                cantidad = venta.Cantidad,
                precioUnitario = venta.PrecioVenta ?? (venta.Cantidad > 0 ? venta.Total / venta.Cantidad : venta.Total),
                subtotal = venta.Total
            });
        }

        return new JsonResult(new
        {
            success = true,
            venta = new
            {
                folioVenta = venta.FolioVenta,
                cliente = venta.IdClienteNavigation?.Nombre ?? "-",
                fecha = venta.Fecha.ToString("dd/MM/yyyy"),
                formaPago = venta.FormaPago,
                total = venta.Total,
                estado = venta.Estado,
                lineas
            }
        });
    }

    public async Task<IActionResult> OnPostProcesarDevolucionAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var venta = await _context.Venta
            .Include(v => v.DetallesVenta)
                .ThenInclude(d => d.IdProductoNavigation)
            .FirstOrDefaultAsync(v => v.FolioVenta == FolioVenta);

        if (venta == null)
        {
            TempData["ErrorMessage"] = "La venta indicada no existe.";
            return RedirectToPage();
        }

        // D4 (restaurado del original): solo ventas Activas, nunca de
        // liquidación de pedido, y monto mayor a $0.00.
        if (venta.Estado != "Activa")
        {
            TempData["ErrorMessage"] = "La venta no está activa (está cancelada o ya devuelta).";
            return RedirectToPage();
        }

        if (venta.IdPedido != null)
        {
            TempData["ErrorMessage"] = "La venta es de liquidación de un pedido; para esos casos no aplica la devolución de venta.";
            return RedirectToPage();
        }

        // Una devolución de $0 no se puede registrar.
        if (MontoReembolsado <= 0m || MontoReembolsado > venta.Total)
        {
            TempData["ErrorMessage"] = $"El monto a reembolsar debe estar entre $0.01 y ${venta.Total:0.00}.";
            return RedirectToPage();
        }

        // El tipo de operación lo define el monto: total de la venta =
        // cancelación total; menor = devolución parcial. Nunca se confía
        // en lo que trae el formulario.
        TipoOperacion = MontoReembolsado >= venta.Total ? "CancelacionTotal" : "DevolucionParcial";

        // Si esta devolución ya fue aprobada, el motivo está guardado en la
        // autorización: no se vuelve a pedir. Si no hay aprobada vigente,
        // el motivo es obligatorio (queda en la solicitud nueva).
        var authAprobada = await _authService.BuscarAprobadaVigenteAsync(
            empleadoId, $"Devolución / {TipoOperacion}", FolioVenta.ToString());
        string motivoFinal = !string.IsNullOrWhiteSpace(Motivo)
            ? Motivo.Trim()
            : authAprobada?.Motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(motivoFinal))
        {
            TempData["ErrorMessage"] = "Debes especificar el motivo de la devolución o cancelación.";
            return RedirectToPage();
        }

        // D1+D3: líneas seleccionadas y cantidad total devuelta. En
        // cancelación total se devuelve todo lo comprado; en parcial solo
        // las líneas marcadas (cada cantidad ≤ la comprada en esa línea).
        int cantidadCompradaTotal = venta.DetallesVenta.Any()
            ? venta.DetallesVenta.Sum(d => d.Cantidad)
            : venta.Cantidad;
        int cantidadTotal = cantidadCompradaTotal;
        var seleccionadas = new List<LineaDevolucion>();

        if (TipoOperacion != "CancelacionTotal")
        {
            seleccionadas = (Lineas ?? new List<LineaDevolucion>())
                .Where(l => l.Cantidad > 0)
                .ToList();
            if (!seleccionadas.Any())
            {
                TempData["ErrorMessage"] = "Selecciona al menos un producto para devolver (busca la venta por folio y marca sus líneas).";
                return RedirectToPage();
            }
            cantidadTotal = 0;
            foreach (var sel in seleccionadas)
            {
                if (sel.IdDetalleVenta == 0)
                {
                    // Línea única (venta sin DetalleVenta): se valida contra
                    // la cantidad de la venta.
                    if (sel.Cantidad > venta.Cantidad)
                    {
                        TempData["ErrorMessage"] = $"La cantidad a devolver no puede superar la comprada ({venta.Cantidad}).";
                        return RedirectToPage();
                    }
                }
                else
                {
                    var lineaVenta = venta.DetallesVenta.FirstOrDefault(d => d.IdDetalleVenta == sel.IdDetalleVenta);
                    if (lineaVenta == null)
                    {
                        TempData["ErrorMessage"] = "Una de las líneas seleccionadas no pertenece a esta venta.";
                        return RedirectToPage();
                    }
                    if (sel.Cantidad > lineaVenta.Cantidad)
                    {
                        TempData["ErrorMessage"] = $"La cantidad a devolver de {lineaVenta.IdProductoNavigation?.Nombre ?? "un producto"} no puede superar la comprada ({lineaVenta.Cantidad}).";
                        return RedirectToPage();
                    }
                }
                cantidadTotal += sel.Cantidad;
            }

            // No devolver dos veces las mismas unidades: lo ya devuelto en
            // parciales anteriores + lo de ahora no puede pasar de lo comprado.
            int yaDevuelto = await _context.Devoluciones
                .Where(d => d.FolioVenta == venta.FolioVenta)
                .SumAsync(d => (int?)d.CantidadDevuelta) ?? 0;
            if (yaDevuelto + cantidadTotal > cantidadCompradaTotal)
            {
                TempData["ErrorMessage"] = $"Ya se devolvieron {yaDevuelto} de {cantidadCompradaTotal} unidades de esta venta; solo quedan {cantidadCompradaTotal - yaDevuelto} por devolver.";
                return RedirectToPage();
            }
        }

        // D5 (decisión 5a): gate PuedeDevolver en el servidor — caja abierta
        // y dueño de la caja o Encargado/Admin (criterio exacto del original).
        var cajaAbierta = await _context.CajaTurno
            .Include(c => c.IdEmpleadoNavigation)
            .FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (cajaAbierta == null)
        {
            TempData["ErrorMessage"] = "No hay una caja abierta para devolver el dinero. Abre la caja primero.";
            return RedirectToPage();
        }
        if (cajaAbierta.IdEmpleado != empleadoId && !User.IsInRole("Encargado") && !User.IsInRole("Admin"))
        {
            TempData["ErrorMessage"] = $"La caja abierta pertenece a {cajaAbierta.IdEmpleadoNavigation?.Nombre ?? "otro empleado"}. Solo quien la abrió o el encargado puede hacer devoluciones.";
            return RedirectToPage();
        }

        var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: empleadoId,
            esEncargadoActual: User.IsInRole("Encargado"),
            tipoAccion: $"Devolución / {TipoOperacion}",
            folioReferencia: venta.FolioVenta.ToString(),
            motivo: motivoFinal,
            detalle: $"Venta #{venta.FolioVenta} - Reembolso: ${MontoReembolsado:0.00} ({MetodoReembolso})",
            usuarioEncargado: EncargadoUsuario,
            contrasenaEncargado: EncargadoContrasena,
            idAutorizacionPrevia: IdAutorizacionAprobada);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            if (TipoOperacion == "CancelacionTotal")
            {
                venta.Estado = "Cancelada";
            }
            // D3: si se devolvió todo lo comprado, la venta queda Devuelta.
            // (Si es parcial, la venta sigue Activa y la devolución queda
            // registrada aparte.)
            else if (cantidadTotal == cantidadCompradaTotal)
            {
                venta.Estado = "Devuelta";
            }

            // D2 (FIX COMPLETO, sustituye el parche mínimo de R1): el reingreso
            // de stock es solo de lo devuelto — en cancelación total, todas
            // las líneas; en parcial, solo las líneas seleccionadas.
            if (ReingresarInventario)
            {
                if (TipoOperacion == "CancelacionTotal")
                {
                    var prodIds = venta.DetallesVenta.Select(d => d.IdProducto).Distinct().ToList();
                    var prods = await _context.Productos.Where(p => prodIds.Contains(p.IdProducto)).ToDictionaryAsync(p => p.IdProducto);

                    foreach (var det in venta.DetallesVenta)
                    {
                        if (prods.TryGetValue(det.IdProducto, out var prod))
                        {
                            prod.Existencia += det.Cantidad;
                        }
                    }
                }
                else
                {
                    foreach (var sel in seleccionadas)
                    {
                        int idProducto = sel.IdDetalleVenta == 0
                            ? venta.IdProducto
                            : venta.DetallesVenta.First(d => d.IdDetalleVenta == sel.IdDetalleVenta).IdProducto;
                        var producto = await _context.Productos.FindAsync(idProducto);
                        if (producto != null)
                        {
                            producto.Existencia = (producto.Existencia ?? 0) + sel.Cantidad;
                        }
                    }
                }
            }

            // D6 (decisión 6a): YA NO se crea MovimientoCaja por el reembolso
            // (criterio del repo): las devoluciones no salen en Movimientos
            // Extra del turno y su efecto en el saldo está en el neto de la
            // venta (total menos lo reembolsado). El registro Devolucion queda
            // como comprobante del reembolso.

            var dev = new Devolucion
            {
                FolioVenta = venta.FolioVenta,
                IdEmpleado = empleadoId,
                IdEncargadoAutoriza = resAuth.IdEncargadoAutoriza,
                Motivo = motivoFinal,
                FormaPagoDevolucion = MetodoReembolso,
                Monto = decimal.Round(MontoReembolsado, 2),
                // D3: cantidad REAL devuelta (antes siempre era el total comprado).
                CantidadDevuelta = cantidadTotal,
                Estado = "Completada",
                IdAutorizacion = resAuth.IdAutorizacionUsada,
                Fecha = DateTime.Now
            };

            _context.Devoluciones.Add(dev);

            _authService.RegistrarBitacoraSinGuardar(
                idEmpleado: empleadoId,
                idEncargado: resAuth.IdEncargadoAutoriza ?? empleadoId,
                tipoAccion: TipoOperacion,
                folioReferencia: venta.FolioVenta.ToString(),
                cambioRealizado: $"{TipoOperacion} en Venta #{venta.FolioVenta}. Reembolso: ${MontoReembolsado:0.00} ({MetodoReembolso}). Unidades devueltas: {cantidadTotal}. Reingreso stock: {(ReingresarInventario ? "Sí" : "No")}.",
                motivo: motivoFinal);

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["SuccessMessage"] = $"Operación registrada correctamente sobre la venta #{venta.FolioVenta}.";
            return RedirectToPage();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al procesar la devolución: {ex.Message}";
            return RedirectToPage();
        }
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}