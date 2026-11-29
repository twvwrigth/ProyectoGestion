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

namespace Proyecto.Pages;

[Authorize(Roles = "Optometrista,Encargado")]
public class ExamenModel : PageModel
{
    private readonly MiApplicationDbContext _context;

    public ExamenModel(MiApplicationDbContext context)
    {
        _context = context;
    }

    public List<Cliente> ClientesList { get; set; } = new();
    public List<Mica> MicasCatalogo { get; set; } = new();

    [BindProperty(SupportsGet = true)] public int? IdCliente { get; set; }
    [BindProperty(SupportsGet = true)] public int? IdLista { get; set; }

    [BindProperty] public int ClienteSeleccionado { get; set; }
    [BindProperty] public int? TurnoListaEspera { get; set; }

    [BindProperty] public string? EsferaOD { get; set; }
    [BindProperty] public string? CilindroOD { get; set; }
    [BindProperty] public string? EjeOD { get; set; }
    [BindProperty] public string? AdicionOD { get; set; }

    [BindProperty] public string? EsferaOI { get; set; }
    [BindProperty] public string? CilindroOI { get; set; }
    [BindProperty] public string? EjeOI { get; set; }
    [BindProperty] public string? AdicionOI { get; set; }

    [BindProperty] public string? DistanciaPupilar { get; set; }
    [BindProperty] public string? Altura { get; set; }
    [BindProperty] public string? TipoMica { get; set; }
    [BindProperty] public int? MicaMinima { get; set; }
    [BindProperty] public int? MicaRecomendada { get; set; }

    [BindProperty] public int DiasVigencia { get; set; } = 365;
    [BindProperty] public bool RecetaExterna { get; set; }
    [BindProperty] public string? Emisor { get; set; }
    // E3: fecha de la receta externa (si no es externa, siempre es hoy).
    [BindProperty] public DateOnly? FechaExterna { get; set; }

    public async Task OnGetAsync()
    {
        ClientesList = await _context.Clientes.AsNoTracking().OrderBy(c => c.Nombre).ToListAsync();
        MicasCatalogo = await _context.Micas.AsNoTracking().OrderBy(m => m.Material).ToListAsync();

        if (IdCliente.HasValue && IdCliente.Value > 0)
            ClienteSeleccionado = IdCliente.Value;

        if (IdLista.HasValue && IdLista.Value > 0)
            TurnoListaEspera = IdLista.Value;

        FechaExterna ??= DateOnly.FromDateTime(DateTime.Today);
    }

    public async Task<IActionResult> OnPostGuardarRecetaAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        if (ClienteSeleccionado <= 0)
        {
            TempData["ErrorMessage"] = "Debes seleccionar un paciente.";
            return RedirectToPage();
        }

        if (RecetaExterna && string.IsNullOrWhiteSpace(Emisor))
        {
            TempData["ErrorMessage"] = "Para una receta externa debes indicar el nombre del doctor u óptica emisora.";
            return RedirectToPage();
        }

        // E1: candado en servidor: si hay cilindro, el eje es obligatorio.
        if ((TieneCilindro(CilindroOD) && string.IsNullOrWhiteSpace(EjeOD))
            || (TieneCilindro(CilindroOI) && string.IsNullOrWhiteSpace(EjeOI)))
        {
            TempData["ErrorMessage"] = "Regla de negocio: si capturas un cilindro, el eje correspondiente es obligatorio.";
            return RedirectToPage(new { idCliente = ClienteSeleccionado });
        }

        // E2 (refuerzo en servidor): mica mínima y mica recomendada son obligatorias.
        if (!MicaMinima.HasValue || MicaMinima.Value <= 0 || !MicaRecomendada.HasValue || MicaRecomendada.Value <= 0)
        {
            TempData["ErrorMessage"] = "Debes seleccionar la mica mínima y la mica recomendada.";
            return RedirectToPage(new { idCliente = ClienteSeleccionado });
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        // E3: la receta externa conserva su fecha de emisión; la interna es de hoy.
        var fechaReceta = (RecetaExterna && FechaExterna.HasValue) ? FechaExterna.Value : hoy;
        var nuevaReceta = new Receta
        {
            IdCliente = ClienteSeleccionado,
            IdEmpleado = empleadoId,
            EsferaOD = EsferaOD?.Trim(),
            CilindroOD = CilindroOD?.Trim(),
            EjeOD = EjeOD?.Trim(),
            AdicionOD = AdicionOD?.Trim(),
            EsferaOI = EsferaOI?.Trim(),
            CilindroOI = CilindroOI?.Trim(),
            EjeOI = EjeOI?.Trim(),
            AdicionOI = AdicionOI?.Trim(),
            DistanciaPupilar = DistanciaPupilar?.Trim(),
            Altura = Altura?.Trim(),
            TipoMica = string.IsNullOrWhiteSpace(TipoMica) ? null : TipoMica.Trim(),
            MicaMinima = (MicaMinima.HasValue && MicaMinima.Value > 0) ? MicaMinima.Value : null,
            MicaRecomendada = (MicaRecomendada.HasValue && MicaRecomendada.Value > 0) ? MicaRecomendada.Value : null,
            Fecha = fechaReceta,
            Vigencia = fechaReceta.AddDays(DiasVigencia > 0 ? DiasVigencia : 365),
            RecetaExterna = RecetaExterna,
            Emisor = RecetaExterna ? Emisor?.Trim() : null
        };

        _context.Receta.Add(nuevaReceta);

        // E5: marcar el turno pendiente del paciente examinado. Si el turno que venía
        // en el POST pertenece a otro paciente (o no viene), se busca el del cliente elegido.
        ListaEspera? turno = null;
        if (TurnoListaEspera.HasValue && TurnoListaEspera.Value > 0)
        {
            turno = await _context.ListaEsperas
                .FirstOrDefaultAsync(l => l.IdLista == TurnoListaEspera.Value && l.IdCliente == ClienteSeleccionado);
        }
        turno ??= await _context.ListaEsperas
            .Where(l => l.IdCliente == ClienteSeleccionado && l.ClienteAtendido != true)
            .OrderBy(l => l.HoraLlegada)
            .FirstOrDefaultAsync();
        if (turno != null)
            turno.ClienteAtendido = true;

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Receta #{nuevaReceta.IdReceta} guardada correctamente.";
        return RedirectToPage("/Clientes/Detalle", new { id = ClienteSeleccionado });
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }

    // E1: hay cilindro con valor cuando no está vacío y es distinto de cero.
    private static bool TieneCilindro(string? cilindro)
    {
        if (string.IsNullOrWhiteSpace(cilindro)) return false;
        var valor = cilindro.Trim();
        if (decimal.TryParse(valor, NumberStyles.Any, CultureInfo.InvariantCulture, out var numero))
            return numero != 0m;
        return valor != "0";
    }
}