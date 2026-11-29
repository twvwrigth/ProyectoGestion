using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado")]
public class AutorizacionesModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public AutorizacionesModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Autorizacion> Pendientes { get; set; } = new();
    public List<Autorizacion> HistorialReciente { get; set; } = new();

    public async Task OnGetAsync()
    {
        Pendientes = await _context.Autorizaciones
            .AsNoTracking()
            .Include(a => a.IdEmpleadoSolicitaNavigation)
            .Where(a => a.Estado == "Pendiente")
            .OrderByDescending(a => a.FechaSolicitud)
            .ToListAsync();

        HistorialReciente = await _context.Autorizaciones
            .AsNoTracking()
            .Include(a => a.IdEmpleadoSolicitaNavigation)
            .Include(a => a.IdEncargadoAutorizaNavigation)
            .Where(a => a.Estado != "Pendiente")
            .OrderByDescending(a => a.FechaResolucion)
            .Take(50)
            .ToListAsync();
    }

    // AUT-01: el Encargado resuelve con SU usuario y SU clave
    // (re-autenticación verificada contra el hash con PasswordHelper,
    // nunca en texto plano) y no puede autorizar sus propias solicitudes.
    // AUT-02: el motivo es obligatorio al rechazar.
    public async Task<IActionResult> OnPostResolverAsync(int idAutorizacion, bool aprobar, string? motivoRechazo, string? usuarioEncargado, string? claveEncargado)
    {
        if (!aprobar && string.IsNullOrWhiteSpace(motivoRechazo))
        {
            TempData["ErrorMessage"] = "Para rechazar, escribe el motivo.";
            return RedirectToPage();
        }

        var solicitud = await _context.Autorizaciones
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.IdAutorizacion == idAutorizacion);
        if (solicitud == null || solicitud.Estado != "Pendiente")
        {
            TempData["ErrorMessage"] = "La solicitud no existe o ya fue resuelta.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(usuarioEncargado) || string.IsNullOrWhiteSpace(claveEncargado))
        {
            TempData["ErrorMessage"] = "Ingresa tu usuario y tu clave de Encargado para resolver la solicitud.";
            return RedirectToPage();
        }

        string usuarioLimpio = usuarioEncargado.Trim();
        var encargado = await _context.Empleados
            .Include(e => e.IdRolNavigation)
            .FirstOrDefaultAsync(e => e.Activo
                && e.Usuario == usuarioLimpio
                && e.IdRolNavigation.NombreRol == "Encargado");

        if (encargado == null || !PasswordHelper.VerifyPassword(claveEncargado, encargado.Contrasena, out bool rehash))
        {
            TempData["ErrorMessage"] = "Usuario o clave del encargado incorrectos, o el usuario no es Encargado.";
            return RedirectToPage();
        }

        if (rehash)
        {
            encargado.Contrasena = PasswordHelper.HashPassword(claveEncargado);
            await _context.SaveChangesAsync();
        }

        if (encargado.IdEmpleado == solicitud.IdEmpleadoSolicita)
        {
            TempData["ErrorMessage"] = "No puedes autorizar tu propia solicitud.";
            return RedirectToPage();
        }

        var res = await _authService.ResolverSolicitudPendienteAsync(idAutorizacion, encargado.IdEmpleado, aprobar, motivoRechazo);
        if (res.Autorizado)
            TempData["SuccessMessage"] = res.Mensaje;
        else
            TempData["ErrorMessage"] = res.Mensaje;

        return RedirectToPage();
    }
}