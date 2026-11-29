using System;
using System.Collections.Generic;

namespace Proyecto.Models;

public partial class Receta
{
    public int IdReceta { get; set; }
    public int IdCliente { get; set; }
    public int IdEmpleado { get; set; }
    public string? EsferaOD { get; set; }
    public string? CilindroOD { get; set; }
    public string? EjeOD { get; set; }
    public string? AdicionOD { get; set; }
    public string? EsferaOI { get; set; }
    public string? CilindroOI { get; set; }
    public string? EjeOI { get; set; }
    public string? AdicionOI { get; set; }
    public string? DistanciaPupilar { get; set; }
    public string? Altura { get; set; }
    public string? TipoMica { get; set; }
    public int? MicaMinima { get; set; }
    public int? MicaRecomendada { get; set; }
    public DateOnly Fecha { get; set; }
    public DateOnly Vigencia { get; set; }
    public bool RecetaExterna { get; set; }
    public string? Emisor { get; set; }

    public virtual ICollection<Cotizacion> Cotizaciones { get; set; } = new List<Cotizacion>();
    public virtual Cliente IdClienteNavigation { get; set; } = null!;
    public virtual Empleado IdEmpleadoNavigation { get; set; } = null!;
    public virtual Mica? MicaMinimaNavigation { get; set; }
    public virtual Mica? MicaRecomendadaNavigation { get; set; }
}