using System;

namespace Proyecto.Models;

public partial class HistorialReparacion
{
    public int IdHistorial { get; set; }
    public int FolioReparacion { get; set; }
    public int IdEmpleado { get; set; }
    public string Estado { get; set; } = null!;
    public DateTime FechaCambio { get; set; }
    public string? Comentario { get; set; }

    public virtual Reparacion FolioReparacionNavigation { get; set; } = null!;
    public virtual Empleado IdEmpleadoNavigation { get; set; } = null!;
}