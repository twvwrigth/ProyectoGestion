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
using System.Text.Json;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class ListaCotizacionesModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public ListaCotizacionesModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Cotizacion> CotizacionesList { get; set; } = new();
    public List<Laboratorio> LaboratoriosActivos { get; set; } = new();
    public int PorcentajeAnticipoMinimo { get; set; }

    // L1: criterios de ordenamiento (alternan asc/desc al hacer clic).
    public string? FolioSort { get; set; }
    public string? ClienteSort { get; set; }
    public string? TotalSort { get; set; }
    public string? FechaSort { get; set; }
    public string? VencimientoSort { get; set; }

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public string? SortOrder { get; set; }

    [BindProperty] public int IdCotizacionConvertir { get; set; }
    [BindProperty] public int IdLaboratorio { get; set; }
    [BindProperty] public DateOnly? FechaPromesa { get; set; }
    [BindProperty] public decimal AnticipoMonto { get; set; }
    [BindProperty] public string FormaPagoAnticipo { get; set; } = "Efectivo";

    // Anticipo menor al mínimo: razón obligatoria + autorización del Encargado.
    [BindProperty] public string? MotivoAnticipoMenor { get; set; }
    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    public async Task OnGetAsync()
    {
        // L1 (restaurado del original): alternancia del criterio al hacer clic.
        FolioSort = SortOrder == "folio_asc" ? "folio_desc" : "folio_asc";
        ClienteSort = SortOrder == "cliente_asc" ? "cliente_desc" : "cliente_asc";
        TotalSort = SortOrder == "total_asc" ? "total_desc" : "total_asc";
        FechaSort = SortOrder == "fecha_asc" ? "fecha_desc" : "fecha_asc";
        VencimientoSort = SortOrder == "vencimiento_asc" ? "vencimiento_desc" : "vencimiento_asc";

        LaboratoriosActivos = await _context.Laboratorios.AsNoTracking().Where(l => l.Activo).OrderBy(l => l.Nombre).ToListAsync();
        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        PorcentajeAnticipoMinimo = param?.AnticipoMinimo ?? 20;

        var query = _context.Cotizaciones
            .AsNoTracking()
            .Include(c => c.IdClienteNavigation)
            .Include(c => c.IdEmpleadoNavigation)
            .Include(c => c.Pedidos)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim().ToLower();
            query = query.Where(c => c.IdClienteNavigation.Nombre.ToLower().Contains(b)
                                  || c.IdCotizacion.ToString() == b);
        }

<<<<<<< HEAD
        public IList<Cotizacion> CotizacionesLista { get; set; } = default!;

        [BindProperty(SupportsGet = true)]
        public string Buscar { get; set; }

        // Propiedades para almacenar el estado actual del ordenamiento
        public string FolioSort { get; set; }
        public string ClienteSort { get; set; }
        public string TotalSort { get; set; }
        public string FechaSort { get; set; }
        public string VencimientoSort { get; set; }

        public async Task OnGetAsync(string sortOrder)
=======
        // L1: ordenamiento por columnas (por defecto, las más recientes primero).
        query = SortOrder switch
>>>>>>> 2845a1ad094130d6fc0de2d528a77d84ca2563c0
        {
            "folio_asc" => query.OrderBy(c => c.IdCotizacion),
            "folio_desc" => query.OrderByDescending(c => c.IdCotizacion),
            "cliente_asc" => query.OrderBy(c => c.IdClienteNavigation.Nombre),
            "cliente_desc" => query.OrderByDescending(c => c.IdClienteNavigation.Nombre),
            "total_asc" => query.OrderBy(c => c.TotalCalculado),
            "total_desc" => query.OrderByDescending(c => c.TotalCalculado),
            "fecha_asc" => query.OrderBy(c => c.FechaCotizo),
            "fecha_desc" => query.OrderByDescending(c => c.FechaCotizo),
            "vencimiento_asc" => query.OrderBy(c => c.FechaExpiracion),
            "vencimiento_desc" => query.OrderByDescending(c => c.FechaExpiracion),
            _ => query.OrderByDescending(c => c.IdCotizacion)
        };

        CotizacionesList = await query
            .Take(100)
            .ToListAsync();
    }

