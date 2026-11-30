using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class ReparacionesModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public ReparacionesModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<Reparacion> ReparacionesList { get; set; } = new();
    public List<Cliente> ClientesList { get; set; } = new();

    // Comprobante de la reparación recién creada (?comprobante=folio).
    public Reparacion? Comprobante { get; set; }

    // Búsqueda y filtros del tablero (GET): texto, estado y entregadas.
    public string? Buscar { get; set; }
    public string EstadoFiltro { get; set; } = "Todos";
    public bool VerEntregadas { get; set; }
    public int EntregadasOcultas { get; set; }

    [BindProperty] public int IdCliente { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string Descripcion { get; set; } = string.Empty;
    [BindProperty] public string? EstadoFalla { get; set; }
    [BindProperty] public string? EstadoLentes { get; set; }
    [BindProperty] public decimal PrecioEstimado { get; set; }
    [BindProperty] public DateOnly? FechaEstimada { get; set; }

    [BindProperty] public int FolioActualizar { get; set; }
    [BindProperty] public string NuevoEstado { get; set; } = string.Empty;
    [BindProperty] public bool? ReparacionExito { get; set; }
    [BindProperty] public string? Comentario { get; set; }

    public async Task OnGetAsync(int? comprobante, string? buscar, string? estado, bool verEntregadas = false)
    {
        Buscar = buscar?.Trim();
        EstadoFiltro = string.IsNullOrWhiteSpace(estado) ? "Todos" : estado.Trim();
        VerEntregadas = verEntregadas;

        ClientesList = await _context.Clientes.AsNoTracking().OrderBy(c => c.Nombre).ToListAsync();

        var query = _context.Reparaciones
            .AsNoTracking()
            .Include(r => r.IdClienteNavigation)
            .Include(r => r.IdEmpleadoNavigation)
            .Include(r => r.HistorialReparacions).ThenInclude(h => h.IdEmpleadoNavigation)
            .AsQueryable();

        // Las entregadas se ocultan por defecto; el botón las muestra.
        if (!VerEntregadas)
        {
            EntregadasOcultas = await _context.Reparaciones.CountAsync(r => r.Estado == "Entregada");
            query = query.Where(r => r.Estado != "Entregada");
        }

        if (EstadoFiltro != "Todos")
            query = query.Where(r => r.Estado == EstadoFiltro);

        // Buscar por nombre del cliente o por teléfono (el registrado en la
        // reparación o el del cliente).
        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            var b = Buscar;
            query = query.Where(r => r.IdClienteNavigation.Nombre.Contains(b)
                || (r.Telefono != null && r.Telefono.Contains(b))
                || (r.IdClienteNavigation.Telefono != null && r.IdClienteNavigation.Telefono.Contains(b)));
        }

        ReparacionesList = await query
            .OrderByDescending(r => r.FolioReparacion)
            .Take(80)
            .ToListAsync();

        if (comprobante.HasValue)
        {
            Comprobante = await _context.Reparaciones
                .Include(r => r.IdClienteNavigation)
                .Include(r => r.IdEmpleadoNavigation)
                .FirstOrDefaultAsync(r => r.FolioReparacion == comprobante.Value);
        }
    }

    public async Task<IActionResult> OnPostCrearReparacionAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        if (IdCliente <= 0)
        {
            TempData["ErrorMessage"] = "Selecciona un cliente y describe la reparación.";
            return RedirectToPage();
        }

        var cliente = await _context.Clientes.FindAsync(IdCliente);
        if (cliente == null)
        {
            TempData["ErrorMessage"] = "Selecciona un cliente válido.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(Descripcion) || string.IsNullOrWhiteSpace(EstadoLentes))
        {
            TempData["ErrorMessage"] = "La descripción del lente y el estado en que llega son obligatorios.";
            return RedirectToPage();
        }

        // La falla es el tipo elegido; con "Otro" se escribe a mano (el
        // campo oculto EstadoFalla ya trae el texto sincronizado por JS).
        if (string.IsNullOrWhiteSpace(EstadoFalla))
        {
            TempData["ErrorMessage"] = "Indica la falla o el tipo de reparación.";
            return RedirectToPage();
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var rep = new Reparacion
        {
            IdCliente = IdCliente,
            IdEmpleado = empleadoId,
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? cliente.Telefono : Telefono.Trim(),
            Descripcion = Descripcion.Trim(),
            EstadoFalla = EstadoFalla?.Trim(),
            EstadoLentes = EstadoLentes?.Trim(),
            PrecioEstimado = decimal.Round(Math.Max(0m, PrecioEstimado), 2),
            FechaRegistro = hoy,
            FechaEstimada = FechaEstimada ?? hoy.AddDays(7),
            Estado = "Recibida"
        };

        _context.Reparaciones.Add(rep);
        await _context.SaveChangesAsync();

        _context.HistorialReparacions.Add(new HistorialReparacion
        {
            FolioReparacion = rep.FolioReparacion,
            IdEmpleado = empleadoId,
            Estado = "Recibida",
            FechaCambio = DateTime.Now,
            Comentario = "Orden de reparación recibida en mostrador."
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Orden de reparación #{rep.FolioReparacion} registrada.";
        return RedirectToPage(new { comprobante = rep.FolioReparacion });
    }

    // Mapa de transiciones válidas (repo). "Entregada" no se escribe
    // directo: desde "Lista" se cobra en caja (R2) y desde
    // "No reparable" se entrega sin cobro.
    private static readonly Dictionary<string, string[]> TransicionesValidas = new()
    {
        ["Recibida"] = new[] { "En reparación", "No reparable" },
        ["En reparación"] = new[] { "Lista", "No reparable" },
        ["Lista"] = new[] { "Entregada" },
        ["No reparable"] = new[] { "Entregada" },
    };

    public async Task<IActionResult> OnPostActualizarEstadoAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var rep = await _context.Reparaciones.FirstOrDefaultAsync(r => r.FolioReparacion == FolioActualizar);
        if (rep == null)
        {
            TempData["ErrorMessage"] = "Orden de reparación no encontrada.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(NuevoEstado))
        {
            TempData["ErrorMessage"] = "Selecciona el nuevo estado.";
            return RedirectToPage();
        }

        if (NuevoEstado == rep.Estado)
        {
            TempData["SuccessMessage"] = $"La reparación #{rep.FolioReparacion} ya estaba en '{rep.Estado}'; no se hizo ningún cambio.";
            return RedirectToPage();
        }

        if (!TransicionesValidas.TryGetValue(rep.Estado, out var permitidos) || !permitidos.Contains(NuevoEstado))
        {
            TempData["ErrorMessage"] = $"No se puede pasar la reparación #{rep.FolioReparacion} de '{rep.Estado}' a '{NuevoEstado}'.";
            return RedirectToPage();
        }

        if (NuevoEstado == "No reparable" && string.IsNullOrWhiteSpace(Comentario))
        {
            TempData["ErrorMessage"] = "Indica el motivo por el que no es reparable.";
            return RedirectToPage();
        }

        string estadoAnterior = rep.Estado;

        if (NuevoEstado == "Entregada" && estadoAnterior == "Lista")
        {
            // R2: la entrega con cobro pasa por caja (el grupo 2
            // implementa /Index?folioReparacion=N).
            return RedirectToPage("/Index", new { folioReparacion = rep.FolioReparacion });
        }

        rep.Estado = NuevoEstado;
        if (NuevoEstado == "Entregada")
        {
            rep.FechaEntrega = DateOnly.FromDateTime(DateTime.Today);
            rep.ReparacionExito = estadoAnterior == "No reparable" ? false : true;
        }

        _context.HistorialReparacions.Add(new HistorialReparacion
        {
            FolioReparacion = rep.FolioReparacion,
            IdEmpleado = empleadoId,
            Estado = NuevoEstado,
            FechaCambio = DateTime.Now,
            Comentario = NuevoEstado == "Entregada" && estadoAnterior == "No reparable"
                ? "Entregada sin cobro: no fue reparable."
                : (string.IsNullOrWhiteSpace(Comentario) ? $"Estado cambiado a {NuevoEstado}" : Comentario.Trim())
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Reparación #{rep.FolioReparacion} actualizada a '{NuevoEstado}'.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}