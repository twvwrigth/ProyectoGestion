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

// BIT-01: Encargado y Vendedor pueden consultarla (como el original).
[Authorize(Roles = "Encargado,Vendedor")]
public class BitacoraModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public BitacoraModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<Bitacora> Registros { get; set; } = new();

    // BIT-03: las 9 acciones sensibles de HU-03.
    public List<string> TiposAccion { get; set; } = new()
    {
        "RetiroEfectivo",
        "CorteConDiferencia",
        "CancelacionVenta",
        "Cancelación de Pedido",
        "Devolucion",
        "Descuento",
        "AnticipoMenorMinimo",
        "PrecioVenta",
        "CambioFormaPago",
        "AjusteInventario",
        "BajaProducto"
    };

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? FechaDesde { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? FechaHasta { get; set; }
    [BindProperty(SupportsGet = true)] public string? TipoAccion { get; set; }
    [BindProperty(SupportsGet = true)] public string? Estado { get; set; }

    public async Task OnGetAsync()
    {
        var query = _context.Bitacoras
            .AsNoTracking()
            .Include(b => b.IdEmpleadoNavigation)
            .Include(b => b.IdEncargadoNavigation)
            .AsQueryable();

        // BIT-02: el Vendedor solo ve sus propios registros.
        if (!User.IsInRole("Encargado"))
        {
            if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int idEmpleadoActual))
                query = query.Where(b => b.IdEmpleado == idEmpleadoActual);
            else
                query = query.Where(b => false);
        }

        // BIT-03: filtro por tipo de acción. Se usa Contains (no ==)
        // porque el staging registra las resoluciones con prefijo
        // ("Aprobación: CancelacionVenta", "Rechazo: ..."), no el tipo pelado.
        if (!string.IsNullOrWhiteSpace(TipoAccion))
        {
            query = query.Where(b => b.TipoAccion != null && b.TipoAccion.Contains(TipoAccion));
        }

        // BIT-04: filtro por estado (Aprobada / Rechazada).
        if (!string.IsNullOrWhiteSpace(Estado))
        {
            query = query.Where(b => b.Estado == Estado);
        }

        if (FechaDesde.HasValue)
        {
            query = query.Where(b => b.FechaReporte >= FechaDesde.Value);
        }

        if (FechaHasta.HasValue)
        {
            query = query.Where(b => b.FechaReporte <= FechaHasta.Value);
        }

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim().ToLower();
            query = query.Where(x => (x.TipoAccion != null && x.TipoAccion.ToLower().Contains(b))
                                  || (x.FolioReferencia != null && x.FolioReferencia.ToLower().Contains(b))
                                  || (x.CambioRealizado != null && x.CambioRealizado.ToLower().Contains(b))
                                  || (x.Motivo != null && x.Motivo.ToLower().Contains(b))
                                  || x.IdEmpleadoNavigation.Nombre.ToLower().Contains(b));
        }

        Registros = await query
            .OrderByDescending(b => b.IdReporte)
            .Take(200)
            .ToListAsync();
    }
}