<<<<<<< HEAD
            // Filtrar por ID (Folio) o por Nombre de Cliente
            if (!string.IsNullOrWhiteSpace(Buscar))
            {
                if (int.TryParse(Buscar, out int idBusqueda))
                {
                    query = query.Where(c => c.IdCotizacion == idBusqueda || c.IdClienteNavigation.Nombre.Contains(Buscar));
                }
                else
                {
                    query = query.Where(c => c.IdClienteNavigation.Nombre.Contains(Buscar));
                }
            }

            // Aplicar el ordenamiento según el parámetro recibido
            switch (sortOrder)
            {
                case "folio_asc":
                    query = query.OrderBy(c => c.IdCotizacion);
                    break;
                case "folio_desc":
                    query = query.OrderByDescending(c => c.IdCotizacion);
                    break;
                case "cliente_asc":
                    query = query.OrderBy(c => c.IdClienteNavigation.Nombre);
                    break;
                case "cliente_desc":
                    query = query.OrderByDescending(c => c.IdClienteNavigation.Nombre);
                    break;
                case "total_asc":
                    query = query.OrderBy(c => c.TotalCalculado);
                    break;
                case "total_desc":
                    query = query.OrderByDescending(c => c.TotalCalculado);
                    break;
                case "fecha_asc":
                    query = query.OrderBy(c => c.FechaCotizo);
                    break;
                case "fecha_desc":
                    query = query.OrderByDescending(c => c.FechaCotizo);
                    break;
                case "vencimiento_asc":
                    query = query.OrderBy(c => c.FechaExpiracion);
                    break;
                case "vencimiento_desc":
                    query = query.OrderByDescending(c => c.FechaExpiracion);
                    break;
                default:
                    // Orden por defecto: las más recientes primero
                    query = query.OrderByDescending(c => c.FechaCotizo);
                    break;
            }
=======
    public async Task<IActionResult> OnPostConvertirPedidoAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");
