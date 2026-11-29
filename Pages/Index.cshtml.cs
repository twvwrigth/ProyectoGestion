using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System.Security.Claims;

namespace Proyecto.Pages
{
    // Aseguramos que Admin y Cajeros tengan acceso a la vista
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
        // SCRUM-12 HU-19: pedido con adeudo que llega desde el tablero para liquidar en caja.
        public Pedido? PedidoALiquidar { get; set; }
        // SCRUM-23 HU-17: reparación lista que llega desde el tablero de
        // reparaciones para cobrar en caja.
        public Reparacion? ReparacionACobrar { get; set; }
        public decimal TotalEntradas { get; set; }
        public decimal TotalSalidas { get; set; }
        public decimal SaldoActual { get; set; }
        
        public int CurrentUserId { get; set; }
        // Propiedad para saber si es administrador y enviarlo a la vista
        public bool EsAdminOEncargado { get; set; }

        // Las cancelaciones y devoluciones NO son "movimientos extra": no se
        // listan en Movimientos Extra del Turno ni se suman en TotalSalidas
        // (su efecto ya está en el neto de las ventas). Se reconocen por el
        // Motivo que les ponía el código que los creaba; las nuevas ya no
        // crean MovimientoCaja.
        private static bool EsMovimientoDeReembolso(MovimientoCaja m) =>
            (m.Motivo ?? "").StartsWith("Cancelación de venta") ||
            (m.Motivo ?? "").StartsWith("Devolución de venta");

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
        // corte usan CajaAbierta.Ventas completo, no esta lista.
        public List<Venta> VentasFiltradas { get; set; } = new();

        // Neto que una venta aporta al saldo: total menos lo reembolsado.
        // Una cancelada vale 0 (su cobro se revirtió completo) y una
        // devuelta parcial aporta lo que quedó en caja.
        private static decimal NetoVenta(Venta v, Dictionary<int, decimal> reembolsos)
        {
            decimal reembolsado = v.Estado == "Cancelada"
                ? v.Total
                : (reembolsos.TryGetValue(v.FolioVenta, out var r) ? r : 0m);
            return v.Total - reembolsado;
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

        [BindProperty] public decimal FondoInicial { get; set; }
        [BindProperty] public string TipoMovimiento { get; set; } = "";
        [BindProperty] public decimal MontoMovimiento { get; set; }
        [BindProperty] public string MotivoMovimiento { get; set; } = "";

        // HU-03: autorización del encargado para retiros (Salida).
        [BindProperty] public int? IdAutorizacion { get; set; }
        [BindProperty] public string? UsuarioEncargado { get; set; }
        [BindProperty] public string? ClaveEncargado { get; set; }

        // SCRUM-12 HU-19: folioPedido opcional, lo manda el tablero cuando el pedido adeuda.
        public async Task<IActionResult> OnGetAsync(int? folioPedido, int? folioReparacion)
        {
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(claimId)) return RedirectToPage("/Login");

            CurrentUserId = int.Parse(claimId);
            EsAdminOEncargado = User.IsInRole("Admin") || User.IsInRole("Encargado");

            CajaAbierta = await _context.CajaTurno
                .Include(c => c.MovimientoCajas)
                .Include(c => c.IdEmpleadoNavigation) 
                .Include(c => c.Ventas)
                    .ThenInclude(v => v.IdClienteNavigation)
                .Include(c => c.Ventas)
                    .ThenInclude(v => v.IdProductoNavigation)
                .Include(c => c.Ventas)
                    .ThenInclude(v => v.DetallesVenta)
                        .ThenInclude(d => d.IdProductoNavigation)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta");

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

            // Calculamos saldos si es el dueño de la caja O si es Admin/Encargado
            if (CajaAbierta != null && (CajaAbierta.IdEmpleado == CurrentUserId || EsAdminOEncargado))
            {
                // Reembolsos por folio (suma de las Devoluciones de cada venta).
                // Las ventas aportan su NETO: una devuelta parcial solo aporta
                // lo que quedó en caja, y una cancelada no aporta nada.
                var folios = CajaAbierta.Ventas.Select(v => v.FolioVenta).ToList();
                var reembolsos = await _context.Devoluciones
                    .Where(d => folios.Contains(d.FolioVenta))
                    .GroupBy(d => d.FolioVenta)
                    .ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Monto));

