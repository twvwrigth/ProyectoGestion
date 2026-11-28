using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System.Security.Claims;

namespace Proyecto.Pages
{
    // HU-03: devolución / reembolso al cliente.
    // - La venta debe estar Activa (no cancelada ni ya devuelta) y no ser de
    //   liquidación (IdPedido != null).
    // - Se busca la venta por folio y se elige por línea (DetalleVenta) qué
    //   productos y cuántas unidades devolver; la cantidad de cada línea no
    //   puede superar la comprada en esa línea.
    // - Devuelve el dinero con MovimientoCaja Tipo "Salida" en la caja
    //   abierta y regresa las unidades al inventario.
    // - La venta queda en Estado "Devuelta".
    // - Exige autorización del Encargado y registro en Bitacora.
    [Authorize(Roles = "Encargado,Vendedor")]
    public class DevolucionesModel : PageModel
    {
        private readonly MiApplicationDbContext _context;
        private readonly AutorizacionService _autorizaciones;

        public DevolucionesModel(MiApplicationDbContext context, AutorizacionService autorizaciones)
        {
            _context = context;
            _autorizaciones = autorizaciones;
        }

        public List<Devolucion> Devoluciones { get; set; } = new();

        // Filtros, copiados de Empleados: se ligan por GET y se aplican en
        // el servidor al enviar el formulario (Buscar / Aplicar Filtros).
        // La búsqueda cubre folio de venta, producto, motivo y quien la
        // registró.
        [BindProperty(SupportsGet = true)]
        public string? BuscarDevolucion { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FiltroFormaPagoDevolucion { get; set; }

        public bool HayFiltrosActivos =>
            !string.IsNullOrWhiteSpace(BuscarDevolucion) ||
            (!string.IsNullOrWhiteSpace(FiltroFormaPagoDevolucion) && FiltroFormaPagoDevolucion != "todas");

        public CajaTurno? CajaAbierta { get; set; }
        public int CurrentUserId { get; set; }
        public bool EsAdminOEncargado { get; set; }
        public bool PuedeDevolver => CajaAbierta != null
            && (CajaAbierta.IdEmpleado == CurrentUserId || EsAdminOEncargado);

        public async Task<IActionResult> OnGetAsync()
        {
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(claimId)) return RedirectToPage("/Login");

            CurrentUserId = int.Parse(claimId);
            EsAdminOEncargado = User.IsInRole("Admin") || User.IsInRole("Encargado");

            CajaAbierta = await _context.CajaTurno
                .Include(c => c.IdEmpleadoNavigation)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta" && c.FechaCierre == null);

            var query = _context.Devoluciones
                .Include(d => d.FolioVentaNavigation)
                    .ThenInclude(v => v.IdProductoNavigation)
                .Include(d => d.IdEmpleadoNavigation)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(BuscarDevolucion))
            {
                var texto = BuscarDevolucion.Trim();
                var esFolio = int.TryParse(texto, out var folio);
                query = query.Where(d =>
                    (esFolio && d.FolioVenta == folio) ||
                    d.Motivo.Contains(texto) ||
                    d.IdEmpleadoNavigation.Nombre.Contains(texto) ||
                    d.FolioVentaNavigation.IdProductoNavigation.Nombre.Contains(texto));
            }
            if (!string.IsNullOrWhiteSpace(FiltroFormaPagoDevolucion) && FiltroFormaPagoDevolucion != "todas")
            {
                query = query.Where(d => d.FormaPagoDevolucion == FiltroFormaPagoDevolucion);
            }

            Devoluciones = await query
                .OrderByDescending(d => d.IdDevolucion)
                .Take(100)
                .ToListAsync();

            return Page();
        }

        // Buscar una venta por folio para la devolución: devuelve la venta
        // con sus líneas (DetalleVenta) para elegir qué devolver.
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

        // Una línea seleccionada para devolver en el formulario.
        public class LineaDevolucion
        {
            public int IdDetalleVenta { get; set; }
            public int Cantidad { get; set; }
        }

