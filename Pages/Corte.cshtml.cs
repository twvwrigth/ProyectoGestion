using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System.Security.Claims;

namespace Proyecto.Pages
{
    [Authorize(Roles = "Admin,Encargado,Vendedor,Cajero")]
    public class CorteModel : PageModel
    {
        private readonly MiApplicationDbContext _context;
        private readonly AutorizacionService _autorizaciones;

        public CorteModel(MiApplicationDbContext context, AutorizacionService autorizaciones)
        {
            _context = context;
            _autorizaciones = autorizaciones;
        }

        public CajaTurno? CajaAbierta { get; set; }
        public decimal TotalEntradas { get; set; }
        public decimal TotalSalidas { get; set; }
        
        public decimal VentasEfectivo { get; set; }
        public decimal VentasTarjeta { get; set; }
        public decimal VentasTransferencia { get; set; }
        
        public decimal SaldoEsperado { get; set; }

        // Las cancelaciones y devoluciones NO son "movimientos extra": no se
        // listan en Movimientos Extra del Turno ni se suman en TotalSalidas
        // (su efecto ya está en el neto de las ventas). Se reconocen por el
        // Motivo que les ponía el código que los creaba; las nuevas ya no
        // crean MovimientoCaja.
        private static bool EsMovimientoDeReembolso(MovimientoCaja m) =>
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
            return v.Total - reembolsado;
        }

        [BindProperty]
        public decimal EfectivoContado { get; set; }

        [BindProperty]
        public string? ComentarioDiferencia { get; set; }

        // HU-03: autorización del encargado cuando el corte tiene diferencia.
        [BindProperty]
        public int? IdAutorizacion { get; set; }

        [BindProperty]
        public string? UsuarioEncargado { get; set; }

