using System;

namespace Proyecto.Models;

public partial class AjusteInventario
{
    public int IdAjuste { get; set; }
    public int IdProducto { get; set; }
    public int IdEmpleado { get; set; }
    public int? IdEncargadoAutoriza { get; set; }
    public int? IdAutorizacion { get; set; }
    public string TipoAjuste { get; set; } = null!;
    public int CantidadAntes { get; set; }
    public int CantidadDespues { get; set; }
    public string Motivo { get; set; } = null!;
    public DateTime Fecha { get; set; }

    public virtual Autorizacion? IdAutorizacionNavigation { get; set; }
    public virtual Empleado IdEmpleadoNavigation { get; set; } = null!;
    public virtual Empleado? IdEncargadoAutorizaNavigation { get; set; }
    public virtual Producto IdProductoNavigation { get; set; } = null!;
}