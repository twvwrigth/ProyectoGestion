using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor,Optometrista")]
public class listaEsperaModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public listaEsperaModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<ListaEspera> TurnosPendientes { get; set; } = new();
    public List<ListaEspera> TurnosAtendidosHoy { get; set; } = new();
    public List<Cliente> ClientesList { get; set; } = new();

    [BindProperty] public int IdClienteExistente { get; set; }
    [BindProperty] public string? NuevoNombreCliente { get; set; }
    [BindProperty] public string? NuevoTelefonoCliente { get; set; }
    [BindProperty] public bool AvisoPrivacidad { get; set; }

    public async Task OnGetAsync()
    {
        var inicioDia = DateTime.Today;
        var finDia = inicioDia.AddDays(1);

        TurnosPendientes = await _context.ListaEsperas
            .AsNoTracking()
            .Include(l => l.IdClienteNavigation)
            .Where(l => l.ClienteAtendido != true)
            .OrderBy(l => l.HoraLlegada)
            .ToListAsync();

        TurnosAtendidosHoy = await _context.ListaEsperas
            .AsNoTracking()
            .Include(l => l.IdClienteNavigation)
            .Where(l => l.ClienteAtendido == true && l.HoraLlegada >= inicioDia && l.HoraLlegada < finDia)
            .OrderByDescending(l => l.HoraLlegada)
            .ToListAsync();

        ClientesList = await _context.Clientes
            .AsNoTracking()
            .OrderBy(c => c.Nombre)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostAgregarTurnoAsync()
    {
        int clienteId = IdClienteExistente;

        // L3: verificar que el cliente seleccionado exista antes de agregar el turno.
        if (clienteId > 0)
        {
            bool existeCliente = await _context.Clientes.AnyAsync(c => c.IdCliente == clienteId);
            if (!existeCliente)
            {
                TempData["ErrorMessage"] = "El paciente seleccionado no existe.";
                return RedirectToPage();
            }
        }

        if (clienteId <= 0)
        {
            if (string.IsNullOrWhiteSpace(NuevoNombreCliente))
            {
                TempData["ErrorMessage"] = "Selecciona un paciente existente o captura el nombre del nuevo paciente.";
                return RedirectToPage();
            }

            // L2: reutilizar al cliente existente si el nombre ya está registrado (sin duplicar).
            var nombreNuevo = NuevoNombreCliente.Trim();
            var clienteExistente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Nombre.ToLower() == nombreNuevo.ToLower());
            if (clienteExistente != null)
            {
                clienteId = clienteExistente.IdCliente;
            }
            else
            {
                var nuevoCliente = new Cliente
                {
                    Nombre = nombreNuevo,
                    Telefono = string.IsNullOrWhiteSpace(NuevoTelefonoCliente) ? null : NuevoTelefonoCliente.Trim(),
                    AvisoPrivacidad = AvisoPrivacidad
                };
                _context.Clientes.Add(nuevoCliente);
                await _context.SaveChangesAsync();
                clienteId = nuevoCliente.IdCliente;
            }
        }

        bool yaEnEspera = await _context.ListaEsperas.AnyAsync(l => l.IdCliente == clienteId && l.ClienteAtendido != true);
        if (yaEnEspera)
        {
            TempData["ErrorMessage"] = "Este paciente ya se encuentra formado en la lista de espera.";
            return RedirectToPage();
        }

        _context.ListaEsperas.Add(new ListaEspera
        {
            IdCliente = clienteId,
            HoraLlegada = DateTime.Now,
            ClienteAtendido = false
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Paciente registrado en la lista de espera.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostMarcarAtendidoAsync(int idLista)
    {
        // L4: solo Optometrista o Encargado pueden marcar un turno como atendido.
        if (!User.IsInRole("Optometrista") && !User.IsInRole("Encargado"))
        {
            TempData["ErrorMessage"] = "Solo el optometrista o el encargado pueden marcar un turno como atendido.";
            return RedirectToPage();
        }

        var turno = await _context.ListaEsperas.FirstOrDefaultAsync(l => l.IdLista == idLista);
        if (turno != null)
        {
            turno.ClienteAtendido = true;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Turno #{turno.IdLista} marcado como atendido.";
        }
        return RedirectToPage();
    }

    // L1: retirar de la fila a quien se va sin ser atendido (sin marcarlo falsamente como atendido).
    public async Task<IActionResult> OnPostNoAtendidoAsync(int idLista)
    {
        var turno = await _context.ListaEsperas
            .Include(l => l.IdClienteNavigation)
            .FirstOrDefaultAsync(l => l.IdLista == idLista);

        if (turno != null)
        {
            string nombre = turno.IdClienteNavigation?.Nombre ?? "El cliente";
            _context.ListaEsperas.Remove(turno);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"El turno de {nombre} fue retirado (No atendido).";
        }
        return RedirectToPage();
    }
}