        [BindProperty]
        public string? ClaveEncargado { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            bool esAdmin = User.IsInRole("Admin") || User.IsInRole("Encargado");

            // Buscar la caja abierta a nivel GLOBAL (sin importar quién la abrió)
            CajaAbierta = await _context.CajaTurno
                .Include(c => c.MovimientoCajas)
                .Include(c => c.Ventas)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta");

            // Si no hay caja, o si hay caja pero el usuario NO ES el dueño y TAMPOCO es admin, se bloquea y redirige
            if (CajaAbierta == null || (CajaAbierta.IdEmpleado != empleadoId && !esAdmin)) 
                return RedirectToPage("/Index");

            TotalEntradas = CajaAbierta.MovimientoCajas.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
            // "Movimientos extra" son solo los manuales: cancelaciones y
            // devoluciones no se suman aquí (su efecto ya está en el neto
            // de las ventas).
            TotalSalidas = CajaAbierta.MovimientoCajas.Where(m => m.Tipo == "Salida" && !EsMovimientoDeReembolso(m)).Sum(m => m.Monto);

            // Las ventas aportan su NETO por forma de pago: total menos lo
            // reembolsado (una cancelada vale 0; una devuelta parcial aporta
            // lo que quedó en caja). Así el corte cuadra aunque las
            // devoluciones/cancelaciones ya no creen movimiento de salida.
            var folios = CajaAbierta.Ventas.Select(v => v.FolioVenta).ToList();
            var reembolsos = await _context.Devoluciones
                .Where(d => folios.Contains(d.FolioVenta))
                .GroupBy(d => d.FolioVenta)
                .ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Monto));
            VentasEfectivo = CajaAbierta.Ventas.Where(v => v.FormaPago == "Efectivo").Sum(v => NetoVenta(v, reembolsos));
            VentasTarjeta = CajaAbierta.Ventas.Where(v => v.FormaPago == "Tarjeta").Sum(v => NetoVenta(v, reembolsos));
            VentasTransferencia = CajaAbierta.Ventas.Where(v => v.FormaPago == "Transferencia").Sum(v => NetoVenta(v, reembolsos));

            SaldoEsperado = CajaAbierta.FondoInicial + TotalEntradas + VentasEfectivo - TotalSalidas;

            return Page();
        }

        public async Task<IActionResult> OnPostCerrarTurnoAsync()
        {
            var empleadoId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            bool esAdmin = User.IsInRole("Admin") || User.IsInRole("Encargado");

            // Buscar la caja abierta global
            var caja = await _context.CajaTurno
                .Include(c => c.MovimientoCajas)
                .Include(c => c.Ventas)
                .FirstOrDefaultAsync(c => c.Estado == "Abierta");

            // Validación de seguridad para el cierre
            if (caja == null || (caja.IdEmpleado != empleadoId && !esAdmin)) 
                return RedirectToPage("/Index");

            var entradas = caja.MovimientoCajas.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
            var salidas = caja.MovimientoCajas.Where(m => m.Tipo == "Salida" && !EsMovimientoDeReembolso(m)).Sum(m => m.Monto);
            var foliosCierre = caja.Ventas.Select(v => v.FolioVenta).ToList();
            var reembolsosCierre = await _context.Devoluciones
                .Where(d => foliosCierre.Contains(d.FolioVenta))
                .GroupBy(d => d.FolioVenta)
                .ToDictionaryAsync(g => g.Key, g => g.Sum(d => d.Monto));
            var ventasEf = caja.Ventas.Where(v => v.FormaPago == "Efectivo").Sum(v => NetoVenta(v, reembolsosCierre));
            var ventasTarj = caja.Ventas.Where(v => v.FormaPago == "Tarjeta").Sum(v => NetoVenta(v, reembolsosCierre));
            var ventasTransf = caja.Ventas.Where(v => v.FormaPago == "Transferencia").Sum(v => NetoVenta(v, reembolsosCierre));
            
            var esperado = caja.FondoInicial + entradas + ventasEf - salidas;
            var diferencia = EfectivoContado - esperado;

            if (diferencia != 0 && string.IsNullOrWhiteSpace(ComentarioDiferencia))
            {
                ModelState.AddModelError("ComentarioDiferencia", "Debes justificar el sobrante/faltante con un comentario.");
                CajaAbierta = caja;
                TotalEntradas = entradas;
                TotalSalidas = salidas;
                VentasEfectivo = ventasEf;
                VentasTarjeta = ventasTarj;
                VentasTransferencia = ventasTransf;
                SaldoEsperado = esperado;
                return Page();
            }

            // HU-03: un corte CON diferencia (faltante o sobrante) exige
            // autorización del Encargado, además del comentario que ya se
            // pedía. Un corte sin diferencia cierra como antes.
            Autorizacion? aut = null;
            if (diferencia != 0)
            {
                var motivoDif = $"Corte con diferencia de ${diferencia:0.00} en caja #{caja.IdCajaTurno}. " +
                                $"Comentario: {ComentarioDiferencia}";
                var (autorizado, autRes, mensaje) = await _autorizaciones.ResolverOSolicitarAsync(
                    User, empleadoId, AutorizacionService.Acciones.CorteConDiferencia, $"CAJA-{caja.IdCajaTurno}",
                    IdAutorizacion, UsuarioEncargado, ClaveEncargado,
                    ComentarioDiferencia!, motivoDif);
                if (!autorizado)
                {
                    TempData["ErrorMessage"] = mensaje;
                    CajaAbierta = caja;
                    TotalEntradas = entradas;
                    TotalSalidas = salidas;
                    VentasEfectivo = ventasEf;
                    VentasTarjeta = ventasTarj;
                    VentasTransferencia = ventasTransf;
                    SaldoEsperado = esperado;
                    return Page();
                }
                aut = autRes;
            }

            caja.FechaCierre = DateTime.Now;
            caja.EfectivoEsperado = esperado;
            caja.EfectivoContado = EfectivoContado;
            caja.Diferencia = diferencia;
            caja.ComentarioDiferencia = ComentarioDiferencia;
            caja.Estado = "Cerrada";

            await _context.SaveChangesAsync();

            if (diferencia != 0)
            {
                await _autorizaciones.CerrarAutorizacionAsync(aut, empleadoId,
                    AutorizacionService.Acciones.CorteConDiferencia, $"CAJA-{caja.IdCajaTurno}",
                    ComentarioDiferencia!,
                    $"Corte de caja #{caja.IdCajaTurno} con diferencia de ${diferencia:0.00} " +
                    $"(esperado ${esperado:0.00}, contado ${EfectivoContado:0.00}). Comentario: {ComentarioDiferencia}");
            }

            TempData["SuccessMessage"] = "Corte realizado y turno cerrado correctamente.";
            return RedirectToPage("/Index");
        }
    }
}