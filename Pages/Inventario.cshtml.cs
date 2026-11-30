using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class InventarioModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public InventarioModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Producto> ProductosActivos { get; set; } = new();
    public List<Inventario> EntradasRecientes { get; set; } = new();
    public List<AjusteInventario> AjustesRecientes { get; set; } = new();

    // Entrada de mercancía
    [BindProperty] public int IdProductoEntrada { get; set; }
    [BindProperty] public int CantidadEntrada { get; set; }
    [BindProperty] public string? ProveedorEntrada { get; set; }

    // Ajuste físico de inventario (Merma / Conteo / Daño)
    [BindProperty] public int IdProductoAjuste { get; set; }
    [BindProperty] public string TipoAjuste { get; set; } = "ConteoFisico";
    [BindProperty] public int NuevaExistenciaReal { get; set; }
    [BindProperty] public string MotivoAjuste { get; set; } = string.Empty;

    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    public async Task OnGetAsync()
    {
        ProductosActivos = await _context.Productos
            .AsNoTracking()
            .Where(p => p.Activo && p.FechaBaja == null && p.IdCategoria != 4)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        EntradasRecientes = await _context.Inventarios
            .AsNoTracking()
            .Include(i => i.IdProductoNavigation)
            .OrderByDescending(i => i.IdEntrada)
            .Take(40)
            .ToListAsync();

        AjustesRecientes = await _context.AjusteInventarios
            .AsNoTracking()
            .Include(a => a.IdProductoNavigation)
            .Include(a => a.IdEmpleadoNavigation)
            .Include(a => a.IdEncargadoAutorizaNavigation)
            .OrderByDescending(a => a.IdAjuste)
            .Take(40)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostRegistrarEntradaAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        if (IdProductoEntrada <= 0 || CantidadEntrada <= 0)
        {
            TempData["ErrorMessage"] = "Selecciona un producto y una cantidad mayor a 0.";
            return RedirectToPage();
        }

        var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == IdProductoEntrada && p.Activo);
        if (prod == null)
        {
            TempData["ErrorMessage"] = "Producto no encontrado.";
            return RedirectToPage();
        }

        prod.Existencia = (prod.Existencia ?? 0) + CantidadEntrada;

        _context.Inventarios.Add(new Inventario
        {
            IdProducto = prod.IdProducto,
            Cantidad = CantidadEntrada,
            Proveedor = string.IsNullOrWhiteSpace(ProveedorEntrada) ? "Compra directa" : ProveedorEntrada.Trim(),
            FechaEntrada = DateOnly.FromDateTime(DateTime.Today)
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Entrada registrada: +{CantidadEntrada} unidades a '{prod.Nombre}'. Stock actual: {prod.Existencia}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRegistrarAjusteAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        if (IdProductoAjuste <= 0 || NuevaExistenciaReal < 0 || string.IsNullOrWhiteSpace(MotivoAjuste))
        {
            TempData["ErrorMessage"] = "Completa producto, existencia real (>= 0) y motivo del ajuste.";
            return RedirectToPage();
        }

        var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == IdProductoAjuste && p.Activo);
        if (prod == null)
        {
            TempData["ErrorMessage"] = "Producto no encontrado.";
            return RedirectToPage();
        }

        int antes = prod.Existencia ?? 0;
        if (antes == NuevaExistenciaReal)
        {
            TempData["ErrorMessage"] = "La nueva existencia es igual al stock actual.";
            return RedirectToPage();
        }

        var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: empleadoId,
            esEncargadoActual: User.IsInRole("Encargado"),
            tipoAccion: $"Ajuste de Inventario ({TipoAjuste})",
            folioReferencia: prod.IdProducto.ToString(),
            motivo: MotivoAjuste.Trim(),
            detalle: $"Producto '{prod.Nombre}': de {antes} a {NuevaExistenciaReal} unidades.",
            usuarioEncargado: EncargadoUsuario,
            contrasenaEncargado: EncargadoContrasena,
            idAutorizacionPrevia: IdAutorizacionAprobada);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        prod.Existencia = NuevaExistenciaReal;

        _context.AjusteInventarios.Add(new AjusteInventario
        {
            IdProducto = prod.IdProducto,
            IdEmpleado = empleadoId,
            IdEncargadoAutoriza = resAuth.IdEncargadoAutoriza,
            IdAutorizacion = IdAutorizacionAprobada,
            TipoAjuste = TipoAjuste,
            CantidadAntes = antes,
            CantidadDespues = NuevaExistenciaReal,
            Motivo = MotivoAjuste.Trim(),
            Fecha = DateTime.Now
        });

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: empleadoId,
            idEncargado: resAuth.IdEncargadoAutoriza ?? empleadoId,
            tipoAccion: "Ajuste de Inventario",
            folioReferencia: prod.IdProducto.ToString(),
            cambioRealizado: $"'{prod.Nombre}' ajustado de {antes} a {NuevaExistenciaReal} unid. ({TipoAjuste}).",
            motivo: MotivoAjuste.Trim());

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Ajuste aplicado a '{prod.Nombre}'. Nueva existencia: {NuevaExistenciaReal}.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}