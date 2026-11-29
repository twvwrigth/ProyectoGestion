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
public class TableroPedidosModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public TableroPedidosModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Pedido> PedidosList { get; set; } = new();

    // Cancelaciones de pedido ya aprobadas y vigentes, por folio: el motivo
    // ya está guardado en la autorización y no se vuelve a pedir.
    public Dictionary<int, Autorizacion> AutorizacionesAprobadasPedido { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? FiltroEstado { get; set; }
    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }

    [BindProperty] public int FolioPedido { get; set; }
    [BindProperty] public string NuevoEstado { get; set; } = string.Empty;
    [BindProperty] public string? Comentario { get; set; }

    // Cancelación de pedido
    [BindProperty] public string? MotivoCancelacion { get; set; }
    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    public async Task OnGetAsync()
    {
        var query = _context.Pedidos
            .AsNoTracking()
            .Include(p => p.IdClienteNavigation)
            .Include(p => p.IdLaboratorioNavigation)
            .Include(p => p.IdCotizacionNavigation)
            .Include(p => p.HistorialPedidos).ThenInclude(h => h.IdEmpleadoNavigation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(FiltroEstado))
            query = query.Where(p => p.Estado == FiltroEstado);

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim();
            string bl = b.ToLower();
            query = query.Where(p => p.FolioPedido.ToString() == b
                                  || p.Telefono == b
                                  || p.IdClienteNavigation.Nombre.ToLower().Contains(bl));
        }

        PedidosList = await query
            .OrderBy(p => p.FechaPromesa)
            .ThenBy(p => p.FolioPedido)
            .ToListAsync();

        // Cancelaciones ya aprobadas y vigentes (últimas 2 h): el modal
        // muestra el motivo guardado y no lo vuelve a pedir.
        if (TryObtenerIdEmpleado(out int idEmp) && PedidosList.Any())
        {
            var foliosRef = PedidosList.Select(p => p.FolioPedido.ToString()).ToList();
            var limite = DateTime.Now.AddHours(-2);
            var aprobadas = await _context.Autorizaciones
                .AsNoTracking()
                .Where(a => a.IdEmpleadoSolicita == idEmp
                         && a.TipoAccion == "Cancelación de Pedido"
                         && a.Estado == "Aprobada" && !a.Usada
                         && a.FechaResolucion != null && a.FechaResolucion >= limite
                         && foliosRef.Contains(a.FolioReferencia!))
                .OrderByDescending(a => a.FechaResolucion)
                .ToListAsync();
            AutorizacionesAprobadasPedido = aprobadas
                .GroupBy(a => a.FolioReferencia!)
                .ToDictionary(g => int.Parse(g.Key), g => g.First());
        }
    }

    // Mapa de transiciones válidas (vocabulario v7 + estados del repo).
    // "Terminado" y "Recibido en óptica" son pasos diferenciados con
    // candado (decisión 4b): solo se recibe lo terminado, y solo se avisa /
    // se marca listo lo ya recibido en óptica.
    private static readonly Dictionary<string, string[]> TransicionesValidas = new()
    {
        ["Registrado"] = new[] { "En laboratorio", "En proceso" },
        ["En laboratorio"] = new[] { "En control de calidad", "Con incidencia" },
        ["En control de calidad"] = new[] { "Terminado", "Con incidencia" },
        ["En proceso"] = new[] { "Terminado", "En control de calidad", "Con incidencia" },
        ["Terminado"] = new[] { "Recibido en óptica", "Con incidencia" },
        ["Recibido en óptica"] = new[] { "Listo para entrega" },
        ["Listo para entrega"] = new[] { "Entregado" },
        ["Con incidencia"] = new[] { "En laboratorio", "En proceso" },
    };

    public async Task<IActionResult> OnPostCambiarEstadoAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var pedido = await _context.Pedidos.FirstOrDefaultAsync(p => p.FolioPedido == FolioPedido);
        if (pedido == null)
        {
            TempData["ErrorMessage"] = "Pedido no encontrado.";
            return RedirectToPage();
        }

        if (pedido.Estado == "Entregado" || pedido.Estado == "Cancelado")
        {
            TempData["ErrorMessage"] = "No se puede modificar un pedido ya entregado o cancelado.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(NuevoEstado))
        {
            TempData["ErrorMessage"] = "Selecciona el nuevo estado del pedido.";
            return RedirectToPage();
        }

        if (NuevoEstado == pedido.Estado)
        {
            TempData["SuccessMessage"] = $"El pedido #{pedido.FolioPedido} ya estaba en '{pedido.Estado}'; no se hizo ningún cambio.";
            return RedirectToPage();
        }

        if (!TransicionesValidas.TryGetValue(pedido.Estado, out var permitidos) || !permitidos.Contains(NuevoEstado))
        {
            TempData["ErrorMessage"] = $"No se puede pasar el pedido #{pedido.FolioPedido} de '{pedido.Estado}' a '{NuevoEstado}'.";
            return RedirectToPage();
        }

        if (NuevoEstado == "Con incidencia" && string.IsNullOrWhiteSpace(Comentario))
        {
            TempData["ErrorMessage"] = "Indica el motivo de la incidencia.";
            return RedirectToPage();
        }

        if (NuevoEstado == "Entregado")
        {
            if (pedido.SaldoPendiente > 0m)
            {
                // T4: con saldo pendiente no se bloquea la entrega, se
                // redirige a caja para liquidarlo (el grupo 2 implementa
                // /Index?folioPedido=N).
                return RedirectToPage("/Index", new { folioPedido = pedido.FolioPedido });
            }
            pedido.FechaEntregaReal = DateTime.Now;
        }

        pedido.Estado = NuevoEstado;

        _context.HistorialPedido.Add(new HistorialPedido
        {
            FolioPedido = pedido.FolioPedido,
            IdEmpleado = empleadoId,
            Estado = NuevoEstado,
            FechaCambio = DateTime.Now,
            Comentario = string.IsNullOrWhiteSpace(Comentario) ? $"Cambio a {NuevoEstado}" : Comentario.Trim()
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} actualizado a '{NuevoEstado}'.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCancelarPedidoAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        // Si la cancelación ya fue aprobada, el motivo está guardado en la
        // autorización: no se vuelve a pedir. Si no hay aprobada vigente,
        // el motivo es obligatorio (queda en la solicitud nueva).
        var authAprobada = await _authService.BuscarAprobadaVigenteAsync(
            empleadoId, "Cancelación de Pedido", FolioPedido.ToString());
        string motivoFinal = !string.IsNullOrWhiteSpace(MotivoCancelacion)
            ? MotivoCancelacion.Trim()
            : authAprobada?.Motivo?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(motivoFinal))
        {
            TempData["ErrorMessage"] = "Debes indicar el motivo de la cancelación del pedido.";
            return RedirectToPage();
        }

        var pedido = await _context.Pedidos
            .Include(p => p.IdCotizacionNavigation)
            .FirstOrDefaultAsync(p => p.FolioPedido == FolioPedido);

        if (pedido == null || pedido.Estado == "Entregado" || pedido.Estado == "Cancelado")
        {
            TempData["ErrorMessage"] = "El pedido no se puede cancelar en su estado actual.";
            return RedirectToPage();
        }

        var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: empleadoId,
            esEncargadoActual: User.IsInRole("Encargado"),
            tipoAccion: "Cancelación de Pedido",
            folioReferencia: pedido.FolioPedido.ToString(),
            motivo: motivoFinal,
            detalle: $"Cancelación Pedido #{pedido.FolioPedido} (Anticipo pagado: ${pedido.AnticipoTotal:0.00})",
            usuarioEncargado: EncargadoUsuario,
            contrasenaEncargado: EncargadoContrasena,
            idAutorizacionPrevia: IdAutorizacionAprobada);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        // Reintegrar armazón si venía de cotización con producto físico
        if (!string.IsNullOrWhiteSpace(pedido.IdCotizacionNavigation.DetalleCotizacion))
        {
            try
            {
                using var doc = JsonDocument.Parse(pedido.IdCotizacionNavigation.DetalleCotizacion);
                if (doc.RootElement.TryGetProperty("IdProducto", out var propId) && propId.ValueKind == JsonValueKind.Number)
                {
                    int prodId = propId.GetInt32();
                    var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == prodId);
                    if (prod != null) prod.Existencia = (prod.Existencia ?? 0) + 1;
                }
            }
            catch { }
        }

        pedido.Estado = "Cancelado";

        _context.HistorialPedido.Add(new HistorialPedido
        {
            FolioPedido = pedido.FolioPedido,
            IdEmpleado = empleadoId,
            Estado = "Cancelado",
            FechaCambio = DateTime.Now,
            Comentario = $"Cancelado. Motivo: {motivoFinal}"
        });

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: empleadoId,
            idEncargado: resAuth.IdEncargadoAutoriza ?? empleadoId,
            tipoAccion: "Cancelación de Pedido",
            folioReferencia: pedido.FolioPedido.ToString(),
            cambioRealizado: $"Pedido #{pedido.FolioPedido} cancelado.",
            motivo: motivoFinal);

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} cancelado correctamente.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}