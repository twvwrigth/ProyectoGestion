using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado")]
public class GestionDeLaboratoriosModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public GestionDeLaboratoriosModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<Laboratorio> LaboratoriosList { get; set; } = new();

    [BindProperty] public string Nombre { get; set; } = string.Empty;
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? TiempoEntrega { get; set; }
    [BindProperty] public string? TipoLaboratorio { get; set; }

    [BindProperty] public int EditId { get; set; }
    [BindProperty] public string EditNombre { get; set; } = string.Empty;
    [BindProperty] public string? EditTelefono { get; set; }
    [BindProperty] public string? EditTiempoEntrega { get; set; }
    [BindProperty] public string? EditTipoLaboratorio { get; set; }

    public async Task OnGetAsync()
    {
        // LAB-01: se incluyen los empleados asignados para la columna
        // "Laboratoristas" y el modal "Gestionar usuarios".
        LaboratoriosList = await _context.Laboratorios
            .AsNoTracking()
            .Include(l => l.Empleados)
            .OrderBy(l => l.Nombre)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCrearAsync()
    {
        if (string.IsNullOrWhiteSpace(Nombre))
        {
            TempData["ErrorMessage"] = "El nombre del laboratorio es obligatorio.";
            return RedirectToPage();
        }

        _context.Laboratorios.Add(new Laboratorio
        {
            Nombre = Nombre.Trim(),
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
            TiempoEntrega = string.IsNullOrWhiteSpace(TiempoEntrega) ? "3 a 5 días" : TiempoEntrega.Trim(),
            TipoLaboratorio = string.IsNullOrWhiteSpace(TipoLaboratorio) ? "Externo" : TipoLaboratorio.Trim(),
            Activo = true
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Laboratorio registrado correctamente.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarAsync()
    {
        var lab = await _context.Laboratorios.FirstOrDefaultAsync(l => l.IdLaboratorio == EditId);
        if (lab == null || string.IsNullOrWhiteSpace(EditNombre))
        {
            TempData["ErrorMessage"] = "Datos de laboratorio inválidos.";
            return RedirectToPage();
        }

        lab.Nombre = EditNombre.Trim();
        lab.Telefono = string.IsNullOrWhiteSpace(EditTelefono) ? null : EditTelefono.Trim();
        lab.TiempoEntrega = string.IsNullOrWhiteSpace(EditTiempoEntrega) ? null : EditTiempoEntrega.Trim();
        lab.TipoLaboratorio = string.IsNullOrWhiteSpace(EditTipoLaboratorio) ? null : EditTipoLaboratorio.Trim();

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Laboratorio actualizado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleEstadoAsync(int id)
    {
        var lab = await _context.Laboratorios.FirstOrDefaultAsync(l => l.IdLaboratorio == id);
        if (lab != null)
        {
            lab.Activo = !lab.Activo;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Laboratorio '{lab.Nombre}' {(lab.Activo ? "activado" : "desactivado")}.";
        }
        return RedirectToPage();
    }

    // LAB-03: alta de un laboratorista asignado a este laboratorio.
    // Adaptación al diseño v7 (ver reporte §3.18): el original pedía
    // correo y guardaba la clave en texto plano; aquí se acepta nombre
    // de usuario (los datos reales son usuarios como 'cdominguez', no
    // correos) y la clave se guarda con hash (PasswordHelper).
    public async Task<IActionResult> OnPostCrearUsuarioLaboratorioAsync(int laboratorioId, string nombreEmpleado, string usuario, string? passwordTemporal)
    {
        var lab = await _context.Laboratorios.FirstOrDefaultAsync(l => l.IdLaboratorio == laboratorioId);
        if (lab == null)
        {
            TempData["ErrorMessage"] = "El laboratorio no existe.";
            return RedirectToPage();
        }

        if (string.IsNullOrWhiteSpace(nombreEmpleado) || string.IsNullOrWhiteSpace(usuario))
        {
            TempData["ErrorMessage"] = "El nombre y el usuario del laboratorista son obligatorios.";
            return RedirectToPage();
        }

        string usuarioLimpio = usuario.Trim();
        if (await _context.Empleados.AnyAsync(e => e.Usuario.ToLower() == usuarioLimpio.ToLower()))
        {
            // LAB-05: se usa la clave ErrorMessage, que sí cubre la
            // alerta global del _Layout (ErrorUsuario no la cubría).
            TempData["ErrorMessage"] = "El usuario ya se encuentra registrado.";
            return RedirectToPage();
        }

        var rolLab = await _context.Roles.FirstOrDefaultAsync(r => r.NombreRol == "Laboratorista");
        if (rolLab == null)
        {
            TempData["ErrorMessage"] = "No existe el rol 'Laboratorista' en el sistema.";
            return RedirectToPage();
        }

        string passwordAsignada = string.IsNullOrWhiteSpace(passwordTemporal)
            ? "contrasena" + usuarioLimpio
            : passwordTemporal.Trim();

        var nuevoEmpleado = new Empleado
        {
            IdLaboratorio = laboratorioId,
            IdRol = rolLab.IdRol,
            Nombre = nombreEmpleado.Trim(),
            Usuario = usuarioLimpio,
            Contrasena = PasswordHelper.HashPassword(passwordAsignada),
            Activo = true,
            IntentosContrasena = 0
        };

        _context.Empleados.Add(nuevoEmpleado);
        await _context.SaveChangesAsync();

        TempData["MensajeUsuarioCreado"] = $"El laboratorista '{nuevoEmpleado.Nombre}' ha sido creado exitosamente.";
        return RedirectToPage();
    }

    // LAB-04: activar / desactivar un usuario del laboratorio.
    public async Task<IActionResult> OnPostDesactivarUsuarioAsync(int usuarioId)
    {
        if (!TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        if (usuarioId == encargadoId)
        {
            TempData["ErrorMessage"] = "No puedes desactivar tu propia cuenta.";
            return RedirectToPage();
        }

        var empleado = await _context.Empleados.FirstOrDefaultAsync(e => e.IdEmpleado == usuarioId);
        if (empleado != null)
        {
            empleado.Activo = false;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Usuario '{empleado.Nombre}' desactivado.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostActivarUsuarioAsync(int usuarioId)
    {
        var empleado = await _context.Empleados.FirstOrDefaultAsync(e => e.IdEmpleado == usuarioId);
        if (empleado != null)
        {
            empleado.Activo = true;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Usuario '{empleado.Nombre}' activado.";
        }
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}