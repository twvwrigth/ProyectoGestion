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

[Authorize(Roles = "Encargado")]
public class PreciosReglasPromocionesModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public PreciosReglasPromocionesModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public ParametroNegocio Parametros { get; set; } = new();
    public List<Promocion> PromocionesList { get; set; } = new();
    public List<Mica> MicasList { get; set; } = new();
    public List<ClasePrecio> ClasesPrecioList { get; set; } = new();
    public List<Producto> ProductosList { get; set; } = new();
    // PRP-06: catálogo de categorías para el filtro del modal de productos.
    public List<Categoria> ListaCategorias { get; set; } = new();

    // Parámetros del negocio
    [BindProperty] public int AnticipoMinimo { get; set; }
    [BindProperty] public decimal LimiteDescuentoVendedor { get; set; }
    [BindProperty] public decimal PrecioExamen { get; set; }
    [BindProperty] public int VigenciaBonificacion { get; set; }

    // Nueva Promoción
    [BindProperty] public string NombrePromocion { get; set; } = string.Empty;
    [BindProperty] public string TipoPromocion { get; set; } = "Porcentaje";
    [BindProperty] public decimal PorcentajePromo { get; set; }
    [BindProperty] public DateOnly FechaInicio { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [BindProperty] public DateOnly FechaFin { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(30));
    [BindProperty] public bool Acumulable { get; set; }
    [BindProperty] public List<int> ProductosSeleccionados { get; set; } = new();

    // Nueva / Editar Mica
    [BindProperty] public int MicaIdEditar { get; set; }
    [BindProperty] public string MaterialMica { get; set; } = string.Empty;
    [BindProperty] public string RangoGraduacionMica { get; set; } = string.Empty;
    [BindProperty] public string? TratamientoMica { get; set; }
    [BindProperty] public decimal PrecioMica { get; set; }

    // Nueva Clase Precio
    [BindProperty] public string NombreClasePrecio { get; set; } = string.Empty;
    [BindProperty] public int? RangoMinimoClase { get; set; }
    [BindProperty] public int? RangoMaximoClase { get; set; }

    public async Task OnGetAsync()
    {
        Parametros = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync()
            ?? new ParametroNegocio { IdParametro = 1, AnticipoMinimo = 50, LimiteDescuentoVendedor = 0m, PrecioExamen = 250m, VigenciaBonificacion = 30 };

        AnticipoMinimo = Parametros.AnticipoMinimo;
        LimiteDescuentoVendedor = Parametros.LimiteDescuentoVendedor;
        PrecioExamen = Parametros.PrecioExamen;
        VigenciaBonificacion = Parametros.VigenciaBonificacion;

        PromocionesList = await _context.Promociones
            .AsNoTracking()
            .Include(p => p.IdProductos)
            .OrderByDescending(p => p.IdPromocion)
            .ToListAsync();

        MicasList = await _context.Micas.AsNoTracking().OrderBy(m => m.Material).ToListAsync();
        ClasesPrecioList = await _context.ClasePrecios.AsNoTracking().OrderBy(c => c.RangoMinimo).ToListAsync();
        // PRP-10: ya no se excluye la categoría 4 ("Soluciones y Gotas"):
        // sus productos sí se pueden incluir en promociones. Solo se
        // excluyen los dados de baja, como en el resto del sistema.
        ProductosList = await _context.Productos.AsNoTracking()
            .Include(p => p.IdCategoriaNavigation)
            .Where(p => p.Activo && p.FechaBaja == null)
            .OrderBy(p => p.Nombre)
            .ToListAsync();
        // PRP-06: categorías para el filtro del modal de productos.
        ListaCategorias = await _context.Categorias.AsNoTracking().OrderBy(c => c.NombreCategoria).ToListAsync();
    }

    public async Task<IActionResult> OnPostGuardarParametrosAsync()
    {
        if (!TryObtenerIdEmpleado(out int encargadoId))
            return RedirectToPage("/login");

        var param = await _context.ParametroNegocios.FirstOrDefaultAsync();
        if (param == null)
        {
            param = new ParametroNegocio();
            _context.ParametroNegocios.Add(param);
        }

        // PRP-09: el anticipo mínimo es de 1% a 100%; el 0% no se admite
        // (el original lo rechazaba; el staging lo aceptaba con Clamp).
        if (AnticipoMinimo < 1 || AnticipoMinimo > 100)
        {
            TempData["ErrorMessage"] = "El anticipo mínimo debe estar entre 1% y 100%.";
            return RedirectToPage();
        }

        param.AnticipoMinimo = AnticipoMinimo;
        param.LimiteDescuentoVendedor = Math.Max(0m, decimal.Round(LimiteDescuentoVendedor, 2));
        param.PrecioExamen = Math.Max(0m, decimal.Round(PrecioExamen, 2));
        param.VigenciaBonificacion = Math.Max(1, VigenciaBonificacion);

        _authService.RegistrarBitacoraSinGuardar(
            idEmpleado: encargadoId,
            idEncargado: encargadoId,
            tipoAccion: "Actualización Reglas de Negocio",
            folioReferencia: "ParametroNegocio",
            cambioRealizado: $"Anticipo mín: {param.AnticipoMinimo}%, Precio examen: ${param.PrecioExamen:0.00}, Vigencia bonif: {param.VigenciaBonificacion} días.",
            motivo: "Configuración comercial");

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Parámetros comerciales actualizados.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCrearPromocionAsync()
    {
        // PRP-07: validaciones de negocio al crear una promoción.
        if (string.IsNullOrWhiteSpace(NombrePromocion) || PorcentajePromo <= 0m || FechaFin < FechaInicio)
        {
            TempData["ErrorMessage"] = "Verifica el nombre, valor y vigencia de la promoción.";
            return RedirectToPage();
        }

        if (TipoPromocion != "Porcentaje" && TipoPromocion != "MontoFijo" && TipoPromocion != "Paquete")
        {
            TempData["ErrorMessage"] = "El tipo de promoción debe ser Porcentaje, Monto Fijo o Paquete.";
            return RedirectToPage();
        }

        if (TipoPromocion == "Porcentaje" && PorcentajePromo > 100m)
        {
            TempData["ErrorMessage"] = "El descuento por porcentaje no puede ser mayor al 100%.";
            return RedirectToPage();
        }

        var idsProductos = (ProductosSeleccionados ?? new List<int>()).Distinct().ToList();

        if (!idsProductos.Any())
        {
            TempData["ErrorMessage"] = "Debes seleccionar al menos un producto desde la ventana de búsqueda.";
            return RedirectToPage();
        }

        if (TipoPromocion == "Paquete" && idsProductos.Count < 2)
        {
            TempData["ErrorMessage"] = "Un Paquete necesita al menos 2 productos: es un precio fijo por el conjunto.";
            return RedirectToPage();
        }

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var promo = new Promocion
            {
                NombrePromocion = NombrePromocion.Trim(),
                TipoPromocion = TipoPromocion,
                PorcentajePromo = decimal.Round(PorcentajePromo, 2),
                FechaInicio = FechaInicio,
                FechaFin = FechaFin,
                Acumulable = Acumulable
            };

            _context.Promociones.Add(promo);
            await _context.SaveChangesAsync();

            var prods = await _context.Productos.Where(p => idsProductos.Contains(p.IdProducto)).ToListAsync();
            foreach (var p in prods)
            {
                p.Promocion = true;
                promo.IdProductos.Add(p);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Promoción '{promo.NombrePromocion}' creada correctamente.";
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Hubo un error al guardar la promoción en la base de datos.";
        }
        return RedirectToPage();
    }

    // PRP-05: búsqueda de productos por servidor para el modal de
    // promociones (por nombre y por categoría). Como el original.
    public async Task<JsonResult> OnGetBuscarProductosPromoAsync(string? criterio, int? idCategoria)
    {
        var query = _context.Productos
            .Include(p => p.IdCategoriaNavigation)
            .Where(p => p.Activo && p.FechaBaja == null)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(criterio))
        {
            string term = criterio.Trim().ToLower();
            query = query.Where(p => p.Nombre.ToLower().Contains(term));
        }

        if (idCategoria.HasValue && idCategoria.Value > 0)
        {
            query = query.Where(p => p.IdCategoria == idCategoria.Value);
        }

        var resultados = await query
            .OrderBy(p => p.Nombre)
            .Select(p => new
            {
                id = p.IdProducto,
                nombre = p.Nombre,
                idCategoria = p.IdCategoria,
                categoria = p.IdCategoriaNavigation != null ? p.IdCategoriaNavigation.NombreCategoria : "General",
                precio = p.Precio,
                existencia = p.Existencia
            })
            .ToListAsync();

        return new JsonResult(resultados);
    }

    // PRP-01: eliminar mica (POST normal con confirmación; el borrado
    // falla con mensaje si la mica está asociada a históricos).
    public async Task<IActionResult> OnPostEliminarMicaAsync(int id)
    {
        try
        {
            var mica = await _context.Micas.FirstOrDefaultAsync(m => m.IdMica == id);
            if (mica == null)
            {
                TempData["ErrorMessage"] = "La mica seleccionada no existe o ya fue eliminada.";
                return RedirectToPage();
            }

            _context.Micas.Remove(mica);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Mica eliminada correctamente.";
        }
        catch (Exception)
        {
            TempData["ErrorMessage"] = "No se puede eliminar esta mica porque está asociada a registros históricos.";
        }
        return RedirectToPage();
    }

    // PRP-02: eliminar promoción. Se limpia IdProductos antes de borrar
    // (evita dejar huérfanos en la relación muchos-a-muchos) y se apaga
    // el flag Promocion de los productos que no quedan en otra promoción.
    public async Task<IActionResult> OnPostEliminarPromocionAsync(int id)
    {
        try
        {
            var promo = await _context.Promociones
                .Include(p => p.IdProductos)
                .FirstOrDefaultAsync(p => p.IdPromocion == id);

            if (promo == null)
            {
                TempData["ErrorMessage"] = "La promoción no existe o ya fue eliminada.";
                return RedirectToPage();
            }

            var idsProductos = promo.IdProductos.Select(p => p.IdProducto).ToList();
            promo.IdProductos.Clear();
            _context.Promociones.Remove(promo);
            await _context.SaveChangesAsync();

            if (idsProductos.Any())
            {
                var enOtrasPromos = await _context.Promociones
                    .Where(p => p.IdPromocion != id)
                    .SelectMany(p => p.IdProductos.Select(pr => pr.IdProducto))
                    .Distinct()
                    .ToListAsync();
                var aLimpiar = await _context.Productos
                    .Where(p => idsProductos.Contains(p.IdProducto) && !enOtrasPromos.Contains(p.IdProducto))
                    .ToListAsync();
                foreach (var p in aLimpiar)
                    p.Promocion = false;
                if (aLimpiar.Any())
                    await _context.SaveChangesAsync();
            }

            TempData["SuccessMessage"] = "Promoción eliminada correctamente.";
        }
        catch (Exception)
        {
            TempData["ErrorMessage"] = "No se pudo eliminar la promoción porque ya está vinculada a ventas realizadas.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostGuardarMicaAsync()
    {
        string materialLimpio = MaterialMica?.Trim() ?? string.Empty;
        string tratamientoLimpio = TratamientoMica?.Trim() ?? string.Empty;
        string rangoLimpio = RangoGraduacionMica?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(materialLimpio) || string.IsNullOrWhiteSpace(tratamientoLimpio)
            || string.IsNullOrWhiteSpace(rangoLimpio) || PrecioMica <= 0m)
        {
            TempData["ErrorMessage"] = "Todos los campos de la mica son obligatorios y el precio debe ser mayor a $0.00.";
            return RedirectToPage();
        }

        // HU-08.1 (original): la comparación ignora mayúsculas y espacios.
        // La BD además tiene el índice único uq_mica (material, tratamiento,
        // rangoGraduacion) como segunda barrera. Al editar se excluye la
        // propia mica del chequeo.
        bool existeCombinacion = await _context.Micas.AnyAsync(m =>
            (MicaIdEditar <= 0 || m.IdMica != MicaIdEditar) &&
            m.Material.ToLower() == materialLimpio.ToLower() &&
            (m.Tratamiento ?? "").ToLower() == tratamientoLimpio.ToLower() &&
            m.RangoGraduacion.ToLower() == rangoLimpio.ToLower());

        if (existeCombinacion)
        {
            TempData["ErrorMessage"] = "Esta combinación de Mica ya está registrada en la matriz de precios.";
            return RedirectToPage();
        }

        try
        {
            if (MicaIdEditar > 0)
            {
                var mica = await _context.Micas.FirstOrDefaultAsync(m => m.IdMica == MicaIdEditar);
                if (mica != null)
                {
                    mica.Material = materialLimpio;
                    mica.RangoGraduacion = rangoLimpio;
                    mica.Tratamiento = tratamientoLimpio;
                    mica.Precio = decimal.Round(PrecioMica, 2);
                }
                else
                {
                    // F-PRP-a: antes no hacía nada y aun así reportaba éxito.
                    TempData["ErrorMessage"] = "La mica a editar no existe.";
                    return RedirectToPage();
                }
            }
            else
            {
                _context.Micas.Add(new Mica
                {
                    Material = materialLimpio,
                    RangoGraduacion = rangoLimpio,
                    Tratamiento = tratamientoLimpio,
                    Precio = decimal.Round(PrecioMica, 2)
                });
            }

            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Choque contra el índice único uq_mica (carrera entre dos
            // altas simultáneas con la misma combinación).
            TempData["ErrorMessage"] = "Esta combinación de Mica ya está registrada en la matriz de precios.";
            return RedirectToPage();
        }

        TempData["SuccessMessage"] = "Catálogo de micas actualizado.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCrearClasePrecioAsync()
    {
        if (string.IsNullOrWhiteSpace(NombreClasePrecio))
        {
            TempData["ErrorMessage"] = "Ingresa el nombre de la clase de precio.";
            return RedirectToPage();
        }

        _context.ClasePrecios.Add(new ClasePrecio
        {
            Nombre = NombreClasePrecio.Trim(),
            RangoMinimo = RangoMinimoClase,
            RangoMaximo = RangoMaximoClase
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Clase de precio registrada.";
        return RedirectToPage();
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}