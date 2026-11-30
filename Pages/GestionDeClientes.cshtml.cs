using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor,Optometrista")]
public class GestionDeClientesModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public GestionDeClientesModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<Cliente> ClientesList { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }

    [BindProperty] [Required] public string Nombre { get; set; } = string.Empty;
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public bool AvisoPrivacidad { get; set; }

    [BindProperty] public int EditId { get; set; }
    [BindProperty] [Required] public string EditNombre { get; set; } = string.Empty;
    [BindProperty] public string? EditTelefono { get; set; }
    [BindProperty] public bool EditAvisoPrivacidad { get; set; }

    public async Task OnGetAsync()
    {
        var query = _context.Clientes
            .AsNoTracking()
            .Include(c => c.Receta)
            .Include(c => c.Pedidos)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim().ToLower();
            // G1: búsqueda por ID ("CLI-000001" o numérico) además de nombre y teléfono.
            string terminoId = Buscar.Trim().StartsWith("CLI-", StringComparison.OrdinalIgnoreCase)
                ? Buscar.Trim()[4..]
                : Buscar.Trim();
            int? idBusqueda = int.TryParse(terminoId, out int idParsed) ? idParsed : null;
            query = query.Where(c => c.Nombre.ToLower().Contains(b) || (c.Telefono != null && c.Telefono.Contains(b))
                || (idBusqueda.HasValue && c.IdCliente == idBusqueda.Value));
        }

        ClientesList = await query
            .OrderBy(c => c.Nombre)
            .Take(150)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCrearAsync()
    {
        if (string.IsNullOrWhiteSpace(Nombre))
        {
            TempData["ErrorMessage"] = "El nombre del paciente es obligatorio.";
            return RedirectToPage();
        }

        // G2: el teléfono es opcional, pero si se captura debe tener exactamente 10 dígitos.
        if (!string.IsNullOrWhiteSpace(Telefono))
        {
            Telefono = Telefono.Trim();
            if (Telefono.Length != 10 || !Telefono.All(char.IsDigit))
            {
                TempData["ErrorMessage"] = "El teléfono debe tener exactamente 10 dígitos.";
                return RedirectToPage();
            }

            // G3: si el teléfono ya existe, redirigir a la ficha del cliente existente.
            var clienteExistente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Telefono == Telefono);
            if (clienteExistente != null)
            {
                TempData["MensajeDuplicado"] = $"El teléfono {Telefono} ya pertenece al cliente '{clienteExistente.Nombre}'. Te redirigimos a su ficha para evitar registros duplicados.";
                return RedirectToPage("/Clientes/Detalle", new { id = clienteExistente.IdCliente });
            }
        }

        _context.Clientes.Add(new Cliente
        {
            Nombre = Nombre.Trim(),
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
            AvisoPrivacidad = AvisoPrivacidad
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Paciente registrado correctamente.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarAsync()
    {
        var cli = await _context.Clientes.FirstOrDefaultAsync(c => c.IdCliente == EditId);
        if (cli == null || string.IsNullOrWhiteSpace(EditNombre))
        {
            TempData["ErrorMessage"] = "Datos de paciente inválidos.";
            return RedirectToPage();
        }

        // G2: validar el teléfono también al editar (10 dígitos si se captura).
        if (!string.IsNullOrWhiteSpace(EditTelefono))
        {
            EditTelefono = EditTelefono.Trim();
            if (EditTelefono.Length != 10 || !EditTelefono.All(char.IsDigit))
            {
                TempData["ErrorMessage"] = "El teléfono debe tener exactamente 10 dígitos.";
                return RedirectToPage();
            }
        }

        cli.Nombre = EditNombre.Trim();
        cli.Telefono = string.IsNullOrWhiteSpace(EditTelefono) ? null : EditTelefono.Trim();
        cli.AvisoPrivacidad = EditAvisoPrivacidad;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Paciente actualizado.";
        return RedirectToPage();
    }
}