                decimal VentasActuales = 0;
                foreach (var v in CajaAbierta.Ventas)
                {
                    if (v.FormaPago == "Efectivo")
                    {
                        VentasActuales += NetoVenta(v, reembolsos);
                    }
                }
                TotalEntradas = CajaAbierta.MovimientoCajas.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
                // "Movimientos extra" son solo los manuales: cancelaciones y
                // devoluciones no se listan ni se suman aquí.
                TotalSalidas = CajaAbierta.MovimientoCajas
                    .Where(m => m.Tipo == "Salida" && !EsMovimientoDeReembolso(m))
                    .Sum(m => m.Monto);
                SaldoActual = CajaAbierta.FondoInicial + TotalEntradas - TotalSalidas + VentasActuales;
            }

            // Historial de ventas filtrado (como en Empleados). Solo afecta
            // a la tabla; los saldos usan todas las ventas del turno.
            VentasFiltradas = FiltrarVentas(CajaAbierta?.Ventas);

            return Page();
        }

        public async Task<IActionResult> OnPostAbrirCajaAsync()
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var cajaExistente = await _context.CajaTurno
                .Include(c => c.IdEmpleadoNavigation)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta");

            if (cajaExistente != null)
            {
                string responsable = cajaExistente.IdEmpleadoNavigation?.Nombre ?? "otro empleado";
                TempData["ErrorMessage"] = $"Ya existe una caja abierta en el sistema por {responsable}. Debe realizarse el corte antes de abrir una nueva.";
                return RedirectToPage();
            }

            var nuevaCaja = new CajaTurno
            {
                IdEmpleado = empleadoId,
                FechaApertura = DateTime.Now,
                FondoInicial = FondoInicial,
                Estado = "Abierta"
            };

            _context.CajaTurno.Add(nuevaCaja);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Caja abierta exitosamente.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostRegistrarMovimientoAsync()
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");

            if (caja != null)
            {
                bool esAdmin = User.IsInRole("Admin") || User.IsInRole("Encargado");
                
                // Bloqueo solo si NO es el dueño Y TAMPOCO es administrador
                if (caja.IdEmpleado != empleadoId && !esAdmin)
                {
                    TempData["ErrorMessage"] = "No tienes permisos para registrar movimientos en la caja de otro usuario.";
                    return RedirectToPage();
                }

                // HU-03: los retiros de efectivo (Salida) exigen autorización del
                // encargado y quedan en Bitacora. Las entradas no la exigen.
                Autorizacion? aut = null;
                if (TipoMovimiento == "Salida")
                {
                    if (MontoMovimiento <= 0)
                    {
                        TempData["ErrorMessage"] = "El monto del retiro debe ser mayor a $0.00.";
                        return RedirectToPage();
                    }
                    var (autorizado, autRes, mensaje) = await _autorizaciones.ResolverOSolicitarAsync(
                        User, empleadoId, AutorizacionService.Acciones.RetiroEfectivo, $"CAJA-{caja.IdCajaTurno}",
                        IdAutorizacion, UsuarioEncargado, ClaveEncargado,
                        MotivoMovimiento, $"Retiro de efectivo por ${MontoMovimiento:0.00}.");
                    if (!autorizado)
                    {
                        TempData["ErrorMessage"] = mensaje;
                        return RedirectToPage();
                    }
                    aut = autRes;
                }

                var movimiento = new MovimientoCaja
                {
                    IdCajaTurno = caja.IdCajaTurno,
                    Tipo = TipoMovimiento,
                    Monto = MontoMovimiento,
                    Motivo = MotivoMovimiento,
                    Fecha = DateTime.Now
                };

                _context.MovimientoCaja.Add(movimiento);
                await _context.SaveChangesAsync();

                if (TipoMovimiento == "Salida")
                {
                    await _autorizaciones.CerrarAutorizacionAsync(aut, empleadoId,
                        AutorizacionService.Acciones.RetiroEfectivo, $"CAJA-{caja.IdCajaTurno}",
                        MotivoMovimiento,
                        $"Retiro de efectivo por ${MontoMovimiento:0.00} de la caja #{caja.IdCajaTurno}. Motivo: {MotivoMovimiento}");
                }

                TempData["SuccessMessage"] = "Movimiento registrado correctamente.";
            }
            else
            {
                TempData["ErrorMessage"] = "No se pudo registrar. No hay ninguna caja abierta.";
            }

            return RedirectToPage();
        }

        // =========================================================================
        // SCRUM-12 HU-19: Liquidar el saldo pendiente de un pedido desde caja.
        // Crea la Venta ligada al pedido por el total del SaldoPendiente, deja el
        // saldo en 0 y marca el pedido como Entregado. Sigue el patrón de
        // Venta-CobroExamen: la Venta ligada a la caja abierta ES el movimiento
        // de caja (el corte la suma en VentasEfectivo/Tarjeta/Transferencia), por
        // eso NO se crea además un MovimientoCaja, que duplicaría el monto.
        // =========================================================================
        public async Task<IActionResult> OnPostLiquidarPedidoAsync(int folioPedido, string formaPago)
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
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
                return RedirectToPage();
            }

            var pedido = await _context.Pedidos.FindAsync(folioPedido);
            if (pedido == null)
            {
                TempData["ErrorMessage"] = $"No se encontró el pedido #{folioPedido}.";
                return RedirectToPage();
            }

            // Corrección: no se liquida (ni se marca Entregado) un pedido que
            // no esté "Listo para entrega", aunque se llegue directo con
            // ?folioPedido=N. El saldo se cobra solo cuando los lentes ya
            // están listos para recoger.
            if (pedido.Estado != "Listo para entrega")
            {
                TempData["ErrorMessage"] = $"El pedido #{pedido.FolioPedido} no se puede liquidar porque está en '{pedido.Estado}'. Solo se liquida cuando esté 'Listo para entrega'.";
                return RedirectToPage();
            }

            if (pedido.SaldoPendiente <= 0)
            {
                TempData["ErrorMessage"] = $"El pedido #{pedido.FolioPedido} ya no tiene saldo pendiente.";
                return RedirectToPage();
            }

            // La venta exige un producto (IdProducto NOT NULL). La liquidación no
            // vende un artículo, así que usa el producto genérico que crea el
            // script 12-pedido-venta.sql; no descuenta existencias.
            var productoLiquidacion = await _context.Productos
                .FirstOrDefaultAsync(p => p.Nombre == "Liquidación pedido");
            if (productoLiquidacion == null)
            {
                TempData["ErrorMessage"] = "Falta el producto genérico 'Liquidación pedido'. Aplica el script 12-pedido-venta.sql antes de liquidar.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(formaPago)) formaPago = "Efectivo";

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var venta = new Venta
                {
                    IdCliente = pedido.IdCliente,
                    IdProducto = productoLiquidacion.IdProducto,
                    Total = pedido.SaldoPendiente,
                    IdCajaTurno = caja.IdCajaTurno,
                    IdPedido = pedido.FolioPedido,
                    Fecha = DateOnly.FromDateTime(DateTime.Today),
                    IdEmpleado = empleadoId,
                    FormaPago = formaPago
                };
                _context.Venta.Add(venta);

                pedido.SaldoPendiente = 0;
                pedido.Estado = "Entregado";
                pedido.FechaEntregaReal = DateTime.Now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} liquidado por ${venta.Total:0.00} ({formaPago}) y marcado como Entregado.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = $"No se pudo liquidar el pedido: {ex.InnerException?.Message ?? ex.Message}";
            }

            return RedirectToPage();
        }

        // =========================================================================
        // SCRUM-23 HU-17: Cobrar una reparación lista en caja.
        // Crea la Venta por el PrecioEstimado, ligada a la caja abierta, y
        // marca la reparación como Entregada (ReparacionExito = true). Sigue
        // el patrón de la liquidación de SCRUM-12: la Venta ligada a la caja
        // abierta ES el movimiento de caja, por eso NO se crea además un
        // MovimientoCaja. El folio de la venta queda en el historial de la
        // reparación, porque Venta no tiene columna de reparación.
        // =========================================================================
        public async Task<IActionResult> OnPostCobrarReparacionAsync(int folioReparacion, string formaPago)
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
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
                return RedirectToPage();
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
                return RedirectToPage();
            }

            if ((reparacion.PrecioEstimado ?? 0) <= 0)
            {
                TempData["ErrorMessage"] = $"La reparación #{reparacion.FolioReparacion} no tiene precio estimado para cobrar.";
                return RedirectToPage();
            }

            var productoReparacion = await _context.Productos
                .FirstOrDefaultAsync(pr => pr.Nombre == "Reparación");
            if (productoReparacion == null)
            {
                TempData["ErrorMessage"] = "Falta el producto genérico 'Reparación'. Aplica el script 23-reparaciones.sql antes de cobrar.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(formaPago)) formaPago = "Efectivo";

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var venta = new Venta
                {
                    IdCliente = reparacion.IdCliente,
                    IdProducto = productoReparacion.IdProducto,
                    Total = reparacion.PrecioEstimado!.Value,
                    IdCajaTurno = caja.IdCajaTurno,
                    Fecha = DateOnly.FromDateTime(DateTime.Today),
                    IdEmpleado = empleadoId,
                    FormaPago = formaPago
                };
                _context.Venta.Add(venta);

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
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = $"No se pudo cobrar la reparación: {ex.InnerException?.Message ?? ex.Message}";
            }

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostCancelarVentaAsync(
            int folioVenta, string motivo,
            string? usuarioEncargado, string? claveEncargado, int? idAutorizacion)
        {
            int idEmpleadoActual = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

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
            if (string.IsNullOrWhiteSpace(motivo))
            {
                TempData["ErrorMessage"] = "El motivo de la cancelación es obligatorio.";
                return RedirectToPage();
            }

            var (autorizado, aut, mensaje) = await _autorizaciones.ResolverOSolicitarAsync(
                User, idEmpleadoActual, AutorizacionService.Acciones.CancelacionVenta,
                $"VTA-{folioVenta}", idAutorizacion, usuarioEncargado, claveEncargado,
                $"Venta folio {folioVenta}", motivo.Trim());
            if (!autorizado)
            {
                TempData["ErrorMessage"] = mensaje;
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
                // La cancelación ya NO crea un MovimientoCaja de salida: no
                // debe aparecer en "Movimientos Extra del Turno". El saldo
                // queda correcto porque las ventas canceladas ya no se suman
                // en VentasActuales (OnGet) ni en VentasEfectivo (Corte).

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
                venta.MotivoCancelacion = motivo.Trim();
                venta.FechaCancelacion = DateTime.Now;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _autorizaciones.CerrarAutorizacionAsync(aut!, idEmpleadoActual,
                    AutorizacionService.Acciones.CancelacionVenta, $"VTA-{folioVenta}",
                    $"Venta folio {folioVenta}",
                    $"Cancelación autorizada: {motivo.Trim()} (total ${venta.Total:0.00}, inventario restaurado).");

                TempData["SuccessMessage"] = $"Venta folio {folioVenta} cancelada. Se revirtió el cobro y el inventario.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = $"Error al cancelar: {ex.InnerException?.Message ?? ex.Message}";
            }
            return RedirectToPage();
        }
    }
}
