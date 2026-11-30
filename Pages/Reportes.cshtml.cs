using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System.Globalization;
using System.Text;

namespace Proyecto.Pages
{
    [Authorize(Roles = "Admin,Encargado,Vendedor,Cajero")]
    public class ReportesModel : PageModel
    {
        private readonly MiApplicationDbContext _context;

        public ReportesModel(MiApplicationDbContext context)
        {
            _context = context;
        }

        [BindProperty(SupportsGet = true)]
        public string TipoReporte { get; set; } = "cotizaciones";

        [BindProperty(SupportsGet = true)]
        public DateOnly? FechaInicio { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateOnly? FechaFin { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Buscar { get; set; }

        public bool EsAdminOEncargado { get; set; }
        public List<FilaReporte> Filas { get; set; } = new();
        public decimal TotalMonto { get; set; }
        public int TotalRegistros { get; set; }

        public class FilaReporte
        {
            public string Folio { get; set; } = "";
            public string Fecha { get; set; } = "";
            public string Referencia { get; set; } = "";
            public string Estado { get; set; } = "";
            public string BadgeClass { get; set; } = "bg-secondary-subtle text-secondary border border-secondary-subtle";
            public string Detalle { get; set; } = "";
            public decimal Monto { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            await CargarDatosReporteAsync();
            return Page();
        }

        public async Task<IActionResult> OnGetDescargarCsvAsync()
        {
            await CargarDatosReporteAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Folio / Ref,Fecha,Cliente / Responsable,Estado / Tipo,Detalle,Monto");

            foreach (var fila in Filas)
            {
                string folio = EscaparCsv(fila.Folio);
                string fecha = EscaparCsv(fila.Fecha);
                string refCliente = EscaparCsv(fila.Referencia);
                string estado = EscaparCsv(fila.Estado);
                string detalle = EscaparCsv(fila.Detalle);
                string monto = fila.Monto.ToString("0.00", CultureInfo.InvariantCulture);

                sb.AppendLine($"{folio},{fecha},{refCliente},{estado},{detalle},{monto}");
            }

            sb.AppendLine($",,,,TOTAL,{TotalMonto.ToString("0.00", CultureInfo.InvariantCulture)}");

            var preamble = Encoding.UTF8.GetPreamble();
            var content = Encoding.UTF8.GetBytes(sb.ToString());
            var bytes = preamble.Concat(content).ToArray();

            string nombreArchivo = $"Reporte_{TipoReporte}_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            return File(bytes, "text/csv; charset=utf-8", nombreArchivo);
        }

        private async Task CargarDatosReporteAsync()
        {
            EsAdminOEncargado = User.IsInRole("Admin") || User.IsInRole("Encargado");

            var inicio = FechaInicio ?? DateOnly.FromDateTime(DateTime.Today.AddDays(-30));
            var fin = FechaFin ?? DateOnly.FromDateTime(DateTime.Today);
            FechaInicio = inicio;
            FechaFin = fin;

            switch (TipoReporte?.ToLower())
            {
                case "general":
                    var dtInicioGen = inicio.ToDateTime(TimeOnly.MinValue);
                    var dtFinGen = fin.ToDateTime(TimeOnly.MaxValue);
                    var hoyGen = DateOnly.FromDateTime(DateTime.Today);

                    var qCotGen = _context.Cotizaciones
                        .Include(c => c.IdClienteNavigation)
                        .Include(c => c.Pedidos)
                        .Where(c => c.FechaCotizo >= inicio && c.FechaCotizo <= fin);

                    var qPedGen = _context.Pedidos
                        .Include(p => p.IdClienteNavigation)
                        .Include(p => p.IdLaboratorioNavigation)
                        .Include(p => p.IdCotizacionNavigation)
                        .Where(p => p.FechaRegisEp >= inicio && p.FechaRegisEp <= fin);

                    var qVenGen = _context.Venta
                        .Include(v => v.IdClienteNavigation)
                        .Include(v => v.IdProductoNavigation)
                        .Where(v => v.Fecha >= inicio && v.Fecha <= fin);

                    var qMovGen = _context.MovimientoCaja
                        .Include(m => m.IdCajaTurnoNavigation)
                            .ThenInclude(c => c.IdEmpleadoNavigation)
                        .Where(m => m.Fecha >= dtInicioGen && m.Fecha <= dtFinGen);

                    var qTurGen = _context.CajaTurno
                        .Include(c => c.IdEmpleadoNavigation)
                        .Where(c => c.FechaApertura >= dtInicioGen && c.FechaApertura <= dtFinGen);

                    if (!string.IsNullOrWhiteSpace(Buscar))
                    {
                        qCotGen = qCotGen.Where(c => c.IdCotizacion.ToString() == Buscar || c.IdClienteNavigation.Nombre.Contains(Buscar));
                        qPedGen = qPedGen.Where(p => p.FolioPedido.ToString() == Buscar || p.IdClienteNavigation.Nombre.Contains(Buscar));
                        qVenGen = qVenGen.Where(v => v.FolioVenta.ToString() == Buscar || v.IdClienteNavigation.Nombre.Contains(Buscar));
                        qMovGen = qMovGen.Where(m => m.Motivo.Contains(Buscar) || m.IdCajaTurnoNavigation.IdEmpleadoNavigation.Nombre.Contains(Buscar));
                        qTurGen = qTurGen.Where(c => c.IdCajaTurno.ToString() == Buscar || c.IdEmpleadoNavigation.Nombre.Contains(Buscar));
                    }

                    var listaGeneral = new List<FilaReporte>();

                    listaGeneral.AddRange((await qCotGen.ToListAsync()).Select(c => new FilaReporte
                    {
                        Folio = $"COT-{c.IdCotizacion}",
                        Fecha = c.FechaCotizo.ToString("dd/MM/yyyy"),
                        Referencia = c.IdClienteNavigation?.Nombre ?? "Cliente",
                        Estado = $"Cotización · {(c.Pedidos.Any() ? "En Pedidos" : (c.FechaExpiracion < hoyGen ? "Vencida" : "Vigente"))}",
                        BadgeClass = "bg-primary-subtle text-primary border border-primary-subtle",
                        Detalle = string.IsNullOrWhiteSpace(c.DetalleCotizacion) ? "Sin detalle registrado" : c.DetalleCotizacion,
                        Monto = c.TotalCalculado
                    }));

                    listaGeneral.AddRange((await qPedGen.ToListAsync()).Select(p => new FilaReporte
                    {
                        Folio = $"PED-{p.FolioPedido}",
                        Fecha = p.FechaRegisEp.ToString("dd/MM/yyyy"),
                        Referencia = p.IdClienteNavigation?.Nombre ?? "Cliente",
                        Estado = $"Pedido · {p.Estado}",
                        BadgeClass = "bg-info-subtle text-info border border-info-subtle",
                        Detalle = $"Lab: {p.IdLaboratorioNavigation?.Nombre ?? "-"} | Saldo: ${p.SaldoPendiente:0.00}",
                        Monto = p.IdCotizacionNavigation?.TotalCalculado ?? p.SaldoPendiente
                    }));

                    listaGeneral.AddRange((await qVenGen.ToListAsync()).Select(v => new FilaReporte
                    {
                        Folio = $"VEN-{v.FolioVenta}",
                        Fecha = v.Fecha.ToString("dd/MM/yyyy"),
                        Referencia = v.IdClienteNavigation?.Nombre ?? "Cliente",
                        Estado = $"Venta · {v.FormaPago}",
                        BadgeClass = "bg-success-subtle text-success border border-success-subtle",
                        Detalle = v.IdProductoNavigation?.Nombre ?? "Producto",
                        Monto = v.Total
                    }));

                    listaGeneral.AddRange((await qMovGen.ToListAsync()).Select(m => new FilaReporte
                    {
                        Folio = $"CAJ-{m.IdMovimiento}",
                        Fecha = m.Fecha.ToString("dd/MM/yyyy hh:mm tt"),
                        Referencia = m.IdCajaTurnoNavigation?.IdEmpleadoNavigation?.Nombre ?? $"Turno #{m.IdCajaTurno}",
                        Estado = $"Caja · {m.Tipo}",
                        BadgeClass = m.Tipo == "Entrada"
                            ? "bg-success-subtle text-success border border-success-subtle"
                            : "bg-danger-subtle text-danger border border-danger-subtle",
                        Detalle = m.Motivo,
                        Monto = m.Tipo == "Salida" ? -m.Monto : m.Monto
                    }));

                    listaGeneral.AddRange((await qTurGen.ToListAsync()).Select(t => new FilaReporte
                    {
                        Folio = $"TUR-{t.IdCajaTurno}",
                        Fecha = t.FechaApertura.ToString("dd/MM/yyyy hh:mm tt"),
                        Referencia = t.IdEmpleadoNavigation?.Nombre ?? "Empleado",
                        Estado = $"Turno · {t.Estado}",
                        BadgeClass = "bg-secondary-subtle text-secondary border border-secondary-subtle",
                        Detalle = $"Fondo: ${t.FondoInicial:0.00} | Contado: ${(t.EfectivoContado ?? 0):0.00}",
                        Monto = 0m
                    }));

                    Filas = listaGeneral.OrderByDescending(f => f.Fecha).ToList();
                    break;

                case "pedidos":
                    var qPedidos = _context.Pedidos
                        .Include(p => p.IdClienteNavigation)
                        .Include(p => p.IdLaboratorioNavigation)
                        .Include(p => p.IdCotizacionNavigation)
                        .Where(p => p.FechaRegisEp >= inicio && p.FechaRegisEp <= fin);

                    if (!string.IsNullOrWhiteSpace(Buscar))
                        qPedidos = qPedidos.Where(p => p.FolioPedido.ToString() == Buscar || p.IdClienteNavigation.Nombre.Contains(Buscar));

                    var pedidos = await qPedidos.OrderByDescending(p => p.FechaRegisEp).ToListAsync();

                    Filas = pedidos.Select(p => new FilaReporte
                    {
                        Folio = $"#{p.FolioPedido}",
                        Fecha = p.FechaRegisEp.ToString("dd/MM/yyyy"),
                        Referencia = p.IdClienteNavigation?.Nombre ?? "Cliente",
                        Estado = p.Estado,
                        BadgeClass = p.Estado == "Entregado"
                            ? "bg-success-subtle text-success border border-success-subtle"
                            : (p.Estado == "Con incidencia" ? "bg-danger-subtle text-danger border border-danger-subtle" : "bg-primary-subtle text-primary border border-primary-subtle"),
                        Detalle = $"Lab: {p.IdLaboratorioNavigation?.Nombre ?? "-"} | Saldo pendiente: ${p.SaldoPendiente:0.00}",
                        Monto = p.IdCotizacionNavigation?.TotalCalculado ?? p.SaldoPendiente
                    }).ToList();
                    break;

                case "ventas":
                    var qVentas = _context.Venta
                        .Include(v => v.IdClienteNavigation)
                        .Include(v => v.IdProductoNavigation)
                        .Include(v => v.IdEmpleadoNavigation)
                        .Where(v => v.Fecha >= inicio && v.Fecha <= fin);

                    if (!string.IsNullOrWhiteSpace(Buscar))
                        qVentas = qVentas.Where(v => v.FolioVenta.ToString() == Buscar || v.IdClienteNavigation.Nombre.Contains(Buscar));

                    var ventas = await qVentas.OrderByDescending(v => v.Fecha).ToListAsync();

                    Filas = ventas.Select(v => new FilaReporte
                    {
                        Folio = $"#{v.FolioVenta}",
                        Fecha = v.Fecha.ToString("dd/MM/yyyy"),
                        Referencia = v.IdClienteNavigation?.Nombre ?? "Cliente",
                        Estado = v.FormaPago,
                        BadgeClass = "bg-info-subtle text-info border border-info-subtle",
                        Detalle = $"{v.IdProductoNavigation?.Nombre ?? "Producto"} — Atendió: {v.IdEmpleadoNavigation?.Nombre ?? "-"}",
                        Monto = v.Total
                    }).ToList();
                    break;

                case "caja":
                    var dtInicio = inicio.ToDateTime(TimeOnly.MinValue);
                    var dtFin = fin.ToDateTime(TimeOnly.MaxValue);

                    var qMovs = _context.MovimientoCaja
                        .Include(m => m.IdCajaTurnoNavigation)
                            .ThenInclude(c => c.IdEmpleadoNavigation)
                        .Where(m => m.Fecha >= dtInicio && m.Fecha <= dtFin);

                    if (!string.IsNullOrWhiteSpace(Buscar))
                        qMovs = qMovs.Where(m => m.Motivo.Contains(Buscar) || m.IdCajaTurnoNavigation.IdEmpleadoNavigation.Nombre.Contains(Buscar));

                    var movimientos = await qMovs.OrderByDescending(m => m.Fecha).ToListAsync();

                    Filas = movimientos.Select(m => new FilaReporte
                    {
                        Folio = $"TURNO-{m.IdCajaTurno}",
                        Fecha = m.Fecha.ToString("dd/MM/yyyy hh:mm tt"),
                        Referencia = m.IdCajaTurnoNavigation?.IdEmpleadoNavigation?.Nombre ?? "Empleado",
                        Estado = m.Tipo,
                        BadgeClass = m.Tipo == "Entrada"
                            ? "bg-success-subtle text-success border border-success-subtle"
                            : "bg-danger-subtle text-danger border border-danger-subtle",
                        Detalle = m.Motivo,
                        Monto = m.Tipo == "Salida" ? -m.Monto : m.Monto
                    }).ToList();
                    break;

                case "turnos":
                    var dtInicioTurno = inicio.ToDateTime(TimeOnly.MinValue);
                    var dtFinTurno = fin.ToDateTime(TimeOnly.MaxValue);

                    var turnos = await _context.CajaTurno
                        .Include(c => c.IdEmpleadoNavigation)
                        .Where(c => c.FechaApertura >= dtInicioTurno && c.FechaApertura <= dtFinTurno)
                        .OrderByDescending(c => c.FechaApertura)
                        .ToListAsync();

                    Filas = turnos.Select(c => new FilaReporte
                    {
                        Folio = $"#{c.IdCajaTurno}",
                        Fecha = c.FechaApertura.ToString("dd/MM/yyyy hh:mm tt"),
                        Referencia = c.IdEmpleadoNavigation?.Nombre ?? "Empleado",
                        Estado = c.Estado,
                        BadgeClass = c.Estado == "Abierta"
                            ? "bg-success-subtle text-success border border-success-subtle"
                            : "bg-secondary-subtle text-secondary border border-secondary-subtle",
                        Detalle = $"Fondo: ${c.FondoInicial:0.00} | Contado: ${(c.EfectivoContado ?? 0):0.00} | Dif: ${(c.Diferencia ?? 0):0.00}",
                        Monto = c.EfectivoContado ?? c.FondoInicial
                    }).ToList();
                    break;

                case "productos":
                    var qProds = _context.Productos
                        .Include(p => p.IdCategoriaNavigation)
                        .AsQueryable();

                    if (!string.IsNullOrWhiteSpace(Buscar))
                        qProds = qProds.Where(p => p.Nombre.Contains(Buscar) || p.IdCategoriaNavigation.NombreCategoria.Contains(Buscar));

                    var productos = await qProds.OrderBy(p => p.Nombre).ToListAsync();

                    Filas = productos.Select(p => new FilaReporte
                    {
                        Folio = $"PROD-{p.IdProducto}",
                        Fecha = "-",
                        Referencia = p.Nombre,
                        Estado = (p.Existencia ?? 0) > 0 ? $"Stock: {p.Existencia}" : "Agotado",
                        BadgeClass = (p.Existencia ?? 0) > 0
                            ? "bg-success-subtle text-success border border-success-subtle"
                            : "bg-danger-subtle text-danger border border-danger-subtle",
                        Detalle = $"Categoría: {p.IdCategoriaNavigation?.NombreCategoria ?? "-"}",
                        Monto = p.Precio
                    }).ToList();
                    break;

                default:
                    TipoReporte = "cotizaciones";
                    var qCot = _context.Cotizaciones
                        .Include(c => c.IdClienteNavigation)
                        .Include(c => c.IdEmpleadoNavigation)
                        .Include(c => c.Pedidos)
                        .Where(c => c.FechaCotizo >= inicio && c.FechaCotizo <= fin);

                    if (!string.IsNullOrWhiteSpace(Buscar))
                        qCot = qCot.Where(c => c.IdCotizacion.ToString() == Buscar || c.IdClienteNavigation.Nombre.Contains(Buscar));

                    var cotizaciones = await qCot.OrderByDescending(c => c.FechaCotizo).ToListAsync();
                    var hoy = DateOnly.FromDateTime(DateTime.Today);

                    Filas = cotizaciones.Select(c =>
                    {
                        bool enPedidos = c.Pedidos.Any();
                        bool vencida = c.FechaExpiracion < hoy;
                        return new FilaReporte
                        {
                            Folio = $"#{c.IdCotizacion}",
                            Fecha = c.FechaCotizo.ToString("dd/MM/yyyy"),
                            Referencia = c.IdClienteNavigation?.Nombre ?? "Cliente",
                            Estado = enPedidos ? "En Pedidos" : (vencida ? "Vencida" : "Vigente"),
                            BadgeClass = enPedidos
                                ? "bg-primary-subtle text-primary border border-primary-subtle"
                                : (vencida ? "bg-danger-subtle text-danger border border-danger-subtle" : "bg-success-subtle text-success border border-success-subtle"),
                            Detalle = string.IsNullOrWhiteSpace(c.DetalleCotizacion) ? "Sin detalle registrado" : c.DetalleCotizacion,
                            Monto = c.TotalCalculado
                        };
                    }).ToList();
                    break;
            }

            TotalRegistros = Filas.Count;
            TotalMonto = Filas.Sum(f => f.Monto);
        }

        private static string EscaparCsv(string valor)
        {
            if (string.IsNullOrEmpty(valor)) return "\"\"";
            return $"\"{valor.Replace("\"", "\"\"")}\"";
        }
    }
}