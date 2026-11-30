using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages.Clientes;

[Authorize(Roles = "Encargado,Vendedor,Optometrista")]
public class DetalleModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public DetalleModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public Cliente? ClienteActual { get; set; }
    public List<Receta> RecetasCliente { get; set; } = new();
    public List<Cotizacion> CotizacionesCliente { get; set; } = new();
    public List<Pedido> PedidosCliente { get; set; } = new();
    public List<Reparacion> ReparacionesCliente { get; set; } = new();
    public List<Venta> VentasCliente { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        ClienteActual = await _context.Clientes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IdCliente == id);

        if (ClienteActual == null)
        {
            TempData["ErrorMessage"] = "No se encontró el expediente del paciente.";
            return RedirectToPage("/GestionDeClientes");
        }

        RecetasCliente = await _context.Receta
            .AsNoTracking()
            .Include(r => r.IdEmpleadoNavigation)
            .Include(r => r.MicaMinimaNavigation)
            .Include(r => r.MicaRecomendadaNavigation)
            .Where(r => r.IdCliente == id)
            .OrderByDescending(r => r.Fecha)
            .ThenByDescending(r => r.IdReceta)
            .ToListAsync();

        CotizacionesCliente = await _context.Cotizaciones
            .AsNoTracking()
            .Where(c => c.IdCliente == id)
            .OrderByDescending(c => c.IdCotizacion)
            .ToListAsync();

        PedidosCliente = await _context.Pedidos
            .AsNoTracking()
            .Include(p => p.IdLaboratorioNavigation)
            .Where(p => p.IdCliente == id)
            .OrderByDescending(p => p.FolioPedido)
            .ToListAsync();

        ReparacionesCliente = await _context.Reparaciones
            .AsNoTracking()
            .Where(r => r.IdCliente == id)
            .OrderByDescending(r => r.FolioReparacion)
            .ToListAsync();

        VentasCliente = await _context.Venta
            .AsNoTracking()
            .Where(v => v.IdCliente == id)
            .OrderByDescending(v => v.FolioVenta)
            .Take(30)
            .ToListAsync();

        return Page();
    }

    // D1: modificar la graduación creando una NUEVA versión de la receta (la anterior
    // queda en el historial). D2: si viene idRecetaBase, se copian de esa receta la
    // Adición, la Altura, las micas y el carácter interno/externo (el original los perdía).
    public async Task<IActionResult> OnPostActualizarRecetaAsync(int idCliente, Receta recetaModificada, int? idRecetaBase)
    {
        if (idCliente <= 0 || recetaModificada == null)
        {
            TempData["ErrorMessage"] = "Datos de receta inválidos.";
            return RedirectToPage(new { id = idCliente });
        }

        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        // Candado cilindro→eje, misma regla que en Examen.
        if ((TieneCilindro(recetaModificada.CilindroOD) && string.IsNullOrWhiteSpace(recetaModificada.EjeOD))
            || (TieneCilindro(recetaModificada.CilindroOI) && string.IsNullOrWhiteSpace(recetaModificada.EjeOI)))
        {
            TempData["ErrorMessage"] = "Regla de negocio: si capturas un cilindro, el eje correspondiente es obligatorio.";
            return RedirectToPage(new { id = idCliente });
        }

        Receta? recetaBase = null;
        if (idRecetaBase.HasValue && idRecetaBase.Value > 0)
        {
            recetaBase = await _context.Receta
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdReceta == idRecetaBase.Value && r.IdCliente == idCliente);
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var nuevaReceta = new Receta
        {
            IdCliente = idCliente,
            IdEmpleado = empleadoId,
            EsferaOD = recetaModificada.EsferaOD?.Trim(),
            CilindroOD = recetaModificada.CilindroOD?.Trim(),
            EjeOD = recetaModificada.EjeOD?.Trim(),
            AdicionOD = recetaBase?.AdicionOD,
            EsferaOI = recetaModificada.EsferaOI?.Trim(),
            CilindroOI = recetaModificada.CilindroOI?.Trim(),
            EjeOI = recetaModificada.EjeOI?.Trim(),
            AdicionOI = recetaBase?.AdicionOI,
            DistanciaPupilar = recetaModificada.DistanciaPupilar?.Trim(),
            Altura = recetaBase?.Altura,
            TipoMica = string.IsNullOrWhiteSpace(recetaModificada.TipoMica)
                ? recetaBase?.TipoMica
                : recetaModificada.TipoMica.Trim(),
            MicaMinima = recetaBase?.MicaMinima,
            MicaRecomendada = recetaBase?.MicaRecomendada,
            Fecha = hoy,
            Vigencia = hoy.AddYears(1),
            RecetaExterna = recetaBase?.RecetaExterna ?? false,
            Emisor = recetaModificada.Emisor?.Trim()
        };

        _context.Receta.Add(nuevaReceta);
        await _context.SaveChangesAsync();

        TempData["MensajeRecetaCreada"] = "Se guardó la nueva versión de la receta manteniendo el registro anterior en el historial.";
        return RedirectToPage(new { id = idCliente });
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }

    private static bool TieneCilindro(string? cilindro)
    {
        if (string.IsNullOrWhiteSpace(cilindro)) return false;
        var valor = cilindro.Trim();
        if (decimal.TryParse(valor, NumberStyles.Any, CultureInfo.InvariantCulture, out var numero))
            return numero != 0m;
        return valor != "0";
    }
}