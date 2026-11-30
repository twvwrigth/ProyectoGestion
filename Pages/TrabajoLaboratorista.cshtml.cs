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

[Authorize(Roles = "Laboratorista,Encargado")]
public class TrabajoLaboratoristaModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public TrabajoLaboratoristaModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public Empleado? OperadorActual { get; set; }
    public List<Pedido> OrdenesLaboratorio { get; set; } = new();

    public async Task OnGetAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
        {
            TempData["ErrorMessage"] = "No se encontró el empleado.";
            return;
        }

        OperadorActual = await _context.Empleados
            .AsNoTracking()
            .Include(e => e.IdLaboratorioNavigation)
            .FirstOrDefaultAsync(e => e.IdEmpleado == empleadoId);

        if (OperadorActual == null)
        {
            TempData["ErrorMessage"] = "No se encontró el empleado.";
            return;
        }

        // W5: el laboratorista sin laboratorio asignado NO ve todos los
        // pedidos; el encargado general sí ve todos sin tener uno asignado.
        bool esEncargado = User.IsInRole("Encargado") || User.IsInRole("Admin");
        if (!esEncargado && !OperadorActual.IdLaboratorio.HasValue)
        {
            TempData["ErrorMessage"] = "No tienes un laboratorio asignado.";
            return;
        }

        var query = _context.Pedidos
            .AsNoTracking()
            .Include(p => p.IdClienteNavigation)
            .Include(p => p.IdLaboratorioNavigation)
            .Include(p => p.IdCotizacionNavigation)
                .ThenInclude(c => c.IdRecetaNavigation)
            .Where(p => p.Estado == "Registrado" || p.Estado == "En proceso"
                     || p.Estado == "En laboratorio" || p.Estado == "En control de calidad"
                     || p.Estado == "Con incidencia")
            .AsQueryable();

        // Si el laboratorista tiene laboratorio específico asignado, filtrar por su laboratorio
        if (!esEncargado && OperadorActual.IdLaboratorio.HasValue)
        {
            query = query.Where(p => p.IdLaboratorio == OperadorActual.IdLaboratorio.Value);
        }

        OrdenesLaboratorio = await query
            .OrderBy(p => p.FechaPromesa)
            .ThenBy(p => p.FolioPedido)
            .ToListAsync();
    }

    // Mapa de transiciones válidas en taller (vocabulario v7). W4: el
    // taller termina en "Terminado"; la recepción en óptica es después,
    // en el tablero (T2). W1/W2: "Registrado" y "Con incidencia" se
    // inician / reanudan a "En laboratorio".
    private static readonly Dictionary<string, string[]> TransicionesValidas = new()
    {
        ["Registrado"] = new[] { "En laboratorio", "Con incidencia" },
        ["Con incidencia"] = new[] { "En laboratorio" },
        ["En laboratorio"] = new[] { "En control de calidad", "Con incidencia" },
        ["En control de calidad"] = new[] { "Terminado", "Con incidencia" },
        ["En proceso"] = new[] { "Terminado", "Con incidencia" },
    };

    public async Task<IActionResult> OnPostAvanzarTrabajoAsync(int folioPedido, string siguienteEstado, string? notasTecnicas)
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var pedido = await _context.Pedidos.FirstOrDefaultAsync(p => p.FolioPedido == folioPedido);
        if (pedido == null)
        {
            TempData["ErrorMessage"] = "Orden no encontrada.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(siguienteEstado))
        {
            TempData["ErrorMessage"] = "Selecciona el siguiente estado.";
            return RedirectToPage();
        }

        if (!TransicionesValidas.TryGetValue(pedido.Estado, out var permitidos) || !permitidos.Contains(siguienteEstado))
        {
            TempData["ErrorMessage"] = $"No puedes saltar de '{pedido.Estado}' a '{siguienteEstado}'.";
            return RedirectToPage();
        }

        pedido.Estado = siguienteEstado;

        _context.HistorialPedido.Add(new HistorialPedido
        {
            FolioPedido = pedido.FolioPedido,
            IdEmpleado = empleadoId,
            Estado = siguienteEstado,
            FechaCambio = DateTime.Now,
            Comentario = siguienteEstado == "Con incidencia"
                ? $"Incidencia reportada por laboratorio: {(string.IsNullOrWhiteSpace(notasTecnicas) ? "sin motivo registrado" : notasTecnicas.Trim())}"
                : (string.IsNullOrWhiteSpace(notasTecnicas)
                    ? $"Actualizado en taller a '{siguienteEstado}'."
                    : notasTecnicas.Trim())
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Orden #{pedido.FolioPedido} actualizada a '{siguienteEstado}'.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}