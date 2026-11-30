using System;

namespace Proyecto.Models;

public partial class Autorizacion
{
    public int IdAutorizacion { get; set; }
    public int IdEmpleadoSolicita { get; set; }
    public int? IdEncargadoAutoriza { get; set; }
    public string TipoAccion { get; set; } = null!;
    public string? FolioReferencia { get; set; }
    public string Motivo { get; set; } = null!;
    public string? Detalle { get; set; }
    // Monto que el Encargado decidió devolver (solo para cancelación de
    // pedido con anticipo). NULL = no aplica / aún sin decidir.
    public decimal? MontoADevolver { get; set; }
    public string Estado { get; set; } = null!;
    public bool Usada { get; set; }
    public DateTime FechaSolicitud { get; set; }
    public DateTime? FechaResolucion { get; set; }

    public virtual Empleado IdEmpleadoSolicitaNavigation { get; set; } = null!;
    public virtual Empleado? IdEncargadoAutorizaNavigation { get; set; }
}