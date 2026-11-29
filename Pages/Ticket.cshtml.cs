using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class TicketModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public TicketModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public Venta? VentaActual { get; set; }
    public Ticket? TicketInfo { get; set; }

    // T1: se acepta `folio` y el nombre original `folioVenta` (los enlaces
    // viejos con ?folioVenta=12 llegaban con folio = 0 y rebotaban a Index).
    public async Task<IActionResult> OnGetAsync(int folio = 0, int folioVenta = 0)
    {
        folio = folio != 0 ? folio : folioVenta;
        VentaActual = await _context.Venta
            .AsNoTracking()
            .Include(v => v.IdClienteNavigation)
            .Include(v => v.IdEmpleadoNavigation)
            .Include(v => v.DetallesVenta)
                .ThenInclude(d => d.IdProductoNavigation)
            .Include(v => v.Pagos)
            // T2: sin este Include el bloque "Saldo pendiente del pedido"
            // de la vista siempre era null (código muerto).
            .Include(v => v.IdPedidoNavigation)
            .FirstOrDefaultAsync(v => v.FolioVenta == folio);

        if (VentaActual == null)
        {
            TempData["ErrorMessage"] = "No se encontró el comprobante solicitado.";
            return RedirectToPage("/Index");
        }

        TicketInfo = await _context.Tickets
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.FolioVenta == folio);

        return Page();
    }
}