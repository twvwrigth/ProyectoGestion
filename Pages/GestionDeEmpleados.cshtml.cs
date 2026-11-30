using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado")]
public class GestionDeEmpleadosModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public GestionDeEmpleadosModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Empleado> EmpleadosList { get; set; } = new();
    public List<Rol> RolesList { get; set; } = new();
    public List<Laboratorio> LaboratoriosList { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public int? FiltroRol { get; set; }
    // EMP-01: filtro por laboratorio.
    [BindProperty(SupportsGet = true)] public int? FiltroLaboratorio { get; set; }
    // EMP-02: filtro por estado ("activo" / "inactivo").
    [BindProperty(SupportsGet = true)] public string? FiltroEstado { get; set; }

    // EMP-06: el nombre solo admite letras (con acentos y ñ).
    [BindProperty] [Required] [RegularExpression(@"^[a-zA-ZáéíóúÁÉÍÓÚñÑ\s]+$", ErrorMessage = "Solo se permiten letras.")] public string Nombre { get; set; } = string.Empty;
    [BindProperty] [Required] public string Usuario { get; set; } = string.Empty;
    [BindProperty] public string ContrasenaTemporal { get; set; } = string.Empty;
    [BindProperty] public int Rol { get; set; }
    [BindProperty] public int? IdLaboratorio { get; set; }

    [BindProperty] public int EditId { get; set; }
    // EMP-06: el nombre solo admite letras (con acentos y ñ).
    [BindProperty] [Required] [RegularExpression(@"^[a-zA-ZáéíóúÁÉÍÓÚñÑ\s]+$", ErrorMessage = "Solo se permiten letras.")] public string EditNombre { get; set; } = string.Empty;
    [BindProperty] [Required] public string EditUsuario { get; set; } = string.Empty;
    [BindProperty] public int EditRol { get; set; }
    [BindProperty] public int? EditLaboratorio { get; set; }
    [BindProperty] public string? EditNuevaContrasena { get; set; }

    public async Task OnGetAsync()
    {
        await CargarCatalogosYListaAsync();
    }

    private async Task CargarCatalogosYListaAsync()
    {
        RolesList = await _context.Roles.AsNoTracking().OrderBy(r => r.NombreRol).ToListAsync();
        // EMP-07: el catálogo trae TODOS los laboratorios (también los
        // inactivos), como el original: un empleado puede asignarse a un
        // laboratorio inactivo (p. ej. para reactivarlo vía reasignación).
        LaboratoriosList = await _context.Laboratorios.AsNoTracking().OrderBy(l => l.Nombre).ToListAsync();

        var query = _context.Empleados
            .AsNoTracking()
            .Include(e => e.IdRolNavigation)
            .Include(e => e.IdLaboratorioNavigation)
            .AsQueryable();

        if (FiltroRol.HasValue && FiltroRol.Value > 0)
        {
            query = query.Where(e => e.IdRol == FiltroRol.Value);
        }

        // EMP-01: filtro por laboratorio.
        if (FiltroLaboratorio.HasValue && FiltroLaboratorio.Value > 0)
        {
            query = query.Where(e => e.IdLaboratorio == FiltroLaboratorio.Value);
        }

        // EMP-02: filtro por estado.
        if (!string.IsNullOrWhiteSpace(FiltroEstado))
        {
            if (FiltroEstado == "activo")
                query = query.Where(e => e.Activo);
            else if (FiltroEstado == "inactivo")
                query = query.Where(e => !e.Activo);
        }

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim().ToLower();
            // EMP-03: la búsqueda cubre también el ID ("EMP-000005", "5") y
            // el nombre del laboratorio ("Central").
            int? idBusqueda = null;
            string bId = b.StartsWith("emp-") ? b.Substring(4) : b;
            string bIdSinCeros = bId.TrimStart('0');
            if (bIdSinCeros.Length > 0 && int.TryParse(bIdSinCeros, out int idParsed))
                idBusqueda = idParsed;

            query = query.Where(e => e.Nombre.ToLower().Contains(b)
                || e.Usuario.ToLower().Contains(b)
                || (idBusqueda.HasValue && e.IdEmpleado == idBusqueda.Value)
                || (e.IdLaboratorioNavigation != null && e.IdLaboratorioNavigation.Nombre.ToLower().Contains(b)));
        }

        EmpleadosList = await query.OrderBy(e => e.Nombre).ToListAsync();
    }

    public async Task<IActionResult> OnPostCrearAsync()
    {
        if (!TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        // Las propiedades de Editar no participan en este POST: se quitan
        // del ModelState para que no invaliden el alta (EMP-05).
        ModelState.Remove("EditId");
        ModelState.Remove("EditNombre");
        ModelState.Remove("EditUsuario");
        ModelState.Remove("EditRol");
        ModelState.Remove("EditLaboratorio");
        ModelState.Remove("EditNuevaContrasena");

        if (Rol <= 0)
            ModelState.AddModelError("Rol", "Selecciona un rol.");

        // EMP-05: si la validación del servidor falla, se vuelve a la
        // página con el modal abierto y los datos tecleados intactos.
        if (!ModelState.IsValid)
        {
            ViewData["ShowModal"] = "Crear";
            await CargarCatalogosYListaAsync();
            return Page();
        }

        string userLimpio = Usuario.Trim();
        if (await _context.Empleados.AnyAsync(e => e.Usuario.ToLower() == userLimpio.ToLower()))
        {
            ModelState.AddModelError("Usuario", "El usuario ya existe en el sistema.");
            ViewData["ShowModal"] = "Crear";
            await CargarCatalogosYListaAsync();
            return Page();
        }

        string passPlano = string.IsNullOrWhiteSpace(ContrasenaTemporal) ? "Optica123" : ContrasenaTemporal.Trim();

        var nuevo = new Empleado
        {
            Nombre = Nombre.Trim(),
            Usuario = userLimpio,
            Contrasena = PasswordHelper.HashPassword(passPlano),
            IdRol = Rol,
            IdLaboratorio = (IdLaboratorio.HasValue && IdLaboratorio.Value > 0) ? IdLaboratorio.Value : null,
            Activo = true,
            IntentosContrasena = 0
        };

        _context.Empleados.Add(nuevo);
        await _context.SaveChangesAsync();

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: encargadoId,
            idEncargado: encargadoId,
            tipoAccion: "Alta de Empleado",
            folioReferencia: nuevo.IdEmpleado.ToString(),
            cambioRealizado: $"Empleado '{nuevo.Nombre}' ({nuevo.Usuario}) registrado.",
            motivo: "Alta de personal");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Empleado '{nuevo.Nombre}' creado correctamente.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarAsync()
    {
        if (!TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        // Las propiedades de Crear no participan en este POST: se quitan
        // del ModelState para que no invaliden la edición (EMP-05).
        ModelState.Remove("Nombre");
        ModelState.Remove("Usuario");
        ModelState.Remove("ContrasenaTemporal");
        ModelState.Remove("Rol");
        ModelState.Remove("IdLaboratorio");

        if (EditRol <= 0)
            ModelState.AddModelError("EditRol", "Selecciona un rol.");

        // EMP-05: si la validación del servidor falla, se vuelve a la
        // página con el modal abierto y los datos tecleados intactos.
        if (!ModelState.IsValid)
        {
            ViewData["ShowModal"] = "Editar";
            await CargarCatalogosYListaAsync();
            return Page();
        }

        var emp = await _context.Empleados.FirstOrDefaultAsync(e => e.IdEmpleado == EditId);
        if (emp == null)
        {
            TempData["ErrorMessage"] = "El empleado no existe.";
            return RedirectToPage();
        }

        string userLimpio = EditUsuario.Trim();
        if (await _context.Empleados.AnyAsync(e => e.Usuario.ToLower() == userLimpio.ToLower() && e.IdEmpleado != emp.IdEmpleado))
        {
            ModelState.AddModelError("EditUsuario", "Ese nombre de usuario ya está asignado a otro empleado.");
            ViewData["ShowModal"] = "Editar";
            await CargarCatalogosYListaAsync();
            return Page();
        }

        emp.Nombre = EditNombre.Trim();
        emp.Usuario = userLimpio;
        emp.IdRol = EditRol;
        emp.IdLaboratorio = (EditLaboratorio.HasValue && EditLaboratorio.Value > 0) ? EditLaboratorio.Value : null;

        if (!string.IsNullOrWhiteSpace(EditNuevaContrasena))
        {
            emp.Contrasena = PasswordHelper.HashPassword(EditNuevaContrasena.Trim());
            emp.IntentosContrasena = 0;
            emp.BloqueadoHasta = null;
        }

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: encargadoId,
            idEncargado: encargadoId,
            tipoAccion: "Edición de Empleado",
            folioReferencia: emp.IdEmpleado.ToString(),
            cambioRealizado: $"Actualización de datos de '{emp.Nombre}' ({emp.Usuario}).",
            motivo: "Administración de personal");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Empleado '{emp.Nombre}' actualizado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleEstadoAsync(int id)
    {
        if (!TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        if (id == encargadoId)
        {
            TempData["ErrorMessage"] = "No puedes desactivar tu propia cuenta.";
            return RedirectToPage();
        }

        var emp = await _context.Empleados.FirstOrDefaultAsync(e => e.IdEmpleado == id);
        if (emp != null)
        {
            emp.Activo = !emp.Activo;
            _authService.RegistrarBitacoraSinGuardar(
                idEmpleado: encargadoId,
                idEncargado: encargadoId,
                tipoAccion: emp.Activo ? "Activación de Empleado" : "Baja de Empleado",
                folioReferencia: emp.IdEmpleado.ToString(),
                cambioRealizado: $"Estado de '{emp.Nombre}' cambiado a {(emp.Activo ? "Activo" : "Inactivo")}.",
                motivo: "Gestión de personal");

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Empleado '{emp.Nombre}' {(emp.Activo ? "activado" : "desactivado")}.";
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