>>>>>>> 2845a1ad094130d6fc0de2d528a77d84ca2563c0

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "Debes abrir un turno de caja para cobrar el anticipo del pedido.";
            return RedirectToPage("/Index");
        }

        var cot = await _context.Cotizaciones
            .Include(c => c.IdClienteNavigation)
            .Include(c => c.IdRecetaNavigation)
            .Include(c => c.Pedidos)
            .FirstOrDefaultAsync(c => c.IdCotizacion == IdCotizacionConvertir);

        if (cot == null)
        {
            TempData["ErrorMessage"] = "La cotización no existe.";
            return RedirectToPage();
        }

        if (cot.Pedidos.Any())
        {
            TempData["ErrorMessage"] = "Esta cotización ya fue convertida en un pedido.";
            return RedirectToPage();
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (cot.FechaExpiracion < hoy || cot.IdRecetaNavigation.Vigencia < hoy)
        {
            TempData["ErrorMessage"] = "La cotización o su receta ya expiraron.";
            return RedirectToPage();
        }

        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        int pctMin = param?.AnticipoMinimo ?? 20;
        decimal minRequerido = decimal.Round(cot.TotalCalculado * (pctMin / 100m), 2);

        if (AnticipoMonto > cot.TotalCalculado)
        {
            TempData["ErrorMessage"] = $"El anticipo no puede ser mayor al total de la cotización (${cot.TotalCalculado:0.00}).";
            return RedirectToPage();
        }

        // Anticipo mínimo (20% por defecto, parámetro del negocio): si el
        // vendedor quiere registrar el pedido con menos, pide autorización
        // al Encargado CON RAZÓN; el Encargado acepta o rechaza en
        // Autorizaciones. El Encargado directo también debe dar la razón.
        bool anticipoBajoMinimo = AnticipoMonto < minRequerido;
        if (anticipoBajoMinimo)
        {
            if (string.IsNullOrWhiteSpace(MotivoAnticipoMenor))
            {
                TempData["ErrorMessage"] = $"El anticipo mínimo es del {pctMin}% (${minRequerido:0.00}). Para registrarlo con menos, escribe la razón y pide autorización al encargado.";
                return RedirectToPage();
            }

            var resAuthAnticipo = await _authService.ValidarOConsumirAutorizacionAsync(
                idEmpleadoSolicita: empleadoId,
                esEncargadoActual: User.IsInRole("Encargado"),
                tipoAccion: "AnticipoMenorMinimo",
                folioReferencia: $"COT-{cot.IdCotizacion}",
                motivo: MotivoAnticipoMenor.Trim(),
                detalle: $"Anticipo ${AnticipoMonto:0.00} menor al mínimo {pctMin}% (${minRequerido:0.00}) de ${cot.TotalCalculado:0.00}.",
                usuarioEncargado: EncargadoUsuario,
                contrasenaEncargado: EncargadoContrasena,
                idAutorizacionPrevia: IdAutorizacionAprobada);

            if (!resAuthAnticipo.Autorizado)
            {
                TempData["ErrorMessage"] = resAuthAnticipo.Mensaje;
                return RedirectToPage();
            }
        }

        // C3: productos del apartado (arreglo Lineas del DetalleCotizacion;
        // las cotizaciones viejas solo traen IdProducto único).
        int? idProductoArmazon = null;
        var conteoProductos = new Dictionary<int, int>();
        bool detalleInvalido = false;
        if (!string.IsNullOrWhiteSpace(cot.DetalleCotizacion))
        {
            try
            {
                using var doc = JsonDocument.Parse(cot.DetalleCotizacion);
                if (doc.RootElement.TryGetProperty("Lineas", out var propLineas) && propLineas.ValueKind == JsonValueKind.Array)
                {
                    foreach (var lin in propLineas.EnumerateArray())
                    {
                        if (lin.TryGetProperty("Tipo", out var propTipo) && propTipo.GetString() == "producto"
                            && lin.TryGetProperty("Id", out var propId) && propId.ValueKind == JsonValueKind.Number
                            && propId.GetInt32() > 0)
                        {
                            int idProd = propId.GetInt32();
                            conteoProductos[idProd] = conteoProductos.GetValueOrDefault(idProd) + 1;
                        }
                    }
                }
                else if (doc.RootElement.TryGetProperty("IdProducto", out var propId) && propId.ValueKind == JsonValueKind.Number
                    && propId.GetInt32() > 0)
                {
                    idProductoArmazon = propId.GetInt32();
                    conteoProductos[idProductoArmazon.Value] = 1;
                }
            }
            catch
            {
                detalleInvalido = true;
            }
        }
        if (conteoProductos.Any())
        {
            idProductoArmazon = conteoProductos.Keys.First();
        }

        if (detalleInvalido)
        {
            TempData["ErrorMessage"] = "El detalle de la cotización está dañado y no se puede convertir. Revisa la cotización antes de continuar.";
            return RedirectToPage();
        }

        // La venta del anticipo se liga al armazón cotizado o, si la cotización
        // no tiene armazón (solo mica), al producto genérico 'Anticipo pedido'.
        // Nunca al producto 1 ('Ray-Ban Clubmaster'), un armazón real no vendido.
        int? idProductoVentaAnticipo = idProductoArmazon;
        if (AnticipoMonto > 0m && !idProductoVentaAnticipo.HasValue)
        {
            var prodGenerico = await _context.Productos
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Nombre == "Anticipo pedido");
            if (prodGenerico == null)
            {
                TempData["ErrorMessage"] = "Falta el producto genérico 'Anticipo pedido' en la base de datos. Agrégalo en el catálogo antes de convertir con anticipo.";
                return RedirectToPage();
            }
            idProductoVentaAnticipo = prodGenerico.IdProducto;
        }

        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            // C3: descontar del stock cada producto del apartado (agrupado).
            foreach (var kv in conteoProductos)
            {
                var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == kv.Key);
                if (prod == null || (prod.Existencia ?? 0) < kv.Value)
                {
                    await tx.RollbackAsync();
                    TempData["ErrorMessage"] = $"El producto cotizado '{prod?.Nombre ?? "#" + kv.Key}' ya no cuenta con existencia suficiente.";
                    return RedirectToPage();
                }
                prod.Existencia = (prod.Existencia ?? 0) - kv.Value;
            }

            if (cot.IdVentaExamenBonificado.HasValue)
            {
                var vEx = await _context.Venta.FirstOrDefaultAsync(v => v.FolioVenta == cot.IdVentaExamenBonificado.Value);
                if (vEx != null) vEx.CreditoExamenUsado = true;
            }

            decimal saldo = decimal.Round(cot.TotalCalculado - AnticipoMonto, 2);

            var pedido = new Pedido
            {
                IdCliente = cot.IdCliente,
                IdCotizacion = cot.IdCotizacion,
                IdLaboratorio = IdLaboratorio,
                Telefono = cot.IdClienteNavigation.Telefono ?? "Sin teléfono",
                FechaRegisEp = hoy,
                FechaPromesa = FechaPromesa ?? hoy.AddDays(5),
                Anticipo = AnticipoMonto > 0m,
                AnticipoTotal = decimal.Round(AnticipoMonto, 2),
                SaldoPendiente = saldo,
                Estado = "En laboratorio"
            };

            _context.Pedidos.Add(pedido);
            await _context.SaveChangesAsync();

            _context.HistorialPedido.Add(new HistorialPedido
            {
                FolioPedido = pedido.FolioPedido,
                IdEmpleado = empleadoId,
                Estado = "En laboratorio",
                FechaCambio = DateTime.Now,
                Comentario = $"Convertido desde Cotización #{cot.IdCotizacion}. Anticipo: ${AnticipoMonto:0.00}." + (anticipoBajoMinimo ? $" (menor al mínimo {pctMin}%, autorizado por el encargado.)" : "")
            });

            if (AnticipoMonto > 0m)
            {
                var ventaAnticipo = new Venta
                {
                    IdCliente = cot.IdCliente,
                    IdEmpleado = empleadoId,
                    IdProducto = idProductoVentaAnticipo!.Value,
                    IdCajaTurno = caja.IdCajaTurno,
                    IdPedido = pedido.FolioPedido,
                    Fecha = hoy,
                    Cantidad = 1,
                    PrecioVenta = decimal.Round(AnticipoMonto, 2),
                    Descuento = 0m,
                    Total = decimal.Round(AnticipoMonto, 2),
                    FormaPago = FormaPagoAnticipo,
                    EfectivoRecibido = FormaPagoAnticipo == "Efectivo" ? decimal.Round(AnticipoMonto, 2) : null,
                    Cambio = 0m,
                    ExamenComprado = false,
                    CreditoExamenUsado = false,
                    Estado = "Activa"
                };

                _context.Venta.Add(ventaAnticipo);
                await _context.SaveChangesAsync();

                _context.PagoVenta.Add(new PagoVenta
                {
                    FolioVenta = ventaAnticipo.FolioVenta,
                    FormaPago = FormaPagoAnticipo,
                    Monto = decimal.Round(AnticipoMonto, 2),
                    Referencia = $"Anticipo Pedido #{pedido.FolioPedido}"
                });

                _context.Tickets.Add(new Ticket { FolioVenta = ventaAnticipo.FolioVenta });
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} generado correctamente.";
            return RedirectToPage("/TableroPedidos");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al convertir cotización: {ex.Message}";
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