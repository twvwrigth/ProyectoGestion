using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;

namespace Proyecto.Pages
{
    [Authorize(Roles = "Encargado")] // Restringido solo a encargados
    public class HistorialModel : PageModel
    {
        private readonly MiApplicationDbContext _context;

        public HistorialModel(MiApplicationDbContext context)
        {
            _context = context;
        }

        public List<CajaTurno> Cortes { get; set; } = new();

        // Filtros, copiados de Empleados: se ligan por GET y se aplican en
        // el servidor al enviar el formulario (Buscar / Aplicar Filtros).
        [BindProperty(SupportsGet = true)]
        public string? BuscarEmpleado { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? FiltroDiferencia { get; set; }

        public bool HayFiltrosActivos =>
            !string.IsNullOrWhiteSpace(BuscarEmpleado) ||
            (!string.IsNullOrWhiteSpace(FiltroDiferencia) && FiltroDiferencia != "todas");

        public async Task OnGetAsync()
        {
            // Trae todos los turnos cerrados, incluyendo el nombre del empleado
            var query = _context.CajaTurno
                .Include(c => c.IdEmpleadoNavigation)
                .Where(c => c.Estado == "Cerrada");

            if (!string.IsNullOrWhiteSpace(BuscarEmpleado))
            {
                var texto = BuscarEmpleado.Trim();
                query = query.Where(c => c.IdEmpleadoNavigation.Nombre.Contains(texto));
            }
            if (!string.IsNullOrWhiteSpace(FiltroDiferencia) && FiltroDiferencia != "todas")
            {
                query = FiltroDiferencia switch
                {
                    "cuadrada" => query.Where(c => c.Diferencia == 0 || c.Diferencia == null),
                    "sobrante" => query.Where(c => c.Diferencia > 0),
                    "faltante" => query.Where(c => c.Diferencia < 0),
                    _ => query
                };
            }

            Cortes = await query
                .OrderByDescending(c => c.FechaCierre)
                .ToListAsync();
        }
    }
}