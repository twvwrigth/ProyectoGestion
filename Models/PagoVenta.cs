namespace Proyecto.Models;

public partial class PagoVenta
{
    public int IdPago { get; set; }
    public int FolioVenta { get; set; }
    public string FormaPago { get; set; } = null!;
    public decimal Monto { get; set; }
    public string? Referencia { get; set; }

    public virtual Venta FolioVentaNavigation { get; set; } = null!;
}