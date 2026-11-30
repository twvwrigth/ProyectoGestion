using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace Proyecto.Models;

[Table("bitacora")]
public partial class Bitacora
{
    public int IdReporte { get; set; }

    public int IdEmpleado { get; set; }

    public int IdEncargado { get; set; }

    public DateOnly FechaReporte { get; set; }

    [Column("fecha_hora")]
    public DateTime? FechaHora { get; set; }

    [Column("tipo_accion")]
    public string? TipoAccion { get; set; }

    [Column("folio_referencia")]
    public string? FolioReferencia { get; set; }

    [Column("cambioRealizado")]
    public string? CambioRealizado { get; set; }

    public string? Motivo { get; set; }

    public string? Estado { get; set; }

    public virtual Empleado IdEmpleadoNavigation { get; set; } = null!;

    public virtual Empleado IdEncargadoNavigation { get; set; } = null!;
}