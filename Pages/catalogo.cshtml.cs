using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using Proyecto.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class catalogoModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public catalogoModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Producto> ProductosList { get; set; } = new();
    public List<Categoria> CategoriasList { get; set; } = new();
    public List<ClasePrecio> ClasesPrecioList { get; set; } = new();
    public List<Mica> ListaMicas { get; set; } = new();
    public List<AjusteInventario> AjustesRecientes { get; set; } = new();

    [BindProperty(SupportsGet = true)] public string? Buscar { get; set; }
    [BindProperty(SupportsGet = true)] public int? FiltroCategoria { get; set; }

    // Alta de producto (Encargado)
    [BindProperty] [Required] public string Nombre { get; set; } = string.Empty;
    [BindProperty] public int IdCategoria { get; set; }
    [BindProperty] public int? IdClasePrecio { get; set; }
    [BindProperty] public decimal Precio { get; set; }
    [BindProperty] public int ExistenciaInicial { get; set; }
    [BindProperty] public string? DetallesTecnicos { get; set; }
    [BindProperty] public string? ProveedorInicial { get; set; }

    // Edición de producto (Encargado)
    [BindProperty] public int EditId { get; set; }
    [BindProperty] [Required] public string EditNombre { get; set; } = string.Empty;
    [BindProperty] public int EditIdCategoria { get; set; }
    [BindProperty] public int? EditIdClasePrecio { get; set; }
    [BindProperty] public decimal EditPrecio { get; set; }
    [BindProperty] public string? EditDetallesTecnicos { get; set; }

    public async Task OnGetAsync()
    {
        CategoriasList = await _context.Categorias
            .AsNoTracking()
            .OrderBy(c => c.NombreCategoria)
            .ToListAsync();

        ClasesPrecioList = await _context.ClasePrecios
            .AsNoTracking()
            .OrderBy(c => c.RangoMinimo)
            .ToListAsync();

        var query = _context.Productos
            .AsNoTracking()
            .Include(p => p.IdCategoriaNavigation)
            .Include(p => p.IdClasePrecioNavigation)
            .Where(p => p.Activo && p.FechaBaja == null)
            .AsQueryable();

        if (FiltroCategoria.HasValue && FiltroCategoria.Value > 0)
            query = query.Where(p => p.IdCategoria == FiltroCategoria.Value);

        if (!string.IsNullOrWhiteSpace(Buscar))
        {
            string b = Buscar.Trim().ToLower();
            query = query.Where(p => p.Nombre.ToLower().Contains(b)
                                  || (p.DetallesTecnicos != null && p.DetallesTecnicos.ToLower().Contains(b)));
        }

        ProductosList = await query
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        ListaMicas = await _context.Micas
            .AsNoTracking()
            .OrderBy(m => m.Material)
            .ThenBy(m => m.Tratamiento)
            .ToListAsync();

        AjustesRecientes = await _context.AjusteInventarios
            .AsNoTracking()
            .Include(a => a.IdProductoNavigation)
            .Include(a => a.IdEmpleadoNavigation)
            .OrderByDescending(a => a.Fecha)
            .Take(10)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCrearCategoriaAsync(string NuevaCategoriaNombre, string AtributosJson)
    {
        if (!User.IsInRole("Encargado") || !TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        if (string.IsNullOrWhiteSpace(NuevaCategoriaNombre))
        {
            TempData["ErrorMessage"] = "El nombre de la categoría es obligatorio.";
            return RedirectToPage();
        }

        string nombre = NuevaCategoriaNombre.Trim();
        if (await _context.Categorias.AnyAsync(c => c.NombreCategoria.ToLower() == nombre.ToLower()))
        {
            TempData["ErrorMessage"] = $"Ya existe una categoría llamada '{nombre}'.";
            return RedirectToPage();
        }

        string jsonFinal = string.IsNullOrWhiteSpace(AtributosJson) ? "[]" : AtributosJson.Trim();
        try { JsonDocument.Parse(jsonFinal); }
        catch
        {
            TempData["ErrorMessage"] = "Los atributos de la categoría no son un JSON válido.";
            return RedirectToPage();
        }

        _context.Categorias.Add(new Categoria
        {
            NombreCategoria = nombre,
            CamposRequeridos = jsonFinal
        });
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"La categoría '{nombre}' se creó exitosamente.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCrearProductoAsync()
    {
        if (!User.IsInRole("Encargado") || !TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        if (string.IsNullOrWhiteSpace(Nombre) || IdCategoria <= 0 || Precio <= 0m || ExistenciaInicial < 0)
        {
            TempData["ErrorMessage"] = "Completa nombre, categoría, precio y existencia válidos.";
            return RedirectToPage();
        }

        var nuevo = new Producto
        {
            Nombre = Nombre.Trim(),
            IdCategoria = IdCategoria,
            IdClasePrecio = (IdClasePrecio.HasValue && IdClasePrecio.Value > 0) ? IdClasePrecio.Value : null,
            Precio = decimal.Round(Precio, 2),
            Existencia = ExistenciaInicial,
            DetallesTecnicos = string.IsNullOrWhiteSpace(DetallesTecnicos) ? null : DetallesTecnicos.Trim(),
            Promocion = false,
            Activo = true,
            FechaBaja = null
        };

        _context.Productos.Add(nuevo);
        await _context.SaveChangesAsync();

        if (ExistenciaInicial > 0)
        {
            _context.Inventarios.Add(new Inventario
            {
                IdProducto = nuevo.IdProducto,
                Cantidad = ExistenciaInicial,
                Proveedor = string.IsNullOrWhiteSpace(ProveedorInicial) ? "Inventario Inicial" : ProveedorInicial.Trim(),
                FechaEntrada = DateOnly.FromDateTime(DateTime.Today)
            });
        }

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: encargadoId,
            idEncargado: encargadoId,
            tipoAccion: "Alta de Producto",
            folioReferencia: nuevo.IdProducto.ToString(),
            cambioRealizado: $"Producto '{nuevo.Nombre}' dado de alta con precio ${nuevo.Precio:0.00} y stock {ExistenciaInicial}.",
            motivo: "Catálogo de productos");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Producto '{nuevo.Nombre}' agregado al catálogo.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEditarProductoAsync()
    {
        if (!User.IsInRole("Encargado") || !TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == EditId && p.Activo && p.FechaBaja == null);
        if (prod == null || string.IsNullOrWhiteSpace(EditNombre) || EditPrecio <= 0m)
        {
            TempData["ErrorMessage"] = "Datos de producto inválidos.";
            return RedirectToPage();
        }

        decimal precioAnterior = prod.Precio;
        prod.Nombre = EditNombre.Trim();
        prod.IdCategoria = EditIdCategoria;
        prod.IdClasePrecio = (EditIdClasePrecio.HasValue && EditIdClasePrecio.Value > 0) ? EditIdClasePrecio.Value : null;
        prod.Precio = decimal.Round(EditPrecio, 2);
        prod.DetallesTecnicos = string.IsNullOrWhiteSpace(EditDetallesTecnicos) ? null : EditDetallesTecnicos.Trim();

        if (precioAnterior != prod.Precio)
        {
            _authService.RegistrarBitacoraSinGuardar(
                idEmpleado: encargadoId,
                idEncargado: encargadoId,
                tipoAccion: "Cambio de Precio",
                folioReferencia: prod.IdProducto.ToString(),
                cambioRealizado: $"Precio de '{prod.Nombre}' actualizado de ${precioAnterior:0.00} a ${prod.Precio:0.00}.",
                motivo: "Actualización en catálogo");
        }

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Producto '{prod.Nombre}' actualizado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDarDeBajaAsync(int IdProductoBaja, string MotivoBaja,
        int? IdAutorizacion, string? UsuarioEncargado, string? ClaveEncargado)
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == IdProductoBaja);
        if (prod == null)
        {
            TempData["ErrorMessage"] = "No se encontró el producto.";
            return RedirectToPage();
        }
        if (!prod.Activo)
        {
            TempData["ErrorMessage"] = $"El producto '{prod.Nombre}' ya está dado de baja.";
            return RedirectToPage();
        }
        if (string.IsNullOrWhiteSpace(MotivoBaja))
        {
            TempData["ErrorMessage"] = "Escribe el motivo de la baja (roto, defectuoso, robado, etc.).";
            return RedirectToPage();
        }

        var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: empleadoId,
            esEncargadoActual: User.IsInRole("Encargado"),
            tipoAccion: "BajaProducto",
            folioReferencia: $"PRD-{prod.IdProducto:D3}",
            motivo: MotivoBaja.Trim(),
            detalle: $"Dar de baja el producto '{prod.Nombre}' (PRD-{prod.IdProducto:D3}).",
            usuarioEncargado: UsuarioEncargado,
            contrasenaEncargado: ClaveEncargado,
            idAutorizacionPrevia: IdAutorizacion);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        prod.Activo = false;
        prod.FechaBaja = DateTime.Now;

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: empleadoId,
            idEncargado: resAuth.IdEncargadoAutoriza ?? empleadoId,
            tipoAccion: "Baja de Producto",
            folioReferencia: prod.IdProducto.ToString(),
            cambioRealizado: $"Producto '{prod.Nombre}' dado de baja lógica del catálogo. Motivo: {MotivoBaja.Trim()}",
            motivo: MotivoBaja.Trim());

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Producto '{prod.Nombre}' dado de baja.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAjustarInventarioAsync(int IdProductoAjuste, int CantidadDespues,
        string TipoAjuste, string MotivoAjuste,
        int? IdAutorizacion, string? UsuarioEncargado, string? ClaveEncargado)
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var prod = await _context.Productos.FirstOrDefaultAsync(p => p.IdProducto == IdProductoAjuste);
        if (prod == null)
        {
            TempData["ErrorMessage"] = "No se encontró el producto.";
            return RedirectToPage();
        }
        if (!prod.Activo)
        {
            TempData["ErrorMessage"] = "No se puede ajustar un producto dado de baja.";
            return RedirectToPage();
        }
        if (CantidadDespues < 0)
        {
            TempData["ErrorMessage"] = "La cantidad no puede ser negativa.";
            return RedirectToPage();
        }
        string[] tiposValidos = { "Merma", "Dano", "Faltante", "Conteo", "Otro" };
        if (!tiposValidos.Contains(TipoAjuste))
        {
            TempData["ErrorMessage"] = "Tipo de ajuste no válido.";
            return RedirectToPage();
        }
        if (string.IsNullOrWhiteSpace(MotivoAjuste))
        {
            TempData["ErrorMessage"] = "Escribe el motivo del ajuste.";
            return RedirectToPage();
        }

        int cantidadAntes = prod.Existencia ?? 0;
        if (CantidadDespues == cantidadAntes)
        {
            TempData["ErrorMessage"] = "La cantidad no cambió; no hay nada que ajustar.";
            return RedirectToPage();
        }

        var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
            idEmpleadoSolicita: empleadoId,
            esEncargadoActual: User.IsInRole("Encargado"),
            tipoAccion: "AjusteInventario",
            folioReferencia: $"PRD-{prod.IdProducto:D3}",
            motivo: MotivoAjuste.Trim(),
            detalle: $"Ajuste de {cantidadAntes} a {CantidadDespues} ({TipoAjuste}).",
            usuarioEncargado: UsuarioEncargado,
            contrasenaEncargado: ClaveEncargado,
            idAutorizacionPrevia: IdAutorizacion);

        if (!resAuth.Autorizado)
        {
            TempData["ErrorMessage"] = resAuth.Mensaje;
            return RedirectToPage();
        }

        _context.AjusteInventarios.Add(new AjusteInventario
        {
            IdProducto = prod.IdProducto,
            CantidadAntes = cantidadAntes,
            CantidadDespues = CantidadDespues,
            TipoAjuste = TipoAjuste,
            Motivo = MotivoAjuste.Trim(),
            IdEmpleado = empleadoId,
            IdEncargadoAutoriza = resAuth.IdEncargadoAutoriza,
            Fecha = DateTime.Now,
            IdAutorizacion = resAuth.IdAutorizacionUsada
        });

        prod.Existencia = CantidadDespues;

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: empleadoId,
            idEncargado: resAuth.IdEncargadoAutoriza ?? empleadoId,
            tipoAccion: "Ajuste de Inventario",
            folioReferencia: prod.IdProducto.ToString(),
            cambioRealizado: $"Ajuste de inventario: '{prod.Nombre}' (PRD-{prod.IdProducto:D3}) de {cantidadAntes} a {CantidadDespues} ({TipoAjuste}). Motivo: {MotivoAjuste.Trim()}",
            motivo: MotivoAjuste.Trim());

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Ajuste registrado: '{prod.Nombre}' quedó en {CantidadDespues} unidades.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}