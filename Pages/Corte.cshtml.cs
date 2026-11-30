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
public class CorteModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public CorteModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public CajaTurno? CajaAbierta { get; set; }
    public decimal VentasEfectivo { get; set; }
    public decimal VentasTarjeta { get; set; }
    public decimal VentasTransferencia { get; set; }
    public decimal EntradasExtra { get; set; }
    public decimal SalidasExtra { get; set; }
    public decimal EfectivoEsperado { get; set; }

    [BindProperty] public decimal EfectivoContado { get; set; }
    [BindProperty] public string? ComentarioDiferencia { get; set; }

    // HU-03: autorización del encargado cuando el corte tiene diferencia.
    [BindProperty] public int? IdAutorizacion { get; set; }
    [BindProperty] public string? UsuarioEncargado { get; set; }
    [BindProperty] public string? ClaveEncargado { get; set; }

    // Las cancelaciones y devoluciones NO son "movimientos extra": no se
    // suman en SalidasExtra (su efecto ya está en el neto de las ventas).
    // Se reconocen por el Motivo que les ponía el código que los creaba;
    // las nuevas ya no crean MovimientoCaja (decisión 6a).
    private static bool EsMovimientoDeReembolso(MovimientoCaja m) =>
        (m.Motivo ?? "").StartsWith("Reembolso por") ||
        (m.Motivo ?? "").StartsWith("Cancelación de venta") ||
        (m.Motivo ?? "").StartsWith("Devolución de venta");

    // Neto que una venta aporta al corte: total menos lo reembolsado.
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
    // reparte proporcionalmente). Sin filas PagoVenta, el neto cae en
    // su FormaPago.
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

    public async Task<IActionResult> OnGetAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        await CalcularTotalesTurnoAsync();

        // COR-2: solo el dueño del turno o un Admin/Encargado puede ver
        // el corte y cerrarlo. Sin caja abierta se muestra la alerta
        // informativa de la vista (mejora v7 que se conserva).
        if (CajaAbierta != null && CajaAbierta.IdEmpleado != empleadoId
            && !User.IsInRole("Admin") && !User.IsInRole("Encargado"))
            return RedirectToPage("/Index");

        return Page();
    }

    private async Task CalcularTotalesTurnoAsync()
    {
        CajaAbierta = await _context.CajaTurno
            .AsNoTracking()
            .Include(c => c.IdEmpleadoNavigation)
            .FirstOrDefaultAsync(c => c.Estado == "Abierta");

        if (CajaAbierta == null)
            return;

        var ventas = await _context.Venta
            .AsNoTracking()
            .Include(v => v.Pagos)
            .Where(v => v.IdCajaTurno == CajaAbierta.IdCajaTurno && v.Estado == "Activa")
            .ToListAsync();

        // Las ventas aportan su NETO por forma de pago: total menos lo
        // reembolsado (una cancelada vale 0; una devuelta parcial aporta
        // lo que quedó en caja). Así el corte cuadra aunque las
        // devoluciones/cancelaciones ya no creen movimiento de salida.
        var folios = ventas.Select(v => v.FolioVenta).ToList();
        var reembolsos = await _context.Devoluciones
            .AsNoTracking()
            .Where(d => folios.Contains(d.FolioVenta))
            .GroupBy(d => d.FolioVenta)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Monto));

        (VentasEfectivo, VentasTarjeta, VentasTransferencia) =
            NetosPorFormaPago(ventas, reembolsos);

        var movs = await _context.MovimientoCaja
            .AsNoTracking()
            .Where(m => m.IdCajaTurno == CajaAbierta.IdCajaTurno)
            .ToListAsync();

        EntradasExtra = movs.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
        SalidasExtra = movs
            .Where(m => m.Tipo == "Salida" && !EsMovimientoDeReembolso(m))
            .Sum(m => m.Monto);

        EfectivoEsperado = decimal.Round(CajaAbierta.FondoInicial + VentasEfectivo + EntradasExtra - SalidasExtra, 2);
    }

    public async Task<IActionResult> OnPostCerrarCajaAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        await CalcularTotalesTurnoAsync();
        if (CajaAbierta == null)
        {
            TempData["ErrorMessage"] = "No hay caja abierta para cerrar.";
            return RedirectToPage("/Index");
        }

        // COR-2: solo el dueño del turno o un Admin/Encargado puede cerrarlo.
        if (CajaAbierta.IdEmpleado != empleadoId
            && !User.IsInRole("Admin") && !User.IsInRole("Encargado"))
            return RedirectToPage("/Index");

        if (EfectivoContado < 0m)
        {
            TempData["ErrorMessage"] = "El efectivo contado no puede ser negativo.";
            return Page();
        }

        decimal contado = decimal.Round(EfectivoContado, 2);
        decimal diferencia = decimal.Round(contado - EfectivoEsperado, 2);

        if (diferencia != 0m && string.IsNullOrWhiteSpace(ComentarioDiferencia))
        {
            TempData["ErrorMessage"] = $"Existe una diferencia de ${diferencia:0.00}. Es obligatorio escribir una observación.";
            return Page();
        }

        // COR-1 (HU-03): un corte CON diferencia (faltante o sobrante)
        // exige autorización del Encargado, además del comentario. Un
        // corte sin diferencia cierra como antes.
        Services.ResultadoAutorizacion? resAuth = null;
        if (diferencia != 0m)
        {
            var motivoDif = $"Corte con diferencia de ${diferencia:0.00} en caja #{CajaAbierta.IdCajaTurno}. " +
                            $"Comentario: {ComentarioDiferencia}";
            resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
                idEmpleadoSolicita: empleadoId,
                esEncargadoActual: User.IsInRole("Encargado") || User.IsInRole("Admin"),
                tipoAccion: "CorteConDiferencia",
                folioReferencia: $"CAJA-{CajaAbierta.IdCajaTurno}",
                motivo: ComentarioDiferencia!.Trim(),
                detalle: motivoDif,
                usuarioEncargado: UsuarioEncargado,
                contrasenaEncargado: ClaveEncargado,
                idAutorizacionPrevia: IdAutorizacion);

            if (!resAuth.Autorizado)
            {
                TempData["ErrorMessage"] = resAuth.Mensaje;
                return Page();
            }
        }

        var cajaDb = await _context.CajaTurno.FirstOrDefaultAsync(c => c.IdCajaTurno == CajaAbierta.IdCajaTurno && c.Estado == "Abierta");
        if (cajaDb == null)
            return RedirectToPage("/Index");

        cajaDb.FechaCierre = DateTime.Now;
        cajaDb.EfectivoEsperado = EfectivoEsperado;
        cajaDb.EfectivoContado = contado;
        cajaDb.Diferencia = diferencia;
        cajaDb.ComentarioDiferencia = string.IsNullOrWhiteSpace(ComentarioDiferencia) ? null : ComentarioDiferencia.Trim();
        cajaDb.Estado = "Cerrada";

        if (diferencia != 0m)
        {
            _authService.RegistrarBitacoraSinGuardar(
                idEmpleado: empleadoId,
                idEncargado: resAuth!.IdEncargadoAutoriza ?? empleadoId,
                tipoAccion: "CorteConDiferencia",
                folioReferencia: cajaDb.IdCajaTurno.ToString(),
                cambioRealizado: $"Corte de caja #{cajaDb.IdCajaTurno} con diferencia de ${diferencia:0.00} (esperado ${EfectivoEsperado:0.00}, contado ${contado:0.00}). Comentario: {ComentarioDiferencia!.Trim()}",
                motivo: ComentarioDiferencia!.Trim(),
                estado: "Cerrado");
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Corte de caja #{cajaDb.IdCajaTurno} cerrado correctamente.";
        return RedirectToPage("/Index");
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}