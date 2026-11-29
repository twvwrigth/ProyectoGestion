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
using System.Text.Json;
using System.Threading.Tasks;

namespace Proyecto.Pages;

[Authorize(Roles = "Encargado,Vendedor")]
public class Venta_CobroExamenModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;
    // V4 (HU-12.2): motor de promociones restaurado del original. Se instancia
    // directo con el contexto para no tocar Program.cs (registro de servicios).
    private readonly PromocionService _promociones;

    public Venta_CobroExamenModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
        _promociones = new PromocionService(context);
    }

    public CajaTurno? CajaAbierta { get; set; }
    public decimal PrecioExamenActual { get; set; }
    public int VigenciaBonificacionDias { get; set; }

    public List<Cliente> ClientesList { get; set; } = new();
    public List<Producto> ProductosDisponibles { get; set; } = new();
    public List<Promocion> PromocionesVigentes { get; set; } = new();
    public List<Pedido> PedidosConSaldo { get; set; } = new();
    public List<Reparacion> ReparacionesPorCobrar { get; set; } = new();

    [BindProperty] public int IdCliente { get; set; }
    [BindProperty] public bool CobrarExamen { get; set; }
    [BindProperty] public bool AplicarBonificacionExamen { get; set; }
    [BindProperty] public decimal DescuentoManualMonto { get; set; }
    // V5a (HU-12.3): tipo del descuento manual: "Monto" ($) o "Porcentaje" (%).
    [BindProperty] public string DescuentoManualTipo { get; set; } = "Monto";
    [BindProperty] public string? MotivoDescuentoManual { get; set; }
    [BindProperty] public string CarritoJson { get; set; } = "[]";
    [BindProperty] public string PagosJson { get; set; } = "[]";

    // Campos para autorización de descuento manual (Vendedor)
    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    // Campos para cobro de saldo de Pedido o Reparación
    [BindProperty] public string TipoCobroServicio { get; set; } = "Pedido";
    [BindProperty] public int FolioServicio { get; set; }
    [BindProperty] public decimal MontoAbonoServicio { get; set; }
    [BindProperty] public string FormaPagoServicio { get; set; } = "Efectivo";
    [BindProperty] public string? ReferenciaServicio { get; set; }

    public class CarritoItemDto
    {
        public int IdProducto { get; set; }
        public int Cantidad { get; set; }
        public int? IdPromocion { get; set; }
    }

    public class PagoItemDto
    {
        public string FormaPago { get; set; } = "Efectivo";
        public decimal Monto { get; set; }
        public string? Referencia { get; set; }
        // V6 (ERR-10): solo para Efectivo, lo que entregó el cliente en esa
        // línea (el modal de cobro lo captura en inputEfectivoRecibido).
        // Si viene null se toma el monto de la línea (sin cambio).
        public decimal? EfectivoRecibido { get; set; }
    }

    public async Task OnGetAsync()
    {
        await CargarDatosPantallaAsync();
    }

    // =========================================================================
    // HANDLER AJAX: Búsqueda dual de Clientes por Nombre o Teléfono
    // (restaurado de la versión original).
    // =========================================================================
    public async Task<JsonResult> OnGetBuscarClientesAsync(string criterio)
    {
        if (string.IsNullOrWhiteSpace(criterio)) return new JsonResult(new List<object>());

        string term = criterio.Trim().ToLower();
        var clientes = await _context.Clientes
            .Where(c => c.Nombre.ToLower().Contains(term) || (c.Telefono != null && c.Telefono.Contains(term)))
            .Take(10)
            .Select(c => new {
                id = c.IdCliente,
                nombre = c.Nombre,
                telefono = string.IsNullOrEmpty(c.Telefono) ? "" : c.Telefono
            })
            .ToListAsync();

        return new JsonResult(clientes);
    }

    // =========================================================================
    // HANDLER AJAX: Búsqueda de Productos con Filtro y Stock en Tiempo Real
    // (V1, restaurado del original). Busca por nombre/categoría/código
    // (id numérico o "PRD-007"), solo Activos, top 20 con Existencia actual.
    // =========================================================================
    public async Task<JsonResult> OnGetBuscarProductosAsync(string criterio)
    {
        string term = string.IsNullOrWhiteSpace(criterio) ? "" : criterio.Trim().ToLower();
        int? codigoBuscado = null;
        if (term.StartsWith("prd-") && int.TryParse(term[4..], out var n1))
            codigoBuscado = n1;
        else if (int.TryParse(term, out var n2))
            codigoBuscado = n2;

        var productos = await _context.Productos
            .Include(p => p.IdCategoriaNavigation)
            .Where(p => p.Activo && (term == ""
                || (codigoBuscado != null && p.IdProducto == codigoBuscado)
                || p.Nombre.ToLower().Contains(term)
                || (p.IdCategoriaNavigation != null && p.IdCategoriaNavigation.NombreCategoria.ToLower().Contains(term))))
            .Take(20)
            .Select(p => new {
                id = p.IdProducto,
                nombre = p.Nombre,
                categoria = p.IdCategoriaNavigation != null ? p.IdCategoriaNavigation.NombreCategoria : "General",
                precio = p.Precio,
                existencia = p.Existencia ?? 0
            })
            .ToListAsync();

        return new JsonResult(productos);
    }

    // =========================================================================
    // HANDLER AJAX: Promociones aplicables al carrito (V4, HU-12.2).
    // La vista lo consulta al cambiar el carrito y muestra la sugerencia
    // con su desglose; el cobro vuelve a calcularlo en el servidor.
    // GET ?handler=Promociones&productosIds=7,12&cantidades=2,1
    // =========================================================================
    public async Task<IActionResult> OnGetPromocionesAsync(string? productosIds, string? cantidades)
    {
        // Las cantidades van en paralelo a los ids (misma posición); se
        // agrupan por id antes de consultar, sin depender del orden de la BD.
        var idsPedidos = (productosIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var n) ? n : 0)
            .Where(n => n > 0)
            .ToList();
        var cantsPedidas = (cantidades ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var n) ? n : 0)
            .ToList();
        var cantidadPorId = new Dictionary<int, int>();
        for (int i = 0; i < idsPedidos.Count; i++)
        {
            int cant = i < cantsPedidas.Count && cantsPedidas[i] > 0 ? cantsPedidas[i] : 1;
            cantidadPorId[idsPedidos[i]] = cantidadPorId.GetValueOrDefault(idsPedidos[i]) + cant;
        }

        if (cantidadPorId.Count == 0)
            return new JsonResult(new { success = true, descuento = 0m, detalle = new List<object>() });

        var productos = await _context.Productos
            .Where(p => cantidadPorId.Keys.Contains(p.IdProducto))
            .Select(p => new { p.IdProducto, p.Precio })
            .ToListAsync();

        var lineas = productos.Select(p => (p.IdProducto, p.Precio, cantidadPorId[p.IdProducto])).ToList();
        var resultado = await _promociones.CalcularDescuentoAsync(lineas, DateOnly.FromDateTime(DateTime.Today));

        return new JsonResult(new
        {
            success = true,
            descuento = resultado.DescuentoTotal,
            detalle = resultado.Detalle.Select(d => new { nombre = d.NombrePromocion, tipo = d.Tipo, monto = d.Descuento })
        });
    }

    // HU-09.3 (regla de bonificación, decisión 1c): un examen pagado en una
    // venta anterior, no usado todavía, de una venta Activa y dentro de la
    // vigencia, se puede descontar de esta compra. Devuelve la venta que lo
    // originó (o null si no hay crédito).
    private async Task<Venta?> CreditoExamenDisponibleAsync(int idCliente, int diasVigencia)
    {
        var limite = DateOnly.FromDateTime(DateTime.Today.AddDays(-diasVigencia));
        return await _context.Venta
            .Where(v => v.IdCliente == idCliente
                && (v.ExamenComprado ?? false)
                && !v.CreditoExamenUsado
                && v.Estado == "Activa"
                && v.Fecha >= limite)
            .OrderByDescending(v => v.Fecha)
            .FirstOrDefaultAsync();
    }

    // =========================================================================
    // HANDLER AJAX: Consultar Costo de Examen y Bonificación Vigente (V3).
    // Decisión 1c (AMBAS): receta INTERNA vigente primero; si no hay,
    // crédito de examen pagado sin usar dentro de la vigencia (HU-09.3).
    // =========================================================================
    public async Task<JsonResult> OnGetConsultarProductoAsync(int idProducto, int idCliente)
    {
        var parametros = await _context.ParametroNegocios.FirstOrDefaultAsync(p => p.IdParametro == 1);
        decimal precioExamen = parametros?.PrecioExamen ?? 250.00m;
        int diasVigencia = parametros?.VigenciaBonificacion ?? 30;

        bool aplicaBonificacion = false;
        bool tieneCreditoExamen = false;
        int? folioCredito = null;
        if (idCliente > 0)
        {
            var fechaLimite = DateOnly.FromDateTime(DateTime.Today.AddDays(-diasVigencia));
            aplicaBonificacion = await _context.Receta
                .AnyAsync(r => r.IdCliente == idCliente && !r.RecetaExterna && r.Fecha >= fechaLimite);

            // HU-09.3: si no hay receta interna vigente, un examen ya pagado
            // dentro de la vigencia se descuenta de esta compra.
            if (!aplicaBonificacion)
            {
                var credito = await CreditoExamenDisponibleAsync(idCliente, diasVigencia);
                tieneCreditoExamen = credito != null;
                folioCredito = credito?.FolioVenta;
            }
        }

        return new JsonResult(new {
            success = true,
            precioExamen = precioExamen,
            aplicaBonificacion = aplicaBonificacion,
            tieneCreditoExamen = tieneCreditoExamen,
            origenBonificacion = aplicaBonificacion ? "receta" : (tieneCreditoExamen ? "credito" : null),
            folioCredito = folioCredito
        });
    }

    // =========================================================================
    // HANDLER AJAX: Alta rápida de cliente desde la venta (HU-09.1).
    // Solo nombre y teléfono; si el teléfono ya existe devuelve ese
    // cliente en lugar de duplicarlo. (Restaurado de la versión original.)
    // =========================================================================
    public async Task<IActionResult> OnPostCrearClienteRapidoAsync(string nombre, string? telefono)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return new JsonResult(new { success = false, message = "El nombre del cliente es obligatorio." });

        nombre = nombre.Trim();
        telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();

        if (telefono != null && (telefono.Length != 10 || !telefono.All(char.IsDigit)))
            return new JsonResult(new { success = false, message = "El teléfono debe tener 10 dígitos." });

        if (telefono != null)
        {
            var existente = await _context.Clientes.FirstOrDefaultAsync(c => c.Telefono == telefono);
            if (existente != null)
                return new JsonResult(new { success = true, id = existente.IdCliente, nombre = existente.Nombre, telefono = existente.Telefono, mensaje = "Ya existía un cliente con ese teléfono; se seleccionó ese cliente." });
        }

        var cliente = new Cliente { Nombre = nombre, Telefono = telefono, AvisoPrivacidad = false };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return new JsonResult(new { success = true, id = cliente.IdCliente, nombre = cliente.Nombre, telefono = cliente.Telefono ?? "", mensaje = "Cliente creado." });
    }

    private async Task CargarDatosPantallaAsync()
    {
        CajaAbierta = await _context.CajaTurno
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Estado == "Abierta");

        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        PrecioExamenActual = param?.PrecioExamen ?? 250m;
        VigenciaBonificacionDias = param?.VigenciaBonificacion ?? 30;

        ClientesList = await _context.Clientes
            .AsNoTracking()
            .OrderBy(c => c.Nombre)
            .ToListAsync();

        ProductosDisponibles = await _context.Productos
            .AsNoTracking()
            .Include(p => p.IdCategoriaNavigation)
            .Where(p => p.Activo && p.FechaBaja == null && p.Existencia > 0)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        PromocionesVigentes = await _context.Promociones
            .AsNoTracking()
            .Include(pr => pr.IdProductos)
            .Where(pr => pr.FechaInicio <= hoy && pr.FechaFin >= hoy)
            .ToListAsync();

        PedidosConSaldo = await _context.Pedidos
            .AsNoTracking()
            .Include(p => p.IdClienteNavigation)
            .Where(p => p.SaldoPendiente > 0 && p.Estado != "Cancelado")
            .OrderByDescending(p => p.FolioPedido)
            .ToListAsync();

        ReparacionesPorCobrar = await _context.Reparaciones
            .AsNoTracking()
            .Include(r => r.IdClienteNavigation)
            .Where(r => r.PrecioEstimado > 0)
            .OrderByDescending(r => r.FolioReparacion)
            .Take(50)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostRegistrarVentaAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "Debes abrir un turno de caja antes de registrar ventas o cobros.";
            return RedirectToPage("/Index");
        }

        // V11 (decisión 7a): guardar el estado del formulario para
        // rehidratarlo si el POST falla (antes el redirect vaciaba el
        // carrito). En éxito se borran estas claves.
        await GuardarEstadoParaRehidratarAsync();

        if (IdCliente <= 0 || !await _context.Clientes.AnyAsync(c => c.IdCliente == IdCliente))
        {
            TempData["ErrorMessage"] = "Selecciona un cliente válido.";
            return RedirectToPage();
        }

        List<CarritoItemDto> itemsCarrito;
        List<PagoItemDto> pagosLista;
        try
        {
            itemsCarrito = JsonSerializer.Deserialize<List<CarritoItemDto>>(CarritoJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            pagosLista = JsonSerializer.Deserialize<List<PagoItemDto>>(PagosJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch
        {
            TempData["ErrorMessage"] = "Formato inválido en carrito o pagos.";
            return RedirectToPage();
        }

        // V7 (ERR-11): validar formas de pago y referencias en el servidor
        // (copiado del original, ProcesarVenta): whitelist de formas, cada
        // monto > 0 y referencia obligatoria para Tarjeta/Transferencia.
        // Se valida ANTES del filtro por monto para no descartar en silencio
        // líneas inválidas.
        var formasValidas = new HashSet<string> { "Efectivo", "Tarjeta", "Transferencia" };
        foreach (var p in pagosLista)
        {
            if (string.IsNullOrWhiteSpace(p.FormaPago) || !formasValidas.Contains(p.FormaPago))
            {
                TempData["ErrorMessage"] = $"Forma de pago inválida: {p.FormaPago}.";
                return RedirectToPage();
            }
            if (p.Monto <= 0m)
            {
                TempData["ErrorMessage"] = "Cada pago debe ser mayor a $0.00.";
                return RedirectToPage();
            }
            if ((p.FormaPago == "Tarjeta" || p.FormaPago == "Transferencia") && string.IsNullOrWhiteSpace(p.Referencia))
            {
                TempData["ErrorMessage"] = $"El pago con {p.FormaPago} necesita su referencia (autorización o folio).";
                return RedirectToPage();
            }
        }

        itemsCarrito = itemsCarrito.Where(i => i.IdProducto > 0 && i.Cantidad > 0).ToList();
        pagosLista = pagosLista.Where(p => p.Monto > 0).ToList();

        // V9 (ERR-3): agrupar duplicados por producto antes de validar e
        // insertar (UNIQUE uq_detalle_venta folioVenta+idProducto). La
        // cantidad agrupada es la que se valida contra el stock.
        itemsCarrito = itemsCarrito
            .GroupBy(i => i.IdProducto)
            .Select(g => new CarritoItemDto
            {
                IdProducto = g.Key,
                Cantidad = g.Sum(x => x.Cantidad),
                IdPromocion = g.Select(x => x.IdPromocion).FirstOrDefault(x => x.HasValue)
            })
            .ToList();

        if (!itemsCarrito.Any() && !CobrarExamen)
        {
            TempData["ErrorMessage"] = "Agrega al menos un producto o marca el cobro de examen visual.";
            return RedirectToPage();
        }

        if (!pagosLista.Any())
        {
            TempData["ErrorMessage"] = "Debes especificar al menos una forma de pago.";
            return RedirectToPage();
        }

        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        decimal precioExamen = param?.PrecioExamen ?? 250m;
        int vigenciaBonif = param?.VigenciaBonificacion ?? 30;
        var hoy = DateOnly.FromDateTime(DateTime.Today);

        var idsProductos = itemsCarrito.Select(i => i.IdProducto).Distinct().ToList();
        var productosDb = await _context.Productos
            .Where(p => idsProductos.Contains(p.IdProducto))
            .ToDictionaryAsync(p => p.IdProducto);

        var promosDb = await _context.Promociones
            .Include(pr => pr.IdProductos)
            .Where(pr => pr.FechaInicio <= hoy && pr.FechaFin >= hoy)
            .ToDictionaryAsync(pr => pr.IdPromocion);

        decimal subtotalProductos = 0m;
        decimal descuentoPromos = 0m;
        var detallesAInsertar = new List<DetalleVenta>();

        foreach (var item in itemsCarrito)
        {
            if (!productosDb.TryGetValue(item.IdProducto, out var prod))
            {
                TempData["ErrorMessage"] = $"Producto #{item.IdProducto} no encontrado.";
                return RedirectToPage();
            }

            // V10 (ERR-6): no vender productos dados de baja (mismo criterio
            // que la carga del modal y que cotización).
            if (!prod.Activo || prod.FechaBaja != null)
            {
                TempData["ErrorMessage"] = $"El producto '{prod.Nombre}' está dado de baja.";
                return RedirectToPage();
            }

            if (prod.Existencia < item.Cantidad)
            {
                TempData["ErrorMessage"] = $"Stock insuficiente para '{prod.Nombre}'. Disponible: {prod.Existencia}.";
                return RedirectToPage();
            }

            decimal brutoLinea = decimal.Round(prod.Precio * item.Cantidad, 2);
            decimal descLinea = 0m;

            if (item.IdPromocion.HasValue && promosDb.TryGetValue(item.IdPromocion.Value, out var promo))
            {
                bool aplicaAProducto = !promo.IdProductos.Any() || promo.IdProductos.Any(p => p.IdProducto == prod.IdProducto);
                if (aplicaAProducto)
                {
                    if (promo.TipoPromocion == "Porcentaje")
                    {
                        descLinea = decimal.Round(brutoLinea * ((promo.PorcentajePromo ?? 0m) / 100m), 2);
                    }
                    else if (promo.TipoPromocion == "MontoFijo")
                    {
                        descLinea = Math.Min(brutoLinea, decimal.Round((promo.PorcentajePromo ?? 0m) * item.Cantidad, 2));
                    }
                    else if (promo.TipoPromocion == "Paquete" && promo.PorcentajePromo < prod.Precio)
                    {
                        descLinea = decimal.Round((prod.Precio - (promo.PorcentajePromo ?? 0m)) * item.Cantidad, 2);
                    }
                }
            }

            decimal subtotalLinea = decimal.Round(brutoLinea - descLinea, 2);
            subtotalProductos += brutoLinea;
            descuentoPromos += descLinea;

            detallesAInsertar.Add(new DetalleVenta
            {
                IdProducto = prod.IdProducto,
                Cantidad = item.Cantidad,
                PrecioUnitario = prod.Precio,
                Descuento = descLinea,
                Subtotal = subtotalLinea
            });
        }

        // V4 (HU-12.2): promociones automáticas. El servidor calcula la mejor
        // promo vigente con PromocionService y aplica la mayor entre la
        // automática y la suma de las manuales por línea; si gana la
        // automática, se reparte proporcionalmente entre líneas (original).
        if (detallesAInsertar.Any())
        {
            var lineasPromo = itemsCarrito
                .Select(i => (i.IdProducto, productosDb[i.IdProducto].Precio, i.Cantidad))
                .ToList();
            var resultadoPromoAuto = await _promociones.CalcularDescuentoAsync(lineasPromo, hoy);
            if (resultadoPromoAuto.DescuentoTotal > descuentoPromos)
            {
                decimal autoTotal = resultadoPromoAuto.DescuentoTotal;
                decimal asignado = 0m;
                for (int idx = 0; idx < detallesAInsertar.Count; idx++)
                {
                    var det = detallesAInsertar[idx];
                    decimal brutoLinea = decimal.Round(det.PrecioUnitario * det.Cantidad, 2);
                    decimal descLineaAuto;
                    if (idx == detallesAInsertar.Count - 1)
                        descLineaAuto = autoTotal - asignado;
                    else
                        descLineaAuto = subtotalProductos > 0m
                            ? decimal.Round(autoTotal * brutoLinea / subtotalProductos, 2)
                            : 0m;
                    asignado += descLineaAuto;
                    det.Descuento = descLineaAuto;
                    det.Subtotal = decimal.Round(brutoLinea - descLineaAuto, 2);
                }
                descuentoPromos = autoTotal;
            }
        }

        // Validación de bonificación de examen (decisión 1c: AMBAS — receta
        // interna vigente primero; si no hay, crédito de examen pagado
        // HU-09.3, que se marca como usado al cobrar).
        decimal bonificacionExamenAplicada = 0m;
        Venta? ventaCreditoUsado = null;
        if (AplicarBonificacionExamen && itemsCarrito.Any())
        {
            var fechaLimite = hoy.AddDays(-vigenciaBonif);
            bool tieneRecetaInterna = await _context.Receta
                .AnyAsync(r => r.IdCliente == IdCliente && !r.RecetaExterna && r.Fecha >= fechaLimite);

            if (!tieneRecetaInterna)
            {
                ventaCreditoUsado = await CreditoExamenDisponibleAsync(IdCliente, vigenciaBonif);
                if (ventaCreditoUsado == null)
                {
                    TempData["ErrorMessage"] = $"El cliente no cuenta con receta interna vigente ni con un examen pagado sin usar en los últimos {vigenciaBonif} días para aplicar bonificación.";
                    return RedirectToPage();
                }
            }

            bonificacionExamenAplicada = precioExamen;
        }

        decimal cargoExamen = CobrarExamen ? precioExamen : 0m;

        // V5a (HU-12.3): descuento manual por porcentaje o monto. El % se
        // calcula sobre (subtotal de productos − promociones), como el original.
        if (DescuentoManualTipo != "Monto" && DescuentoManualTipo != "Porcentaje")
        {
            TempData["ErrorMessage"] = "Tipo de descuento manual inválido.";
            return RedirectToPage();
        }
        decimal baseDescManual = Math.Max(0m, subtotalProductos - descuentoPromos);
        decimal descManual = 0m;
        if (DescuentoManualMonto > 0m)
        {
            if (DescuentoManualTipo == "Porcentaje")
            {
                if (DescuentoManualMonto > 100m)
                {
                    TempData["ErrorMessage"] = "El descuento manual por porcentaje no puede pasar del 100%.";
                    return RedirectToPage();
                }
                descManual = decimal.Round(baseDescManual * (DescuentoManualMonto / 100m), 2);
            }
            else
            {
                descManual = Math.Min(decimal.Round(DescuentoManualMonto, 2), baseDescManual);
            }
        }

        // Autorización obligatoria si hay descuento manual
        int? encargadoAutorizaId = null;
        if (descManual > 0m)
        {
            if (string.IsNullOrWhiteSpace(MotivoDescuentoManual))
            {
                TempData["ErrorMessage"] = "Debes indicar el motivo del descuento manual.";
                return RedirectToPage();
            }

            var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
                idEmpleadoSolicita: empleadoId,
                esEncargadoActual: User.IsInRole("Encargado"),
                tipoAccion: "Descuento Manual en Venta",
                folioReferencia: $"Cliente-{IdCliente}",
                motivo: MotivoDescuentoManual.Trim(),
                detalle: $"Descuento manual {(DescuentoManualTipo == "Porcentaje" ? $"{DescuentoManualMonto:0.##}% " : "")}por ${descManual:0.00}",
                usuarioEncargado: EncargadoUsuario,
                contrasenaEncargado: EncargadoContrasena,
                idAutorizacionPrevia: IdAutorizacionAprobada);

            if (!resAuth.Autorizado)
            {
                TempData["ErrorMessage"] = resAuth.Mensaje;
                return RedirectToPage();
            }

            encargadoAutorizaId = resAuth.IdEncargadoAutoriza;
        }

        decimal totalDescuentos = decimal.Round(descuentoPromos + bonificacionExamenAplicada + descManual, 2);
        decimal totalFinal = decimal.Round(subtotalProductos + cargoExamen - totalDescuentos, 2);

        if (totalFinal < 0m)
        {
            TempData["ErrorMessage"] = "El descuento total no puede superar el importe de la venta.";
            return RedirectToPage();
        }

        decimal sumaPagos = decimal.Round(pagosLista.Sum(p => p.Monto), 2);
        if (Math.Abs(sumaPagos - totalFinal) > 0.01m)
        {
            TempData["ErrorMessage"] = $"La suma de los pagos (${sumaPagos:0.00}) no coincide con el total a cobrar (${totalFinal:0.00}).";
            return RedirectToPage();
        }

        // V6 (ERR-10): efectivo recibido y cambio (original .cs L520-524).
        // Por línea de Efectivo el recibido es el que mandó el cliente o,
        // si no mandó, el monto de la línea (sin cambio). El cambio es lo
        // recibido en efectivo menos lo cobrado en efectivo.
        decimal efectivoRecibidoTotal = 0m;
        decimal sumaEfectivo = 0m;
        foreach (var p in pagosLista)
        {
            if (p.FormaPago == "Efectivo")
            {
                decimal recibido = p.EfectivoRecibido ?? p.Monto;
                if (recibido < p.Monto)
                {
                    TempData["ErrorMessage"] = "El efectivo recibido de una línea no puede ser menor que su monto.";
                    return RedirectToPage();
                }
                sumaEfectivo += p.Monto;
                efectivoRecibidoTotal += recibido;
            }
        }
        decimal cambioTotal = efectivoRecibidoTotal - sumaEfectivo;

        string formaPagoResumen = pagosLista.Count == 1 ? pagosLista[0].FormaPago : "Combinado";

        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            // La Venta exige IdProducto (NOT NULL). Venta con productos -> primer
            // producto del carrito; venta solo de examen (carrito vacío) -> el
            // producto genérico 'Anticipo pedido' ($0, ver script_bd.sql).
            int idProductoVenta = itemsCarrito.Any()
                ? itemsCarrito[0].IdProducto
                : (await _context.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Nombre == "Anticipo pedido"))?.IdProducto ?? 0;

            var venta = new Venta
            {
                IdCajaTurno = caja.IdCajaTurno,
                IdCliente = IdCliente,
                IdEmpleado = empleadoId,
                IdProducto = idProductoVenta,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                FormaPago = formaPagoResumen,
                Descuento = totalDescuentos,
                Total = totalFinal,
                EfectivoRecibido = efectivoRecibidoTotal > 0 ? efectivoRecibidoTotal : null,
                Cambio = cambioTotal > 0 ? cambioTotal : null,
                ExamenComprado = CobrarExamen,
                Estado = "Activa"
            };

            _context.Venta.Add(venta);
            await _context.SaveChangesAsync();

            foreach (var det in detallesAInsertar)
            {
                det.FolioVenta = venta.FolioVenta;
                _context.DetalleVenta.Add(det);

                var prod = productosDb[det.IdProducto];
                prod.Existencia -= det.Cantidad;
            }

            foreach (var p in pagosLista)
            {
                _context.PagoVenta.Add(new PagoVenta
                {
                    FolioVenta = venta.FolioVenta,
                    FormaPago = p.FormaPago,
                    Monto = decimal.Round(p.Monto, 2),
                    Referencia = string.IsNullOrWhiteSpace(p.Referencia) ? null : p.Referencia.Trim()
                });
            }

            _context.Tickets.Add(new Ticket { FolioVenta = venta.FolioVenta });

            // V3 (HU-09.3): si la bonificación vino del crédito de examen
            // pagado, se marca como usado para que no se vuelva a descontar.
            if (ventaCreditoUsado != null)
            {
                ventaCreditoUsado.CreditoExamenUsado = true;
            }

            if (descManual > 0m && encargadoAutorizaId.HasValue)
            {
                _authService.RegistrarBitacoraSinGuardar(
                    idEmpleado: empleadoId,
                    idEncargado: encargadoAutorizaId.Value,
                    tipoAccion: "Descuento Manual en Venta",
                    folioReferencia: venta.FolioVenta.ToString(),
                    cambioRealizado: $"Descuento manual de ${descManual:0.00} aplicado en venta #{venta.FolioVenta}.",
                    motivo: MotivoDescuentoManual!.Trim());
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            // Venta registrada: se vuelve a la misma página y se muestra el
            // modal de venta exitosa con el folio (lleva el enlace al ticket,
            // por eso es modal y no toast). El toast de éxito no se usa aquí.
            // V11: la venta sí se cobró, así que se borra el estado guardado
            // para rehidratar (no debe repintarse el carrito ya cobrado).
            TempData.Remove("CarritoRehidratar");
            TempData.Remove("PagosRehidratar");
            TempData.Remove("ClienteRehidratar");
            TempData.Remove("FormularioRehidratar");
            TempData["VentaExitosaFolio"] = venta.FolioVenta.ToString();
            TempData["VentaExitosaTotal"] = totalFinal.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            return RedirectToPage();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al procesar la venta: {ex.Message}";
            return RedirectToPage();
        }
    }

    public async Task<IActionResult> OnPostCobrarServicioAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
        if (caja == null)
        {
            TempData["ErrorMessage"] = "Debes abrir un turno de caja antes de cobrar.";
            return RedirectToPage("/Index");
        }

        if (MontoAbonoServicio <= 0m)
        {
            TempData["ErrorMessage"] = "El monto a cobrar debe ser mayor a $0.00.";
            return RedirectToPage();
        }

        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            int clienteId;
            string concepto;

            if (TipoCobroServicio == "Pedido")
            {
                var pedido = await _context.Pedidos.FirstOrDefaultAsync(p => p.FolioPedido == FolioServicio);
                if (pedido == null || pedido.SaldoPendiente <= 0m)
                {
                    TempData["ErrorMessage"] = "El pedido no existe o ya no tiene saldo pendiente.";
                    return RedirectToPage();
                }

                if (MontoAbonoServicio > pedido.SaldoPendiente)
                {
                    TempData["ErrorMessage"] = $"El abono (${MontoAbonoServicio:0.00}) supera el saldo pendiente (${pedido.SaldoPendiente:0.00}).";
                    return RedirectToPage();
                }

                pedido.Anticipo = true;
                pedido.AnticipoTotal = decimal.Round((pedido.AnticipoTotal ?? 0m) + MontoAbonoServicio, 2);
                pedido.SaldoPendiente = decimal.Round(pedido.SaldoPendiente - MontoAbonoServicio, 2);
                clienteId = pedido.IdCliente;
                concepto = $"Abono / Liquidación Pedido #{pedido.FolioPedido}";

                _context.HistorialPedido.Add(new HistorialPedido
                {
                    FolioPedido = pedido.FolioPedido,
                    IdEmpleado = empleadoId,
                    Estado = pedido.Estado,
                    FechaCambio = DateTime.Now,
                    Comentario = $"Cobro en caja por ${MontoAbonoServicio:0.00} ({FormaPagoServicio}). Saldo restante: ${pedido.SaldoPendiente:0.00}."
                });
            }
            else
            {
                var rep = await _context.Reparaciones.FirstOrDefaultAsync(r => r.FolioReparacion == FolioServicio);
                if (rep == null)
                {
                    TempData["ErrorMessage"] = "La orden de reparación no existe.";
                    return RedirectToPage();
                }

                clienteId = rep.IdCliente;
                concepto = $"Cobro Reparación #{rep.FolioReparacion}";
            }

            // La Venta exige IdProducto (NOT NULL): cobro de servicio sin producto
            // real -> genérico 'Anticipo pedido' ($0) o 'Reparación' ($0).
            string nombreGenerico = concepto.StartsWith("Cobro Reparación") ? "Reparación" : "Anticipo pedido";
            int idProductoGenerico = (await _context.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Nombre == nombreGenerico))?.IdProducto ?? 0;

            var venta = new Venta
            {
                IdCajaTurno = caja.IdCajaTurno,
                IdCliente = clienteId,
                IdEmpleado = empleadoId,
                IdProducto = idProductoGenerico,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                FormaPago = FormaPagoServicio,
                Descuento = 0m,
                Total = decimal.Round(MontoAbonoServicio, 2),
                ExamenComprado = false,
                Estado = "Activa"
            };

            _context.Venta.Add(venta);
            await _context.SaveChangesAsync();

            _context.PagoVenta.Add(new PagoVenta
            {
                FolioVenta = venta.FolioVenta,
                FormaPago = FormaPagoServicio,
                Monto = decimal.Round(MontoAbonoServicio, 2),
                Referencia = string.IsNullOrWhiteSpace(ReferenciaServicio) ? concepto : $"{concepto} - {ReferenciaServicio.Trim()}"
            });

            _context.Tickets.Add(new Ticket { FolioVenta = venta.FolioVenta });

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["SuccessMessage"] = $"{concepto} registrado por ${MontoAbonoServicio:0.00}.";
            return RedirectToPage("/Ticket", new { folio = venta.FolioVenta });
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al procesar el cobro: {ex.Message}";
            return RedirectToPage();
        }
    }

    // V11 (decisión 7a): el POST con redirect vaciaba el carrito. Antes de
    // validar se guarda el estado en TempData (carrito enriquecido con
    // nombre/precio/stock, pagos, cliente y campos del formulario); la vista
    // lo repinta al cargar si el POST falló. En éxito se borran las claves.
    private async Task GuardarEstadoParaRehidratarAsync()
    {
        TempData["PagosRehidratar"] = PagosJson;
        TempData["FormularioRehidratar"] = JsonSerializer.Serialize(new
        {
            cobrarExamen = CobrarExamen,
            aplicarBonificacion = AplicarBonificacionExamen,
            descuentoMonto = DescuentoManualMonto,
            descuentoTipo = DescuentoManualTipo,
            motivoDescuento = MotivoDescuentoManual
        });

        var cliente = IdCliente > 0
            ? await _context.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.IdCliente == IdCliente)
            : null;
        if (cliente != null)
        {
            TempData["ClienteRehidratar"] = JsonSerializer.Serialize(new
            {
                id = cliente.IdCliente,
                nombre = cliente.Nombre,
                telefono = cliente.Telefono ?? ""
            });
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<CarritoItemDto>>(CarritoJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            var ids = items.Select(i => i.IdProducto).Distinct().ToList();
            var prods = await _context.Productos.AsNoTracking()
                .Where(p => ids.Contains(p.IdProducto))
                .ToDictionaryAsync(p => p.IdProducto);
            var enriquecido = items
                .Where(i => i.IdProducto > 0 && i.Cantidad > 0)
                .Select(i => new
                {
                    idProducto = i.IdProducto,
                    cantidad = i.Cantidad,
                    idPromocion = i.IdPromocion,
                    nombre = prods.TryGetValue(i.IdProducto, out var pr) ? pr.Nombre : null,
                    precio = prods.TryGetValue(i.IdProducto, out var pr2) ? pr2.Precio : 0m,
                    stock = prods.TryGetValue(i.IdProducto, out var pr3) ? (pr3.Existencia ?? 0) : 0
                })
                .Where(x => x.nombre != null)
                .ToList();
            TempData["CarritoRehidratar"] = JsonSerializer.Serialize(enriquecido);
        }
        catch
        {
            TempData["CarritoRehidratar"] = CarritoJson;
        }
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}