        public async Task<IActionResult> OnPostCrearDevolucionAsync(
            int folioVenta, List<LineaDevolucion> lineas, decimal montoDevuelto, string motivo,
            string? usuarioEncargado, string? claveEncargado, int? idAutorizacion)
        {
            int idEmpleadoActual = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var venta = await _context.Venta
                .Include(v => v.IdProductoNavigation)
                .Include(v => v.DetallesVenta)
                    .ThenInclude(d => d.IdProductoNavigation)
                .FirstOrDefaultAsync(v => v.FolioVenta == folioVenta);
            if (venta == null)
            {
                TempData["Error"] = "No se encontró una venta con ese folio.";
                return RedirectToPage();
            }
            if (venta.Estado != "Activa")
            {
                TempData["Error"] = "La venta no está activa (está cancelada o ya devuelta).";
                return RedirectToPage();
            }
            if (venta.IdPedido != null)
            {
                TempData["Error"] = "La venta es de liquidación de un pedido; para esos casos no aplica la devolución de venta.";
                return RedirectToPage();
            }
            // Validar las líneas seleccionadas: deben ser de esta venta y la
            // cantidad no puede superar la comprada en esa línea.
            var seleccionadas = (lineas ?? new List<LineaDevolucion>())
                .Where(l => l.Cantidad > 0)
                .ToList();
            if (!seleccionadas.Any())
            {
                TempData["Error"] = "Selecciona al menos un producto para devolver.";
                return RedirectToPage();
            }
            int cantidadTotal = 0;
            foreach (var sel in seleccionadas)
            {
                if (sel.IdDetalleVenta == 0)
                {
                    // Línea única (venta sin DetalleVenta): se valida contra
                    // la cantidad de la venta.
                    if (sel.Cantidad > venta.Cantidad)
                    {
                        TempData["Error"] = $"La cantidad a devolver no puede superar la comprada ({venta.Cantidad}).";
                        return RedirectToPage();
                    }
                }
                else
                {
                    var lineaVenta = venta.DetallesVenta.FirstOrDefault(d => d.IdDetalleVenta == sel.IdDetalleVenta);
                    if (lineaVenta == null)
                    {
                        TempData["Error"] = "Una de las líneas seleccionadas no pertenece a esta venta.";
                        return RedirectToPage();
                    }
                    if (sel.Cantidad > lineaVenta.Cantidad)
                    {
                        TempData["Error"] = $"La cantidad a devolver de {lineaVenta.IdProductoNavigation?.Nombre ?? "un producto"} no puede superar la comprada ({lineaVenta.Cantidad}).";
                        return RedirectToPage();
                    }
                }
                cantidadTotal += sel.Cantidad;
            }
            if (montoDevuelto <= 0)
            {
                TempData["Error"] = "El monto a devolver debe ser mayor a $0.00.";
                return RedirectToPage();
            }
            if (montoDevuelto > venta.Total)
            {
                TempData["Error"] = $"El monto a devolver no puede superar el total de la venta (${venta.Total:0.00}).";
                return RedirectToPage();
            }
            if (string.IsNullOrWhiteSpace(motivo))
            {
                TempData["Error"] = "El motivo de la devolución es obligatorio.";
                return RedirectToPage();
            }

            var cajaAbierta = await _context.CajaTurno
                .Include(c => c.IdEmpleadoNavigation)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta" && c.FechaCierre == null);
            if (cajaAbierta == null)
            {
                TempData["Error"] = "No hay una caja abierta para devolver el dinero. Abre la caja primero.";
                return RedirectToPage();
            }
            if (cajaAbierta.IdEmpleado != idEmpleadoActual && !AutorizacionService.EsEncargado(User))
            {
                TempData["Error"] = $"La caja abierta pertenece a {cajaAbierta.IdEmpleadoNavigation?.Nombre ?? "otro empleado"}. Solo quien la abrió o el encargado puede hacer devoluciones.";
                return RedirectToPage();
            }

            // Autorización (antes de tocar caja o inventario).
            var (autorizado, aut, mensaje) = await _autorizaciones.ResolverOSolicitarAsync(
                User, idEmpleadoActual, AutorizacionService.Acciones.Devolucion,
                $"VTA-{folioVenta}", idAutorizacion, usuarioEncargado, claveEncargado,
                $"Venta folio {folioVenta}", motivo.Trim());
            if (!autorizado)
            {
                TempData["Error"] = mensaje;
                return RedirectToPage();
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var devolucion = new Devolucion
                {
                    FolioVenta = folioVenta,
                    CantidadDevuelta = cantidadTotal,
                    Monto = montoDevuelto,
                    // Se devuelve por el mismo medio con el que se pagó.
                    FormaPagoDevolucion = venta.FormaPago,
                    Motivo = motivo.Trim(),
                    Fecha = DateTime.Now,
                    IdEmpleado = idEmpleadoActual,
                    // El encargado ejecuta directo y no genera autorización
                    // (aut es null en ese caso): por eso va con ?. y no con !.
                    IdAutorizacion = aut?.IdAutorizacion,
                    IdEncargadoAutoriza = aut?.IdEncargadoAutoriza
                        ?? (AutorizacionService.EsEncargado(User) ? idEmpleadoActual : null)
                };
                _context.Devoluciones.Add(devolucion);

                // Ya no se crea MovimientoCaja por el reembolso: las
                // devoluciones no salen en Movimientos Extra del Turno y
                // su efecto en el saldo está en el neto de la venta
                // (total menos lo reembolsado). El registro Devolucion
                // queda como comprobante del reembolso.

                // Regresar al inventario cada producto devuelto con su cantidad.
                int cantidadCompradaTotal = venta.DetallesVenta.Any()
                    ? venta.DetallesVenta.Sum(d => d.Cantidad)
                    : venta.Cantidad;
                foreach (var sel in seleccionadas)
                {
                    int idProducto;
                    if (sel.IdDetalleVenta == 0)
                    {
                        idProducto = venta.IdProducto;
                    }
                    else
                    {
                        idProducto = venta.DetallesVenta.First(d => d.IdDetalleVenta == sel.IdDetalleVenta).IdProducto;
                    }
                    var producto = await _context.Productos.FindAsync(idProducto);
                    if (producto != null)
                    {
                        producto.Existencia = (producto.Existencia ?? 0) + sel.Cantidad;
                    }
                }

                // Si se devolvió todo lo comprado, la venta queda Devuelta.
                // (Si es parcial, la venta sigue Activa y la devolución queda
                // registrada aparte.)
                if (cantidadTotal == cantidadCompradaTotal)
                {
                    venta.Estado = "Devuelta";
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _autorizaciones.CerrarAutorizacionAsync(aut, idEmpleadoActual,
                    AutorizacionService.Acciones.Devolucion, $"VTA-{folioVenta}",
                    $"Venta folio {folioVenta}",
                    $"Devolución autorizada: {cantidadTotal} uds, ${montoDevuelto:0.00}. Motivo: {motivo.Trim()}");

                TempData["Mensaje"] = $"Devolución registrada: ${montoDevuelto:0.00} devueltos y {cantidadTotal} unidades regresadas al inventario.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = $"Error al registrar la devolución: {ex.InnerException?.Message ?? ex.Message}";
            }
            return RedirectToPage();
        }
    }
}
