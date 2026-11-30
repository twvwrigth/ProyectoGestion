using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[AllowAnonymous]
public class loginModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public loginModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    [BindProperty]
    [Required(ErrorMessage = "Ingresa tu usuario.")]
    public string Usuario { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Ingresa tu contraseña.")]
    public string Contrasena { get; set; } = string.Empty;

    public string? MensajeError { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity != null && User.Identity.IsAuthenticated)
        {
            return RedirigirPorRol(User.FindFirstValue(ClaimTypes.Role) ?? "");
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        string userInput = Usuario.Trim();
        var empleado = await _context.Empleados
            .Include(e => e.IdRolNavigation)
            .FirstOrDefaultAsync(e => e.Usuario == userInput);

        if (empleado == null || !empleado.Activo)
        {
            MensajeError = "Credenciales inválidas o cuenta desactivada.";
            return Page();
        }

        if (empleado.BloqueadoHasta.HasValue && empleado.BloqueadoHasta.Value > DateTime.Now)
        {
            MensajeError = $"Cuenta bloqueada temporalmente hasta {empleado.BloqueadoHasta.Value:HH:mm:ss}.";
            return Page();
        }

        bool valida = PasswordHelper.VerifyPassword(Contrasena, empleado.Contrasena, out bool needsRehash);
        if (!valida)
        {
            int intentos = (empleado.IntentosContrasena ?? 0) + 1;
            empleado.IntentosContrasena = intentos;
            if (intentos >= 5)
            {
                empleado.BloqueadoHasta = DateTime.Now.AddMinutes(15);
                empleado.IntentosContrasena = 0;
                MensajeError = "Demasiados intentos fallidos. Cuenta bloqueada por 15 minutos.";
            }
            else
            {
                MensajeError = $"Contraseña incorrecta. Intento {intentos} de 5.";
            }

            await _context.SaveChangesAsync();
            return Page();
        }

        empleado.IntentosContrasena = 0;
        empleado.BloqueadoHasta = null;
        if (needsRehash)
        {
            empleado.Contrasena = PasswordHelper.HashPassword(Contrasena);
        }
        await _context.SaveChangesAsync();

        string rolNombre = empleado.IdRolNavigation.NombreRol;

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, empleado.IdEmpleado.ToString()),
            new Claim(ClaimTypes.Name, empleado.Nombre),
            new Claim("UsuarioLogin", empleado.Usuario),
            new Claim(ClaimTypes.Role, rolNombre)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });

        return RedirigirPorRol(rolNombre);
    }

    private IActionResult RedirigirPorRol(string rol)
    {
        return rol switch
        {
            "Optometrista" => RedirectToPage("/listaEspera"),
            "Laboratorista" => RedirectToPage("/TrabajoLaboratorista"),
            _ => RedirectToPage("/Index")
        };
    }
}