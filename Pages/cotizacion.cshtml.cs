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
public class cotizacionModel : PageModel
{
    private readonly MiApplicationDbContext _context;
    private readonly AutorizacionService _authService;

    public cotizacionModel(MiApplicationDbContext context, AutorizacionService authService)
    {
        _context = context;
        _authService = authService;
    }

    public List<Cliente> ClientesList { get; set; } = new();
    // C1: TODAS las recetas (las vencidas también se muestran con marca
    // [VENCIDA]; el servidor sigue rechazándolas al guardar).
    public List<Receta> RecetasTodas { get; set; } = new();
    public List<Mica> MicasCatalogo { get; set; } = new();
    public List<Producto> ArmazonesDisponibles { get; set; } = new();
    public List<Laboratorio> LaboratoriosActivos { get; set; } = new();
    // C3: categorías para la cascada categoría → producto.
    public List<Categoria> Categorias { get; set; } = new();

    public decimal PrecioExamenActual { get; set; }
    public int VigenciaBonificacionDias { get; set; }
    public int PorcentajeAnticipoMinimo { get; set; }

    [BindProperty(SupportsGet = true)] public int? IdCliente { get; set; }

    [BindProperty] public int ClienteId { get; set; }
    [BindProperty] public int RecetaId { get; set; }
    [BindProperty] public int? MicaId { get; set; }
    [BindProperty] public int? ArmazonId { get; set; }
    // C3: apartado multi-producto serializado por la vista (líneas
    // {tipo: "mica"|"producto", id}). Si viene vacío se usa MicaId/ArmazonId.
    [BindProperty] public string ApartadoJson { get; set; } = "[]";
    [BindProperty] public bool AplicarBonificacionExamen { get; set; }
    [BindProperty] public decimal DescuentoExtra { get; set; }
    [BindProperty] public string? MotivoDescuento { get; set; }
    [BindProperty] public string? NotasAdicionales { get; set; }
    [BindProperty] public int DiasValidez { get; set; } = 15;

    // Autorización descuento si lo solicita Vendedor
    [BindProperty] public string? EncargadoUsuario { get; set; }
    [BindProperty] public string? EncargadoContrasena { get; set; }
    [BindProperty] public int? IdAutorizacionAprobada { get; set; }

    // Datos opcionales para convertir a Pedido de inmediato desde el modal
    [BindProperty] public bool ConvertirAPedido { get; set; }
    [BindProperty] public int IdLaboratorio { get; set; }
    [BindProperty] public string? TelefonoContacto { get; set; }
    [BindProperty] public DateOnly? FechaPromesa { get; set; }
    [BindProperty] public decimal AnticipoMonto { get; set; }
    [BindProperty] public string FormaPagoAnticipo { get; set; } = "Efectivo";

    // Anticipo menor al mínimo: razón obligatoria + autorización del Encargado.
    [BindProperty] public string? MotivoAnticipoMenor { get; set; }

    public async Task OnGetAsync()
    {
        await CargarCatalogosAsync();
        if (IdCliente.HasValue && IdCliente.Value > 0)
            ClienteId = IdCliente.Value;
    }

    private async Task CargarCatalogosAsync()
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);

        ClientesList = await _context.Clientes.AsNoTracking().OrderBy(c => c.Nombre).ToListAsync();
        RecetasTodas = await _context.Receta
            .AsNoTracking()
            .Include(r => r.MicaMinimaNavigation)
            .Include(r => r.MicaRecomendadaNavigation)
            .OrderByDescending(r => r.IdReceta)
            .ToListAsync();

        MicasCatalogo = await _context.Micas.AsNoTracking().OrderBy(m => m.Material).ToListAsync();

        ArmazonesDisponibles = await _context.Productos
            .AsNoTracking()
            .Where(p => p.Activo && p.FechaBaja == null && p.Existencia > 0 && p.IdCategoria != 4)
            .OrderBy(p => p.Nombre)
            .ToListAsync();

        LaboratoriosActivos = await _context.Laboratorios
            .AsNoTracking()
            .Where(l => l.Activo)
            .OrderBy(l => l.Nombre)
            .ToListAsync();

        Categorias = await _context.Categorias
            .AsNoTracking()
            .OrderBy(c => c.NombreCategoria)
            .ToListAsync();

        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        PrecioExamenActual = param?.PrecioExamen ?? 250m;
        VigenciaBonificacionDias = param?.VigenciaBonificacion ?? 30;
        PorcentajeAnticipoMinimo = param?.AnticipoMinimo ?? 20;
    }

    // C1 (restaurado del original): todas las recetas del cliente, con
    // marca de vencida y datos de micas sugeridas. La vista auto-selecciona
    // la primera vigente.
    public async Task<JsonResult> OnGetRecetasPorClienteAsync(int idCliente)
    {
        var recetas = await (from r in _context.Receta
                            where r.IdCliente == idCliente
                            orderby r.Fecha descending
                            join mMin in _context.Micas on r.MicaMinima equals mMin.IdMica into joinMin
                            from mMinima in joinMin.DefaultIfEmpty()
                            join mRec in _context.Micas on r.MicaRecomendada equals mRec.IdMica into joinRec
                            from mRecomendada in joinRec.DefaultIfEmpty()
                            select new
                            {
                                r.IdReceta,
                                fechaStr = r.Fecha.ToString("dd/MM/yyyy"),
                                vigenciaStr = r.Vigencia.ToString("dd/MM/yyyy"),
                                esVencida = r.Vigencia < DateOnly.FromDateTime(DateTime.Now),
                                recetaExterna = r.RecetaExterna,
                                minimaId = mMinima != null ? mMinima.IdMica : 0,
                                minimaNombre = mMinima != null ? $"{mMinima.Material} - {mMinima.Tratamiento}" : "No especificada",
                                minimaPrecio = mMinima != null ? mMinima.Precio : 0.00m,
                                recomendadaId = mRecomendada != null ? mRecomendada.IdMica : 0,
                                recomendadaNombre = mRecomendada != null ? $"{mRecomendada.Material} - {mRecomendada.Tratamiento}" : "No especificada",
                                recomendadaPrecio = mRecomendada != null ? mRecomendada.Precio : 0.00m
                            }).ToListAsync();

        return new JsonResult(recetas);
    }

    // C3 (restaurado del original): productos de una categoría para la
    // cascada. idCategoria <= 0 trae todas las categorías. Solo activos,
    // sin baja y con existencia.
    public async Task<JsonResult> OnGetProductosPorCategoriaAsync(int idCategoria)
    {
        var productos = await _context.Productos
            .Where(p => p.Activo && p.FechaBaja == null && (p.Existencia ?? 0) > 0
                && (idCategoria <= 0 || p.IdCategoria == idCategoria))
            .OrderBy(p => p.Nombre)
            .Select(p => new
            {
                p.IdProducto,
                p.Nombre,
                p.Precio,
                p.Existencia
            })
            .ToListAsync();

        return new JsonResult(productos);
    }

    // C2 (decisión 1c): bonificación de la cotización — receta interna
    // vigente primero; si no hay, crédito de examen pagado (HU-09.3).
    public async Task<JsonResult> OnGetBonificacionExamenAsync(int idCliente, int idReceta)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var param = await _context.ParametroNegocios.AsNoTracking().FirstOrDefaultAsync();
        int vigenciaBonif = param?.VigenciaBonificacion ?? 30;

        var receta = await _context.Receta.AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdReceta == idReceta && r.IdCliente == idCliente);
        bool aplicaReceta = receta != null && !receta.RecetaExterna && receta.Vigencia >= hoy;

        int? folioCredito = null;
        if (!aplicaReceta)
        {
            var fechaLimite = hoy.AddDays(-vigenciaBonif);
            var credito = await _context.Venta
                .Where(v => v.IdCliente == idCliente
                         && v.ExamenComprado == true
                         && !v.CreditoExamenUsado
                         && v.Estado == "Activa"
                         && v.Fecha >= fechaLimite)
                .OrderByDescending(v => v.FolioVenta)
                .FirstOrDefaultAsync();
            folioCredito = credito?.FolioVenta;
        }

        return new JsonResult(new
        {
            aplicaReceta = aplicaReceta,
            tieneCredito = folioCredito.HasValue,
            origen = aplicaReceta ? "receta" : (folioCredito.HasValue ? "credito" : null),
            folioCredito = folioCredito
        });
    }

    // C4 (restaurado del original): registra al cliente en la lista de
    // espera y redirige a ella.
    public async Task<IActionResult> OnGetAgregarListaEsperaAsync(int idCliente)
    {
        if (idCliente <= 0) return RedirectToPage();

        var nuevaEspera = new ListaEspera
        {
            IdCliente = idCliente,
            HoraLlegada = DateTime.Now,
            ClienteAtendido = false
        };

        _context.ListaEsperas.Add(nuevaEspera);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "El cliente ha sido añadido exitosamente a la lista de espera.";

        return RedirectToPage("/listaEspera");
    }

    // Una línea del apartado multi-producto (C3).
    public class ApartadoLineaDto
    {
        public string Tipo { get; set; } = "";
        public int Id { get; set; }
    }

    public async Task<IActionResult> OnPostGuardarCotizacionAsync()
    {
        if (!TryObtenerIdEmpleado(out int empleadoId))
            return RedirectToPage("/login");

        await CargarCatalogosAsync();

        var cliente = await _context.Clientes.FirstOrDefaultAsync(c => c.IdCliente == ClienteId);
        var receta = await _context.Receta.FirstOrDefaultAsync(r => r.IdReceta == RecetaId && r.IdCliente == ClienteId);

        if (cliente == null || receta == null)
        {
            TempData["ErrorMessage"] = "Selecciona un cliente y una receta válida perteneciente al mismo paciente.";
            return Page();
        }

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (receta.Vigencia < hoy)
        {
            TempData["ErrorMessage"] = "La receta seleccionada está vencida. Se requiere realizar un nuevo examen.";
            return Page();
        }

        // C3: apartado multi-producto. Las líneas vienen en ApartadoJson
        // (la vista las serializa); si viene vacío se usa MicaId/ArmazonId.
        var lineasApartado = new List<ApartadoLineaDto>();
        try
        {
            lineasApartado = JsonSerializer.Deserialize<List<ApartadoLineaDto>>(ApartadoJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch
        {
            lineasApartado = new List<ApartadoLineaDto>();
        }
        if (!lineasApartado.Any())
        {
            if (MicaId.HasValue && MicaId.Value > 0)
                lineasApartado.Add(new ApartadoLineaDto { Tipo = "mica", Id = MicaId.Value });
            if (ArmazonId.HasValue && ArmazonId.Value > 0)
                lineasApartado.Add(new ApartadoLineaDto { Tipo = "producto", Id = ArmazonId.Value });
        }

        var idsMicas = lineasApartado.Where(l => l.Tipo == "mica").Select(l => l.Id).Distinct().ToList();
        var idsProductos = lineasApartado.Where(l => l.Tipo == "producto").Select(l => l.Id).Distinct().ToList();
        var micasDb = await _context.Micas.Where(m => idsMicas.Contains(m.IdMica)).ToDictionaryAsync(m => m.IdMica);
        var productosDb = await _context.Productos.Where(p => idsProductos.Contains(p.IdProducto)).ToDictionaryAsync(p => p.IdProducto);

        // Precios reales desde BD (nunca los del cliente) y stock por producto.
        var lineasDetalle = new List<(string Tipo, int Id, string Descripcion, decimal Precio)>();
        var conteoProductos = new Dictionary<int, int>();
        foreach (var lin in lineasApartado)
        {
            if (lin.Tipo == "mica")
            {
                if (!micasDb.TryGetValue(lin.Id, out var micaLin))
                {
                    TempData["ErrorMessage"] = $"La mica #{lin.Id} del apartado no existe.";
                    return Page();
                }
                lineasDetalle.Add(("mica", micaLin.IdMica, $"{micaLin.Material} ({micaLin.Tratamiento})", micaLin.Precio));
            }
            else
            {
                if (!productosDb.TryGetValue(lin.Id, out var prodLin))
                {
                    TempData["ErrorMessage"] = $"El producto #{lin.Id} del apartado no existe.";
                    return Page();
                }
                if (!prodLin.Activo || prodLin.FechaBaja != null)
                {
                    TempData["ErrorMessage"] = $"El producto '{prodLin.Nombre}' está dado de baja.";
                    return Page();
                }
                conteoProductos[lin.Id] = conteoProductos.GetValueOrDefault(lin.Id) + 1;
                lineasDetalle.Add(("producto", prodLin.IdProducto, prodLin.Nombre, prodLin.Precio));
            }
        }

        if (!lineasDetalle.Any())
        {
            TempData["ErrorMessage"] = "Debes seleccionar al menos una mica o un armazón para cotizar.";
            return Page();
        }

        foreach (var kv in conteoProductos)
        {
            var prod = productosDb[kv.Key];
            if ((prod.Existencia ?? 0) < kv.Value)
            {
                TempData["ErrorMessage"] = $"El producto '{prod.Nombre}' no tiene existencia suficiente (disponible: {prod.Existencia ?? 0}, se cotizan {kv.Value}).";
                return Page();
            }
        }

        // Compatibilidad: primera mica / primer producto del apartado
        // (campos heredados del DetalleCotizacion y de la conversión).
        var primeraMica = lineasDetalle.FirstOrDefault(l => l.Tipo == "mica");
        var primerProducto = lineasDetalle.FirstOrDefault(l => l.Tipo == "producto");
        Mica? mica = primeraMica.Id != 0 && micasDb.TryGetValue(primeraMica.Id, out var m1) ? m1 : null;
        Producto? armazon = primerProducto.Id != 0 && productosDb.TryGetValue(primerProducto.Id, out var p1) ? p1 : null;

        decimal precioMica = lineasDetalle.Where(l => l.Tipo == "mica").Sum(l => l.Precio);
        decimal precioArmazon = lineasDetalle.Where(l => l.Tipo == "producto").Sum(l => l.Precio);
        decimal bruto = decimal.Round(precioMica + precioArmazon, 2);

        // C2 (decisión 1c): bonificación AMBAS — receta interna vigente
        // primero; si no hay, crédito de examen pagado sin usar (HU-09.3).
        decimal bonifExamen = 0m;
        int? idVentaExamenBonif = null;
        if (AplicarBonificacionExamen)
        {
            bool bonificaPorReceta = !receta.RecetaExterna && receta.Vigencia >= hoy;
            if (!bonificaPorReceta)
            {
                var fechaLimite = hoy.AddDays(-VigenciaBonificacionDias);
                var ventaExamen = await _context.Venta
                    .Where(v => v.IdCliente == ClienteId
                             && v.ExamenComprado == true
                             && !v.CreditoExamenUsado
                             && v.Estado == "Activa"
                             && v.Fecha >= fechaLimite)
                    .OrderByDescending(v => v.FolioVenta)
                    .FirstOrDefaultAsync();

                if (ventaExamen == null)
                {
                    TempData["ErrorMessage"] = $"El paciente no tiene receta interna vigente ni un examen pagado sin usar en los últimos {VigenciaBonificacionDias} días para bonificar.";
                    return Page();
                }

                idVentaExamenBonif = ventaExamen.FolioVenta;
            }

            bonifExamen = PrecioExamenActual;
        }

        decimal descManual = DescuentoExtra > 0m ? decimal.Round(DescuentoExtra, 2) : 0m;
        int? encargadoAuthId = null;

        if (descManual > 0m)
        {
            if (string.IsNullOrWhiteSpace(MotivoDescuento))
            {
                TempData["ErrorMessage"] = "Debes indicar el motivo del descuento adicional.";
                return Page();
            }

            var resAuth = await _authService.ValidarOConsumirAutorizacionAsync(
                idEmpleadoSolicita: empleadoId,
                esEncargadoActual: User.IsInRole("Encargado"),
                tipoAccion: "Descuento en Cotización",
                folioReferencia: $"Cliente-{ClienteId}",
                motivo: MotivoDescuento.Trim(),
                detalle: $"Descuento de ${descManual:0.00} en cotización",
                usuarioEncargado: EncargadoUsuario,
                contrasenaEncargado: EncargadoContrasena,
                idAutorizacionPrevia: IdAutorizacionAprobada);

            if (!resAuth.Autorizado)
            {
                TempData["ErrorMessage"] = resAuth.Mensaje;
                return Page();
            }

            encargadoAuthId = resAuth.IdEncargadoAutoriza;
        }

        decimal descuentoTotal = decimal.Round(bonifExamen + descManual, 2);
        decimal totalCalculado = Math.Max(0m, decimal.Round(bruto - descuentoTotal, 2));

        var resumenJson = JsonSerializer.Serialize(new
        {
            IdMica = mica?.IdMica,
            MicaDescripcion = mica != null ? $"{mica.Material} ({mica.Tratamiento})" : "Mica propia del cliente",
            PrecioMica = precioMica,
            IdProducto = armazon?.IdProducto,
            ArmazonDescripcion = armazon?.Nombre ?? "Armazón propio del cliente",
            PrecioArmazon = precioArmazon,
            Lineas = lineasDetalle.Select(l => new { Tipo = l.Tipo, Id = l.Id, Descripcion = l.Descripcion, Precio = l.Precio }),
            Notas = NotasAdicionales?.Trim()
        });

        // Anticipo mínimo (20% por defecto): se valida ANTES de abrir la
        // transacción, porque si falta autorización la solicitud pendiente
        // debe guardarse (un Rollback la borraría). Si el vendedor quiere
        // registrar el pedido con menos, pide autorización al Encargado
        // CON RAZÓN; el Encargado acepta o rechaza en Autorizaciones.
        // La cotización aún no existe (se crea en la transacción), así que
        // la aprobación se ata al cliente, no al folio de cotización.
        bool anticipoBajoMinimo = false;
        if (ConvertirAPedido)
        {
            var cajaPrevia = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
            if (cajaPrevia == null)
            {
                TempData["ErrorMessage"] = "Para convertir la cotización a pedido debes tener un turno de caja abierto.";
                return Page();
            }

            decimal anticipoMinReq = decimal.Round(totalCalculado * (PorcentajeAnticipoMinimo / 100m), 2);
            if (AnticipoMonto > totalCalculado)
            {
                TempData["ErrorMessage"] = $"El anticipo no puede ser mayor al total de la cotización (${totalCalculado:0.00}).";
                return Page();
            }

            anticipoBajoMinimo = AnticipoMonto < anticipoMinReq;
            if (anticipoBajoMinimo)
            {
                if (string.IsNullOrWhiteSpace(MotivoAnticipoMenor))
                {
                    TempData["ErrorMessage"] = $"El anticipo mínimo es del {PorcentajeAnticipoMinimo}% (${anticipoMinReq:0.00}). Para registrarlo con menos, escribe la razón y pide autorización al encargado.";
                    return Page();
                }

                var resAuthAnticipo = await _authService.ValidarOConsumirAutorizacionAsync(
                    idEmpleadoSolicita: empleadoId,
                    esEncargadoActual: User.IsInRole("Encargado"),
                    tipoAccion: "AnticipoMenorMinimo",
                    folioReferencia: $"Cliente-{ClienteId}",
                    motivo: MotivoAnticipoMenor.Trim(),
                    detalle: $"Anticipo ${AnticipoMonto:0.00} menor al mínimo {PorcentajeAnticipoMinimo}% (${anticipoMinReq:0.00}) de ${totalCalculado:0.00}.",
                    usuarioEncargado: EncargadoUsuario,
                    contrasenaEncargado: EncargadoContrasena,
                    idAutorizacionPrevia: IdAutorizacionAprobada);

                if (!resAuthAnticipo.Autorizado)
                {
                    TempData["ErrorMessage"] = resAuthAnticipo.Mensaje;
                    return Page();
                }
            }
        }

        using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            var cot = new Cotizacion
            {
                IdCliente = ClienteId,
                IdEmpleado = empleadoId,
                IdReceta = RecetaId,
                IdVentaExamenBonificado = idVentaExamenBonif,
                Receta = true,
                BonificacionExamen = bonifExamen > 0m,
                DetalleCotizacion = resumenJson,
                Descuento = descManual,
                TotalCalculado = totalCalculado,
                FechaCotizo = hoy,
                FechaExpiracion = hoy.AddDays(DiasValidez > 0 ? DiasValidez : 15)
            };

            _context.Cotizaciones.Add(cot);
            await _context.SaveChangesAsync();

            if (descManual > 0m && encargadoAuthId.HasValue)
            {
                _authService.RegistrarBitacoraSinGuardar(
                    idEmpleado: empleadoId,
                    idEncargado: encargadoAuthId.Value,
                    tipoAccion: "Descuento en Cotización",
                    folioReferencia: cot.IdCotizacion.ToString(),
                    cambioRealizado: $"Descuento de ${descManual:0.00} aplicado en cotización #{cot.IdCotizacion}.",
                    motivo: MotivoDescuento!.Trim());
            }

            if (!ConvertirAPedido)
            {
                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                TempData["SuccessMessage"] = $"Cotización #{cot.IdCotizacion} guardada por ${totalCalculado:0.00}.";
                return RedirectToPage("/ListaCotizaciones");
            }

            // Conversión directa a Pedido con cobro de anticipo en caja
            var caja = await _context.CajaTurno.FirstOrDefaultAsync(c => c.Estado == "Abierta");
            if (caja == null)
            {
                await tx.RollbackAsync();
                TempData["ErrorMessage"] = "Para convertir la cotización a pedido debes tener un turno de caja abierto.";
                return Page();
            }

            if (IdLaboratorio <= 0)
            {
                await tx.RollbackAsync();
                TempData["ErrorMessage"] = "Selecciona el laboratorio óptico que fabricará el pedido.";
                return Page();
            }

            // El anticipo mínimo ya se validó (con su autorización) antes de
            // abrir la transacción; aquí solo se usa el monto.

            // C3: descontar del stock cada producto del apartado (agrupado por
            // producto, no solo el primer armazón).
            foreach (var kv in conteoProductos)
            {
                var prodStock = productosDb[kv.Key];
                prodStock.Existencia = (prodStock.Existencia ?? 0) - kv.Value;
            }

            if (idVentaExamenBonif.HasValue)
            {
                var vEx = await _context.Venta.FirstOrDefaultAsync(v => v.FolioVenta == idVentaExamenBonif.Value);
                if (vEx != null) vEx.CreditoExamenUsado = true;
            }

            decimal saldoPendiente = decimal.Round(totalCalculado - AnticipoMonto, 2);
            string tel = string.IsNullOrWhiteSpace(TelefonoContacto)
                ? (cliente.Telefono ?? "Sin teléfono")
                : TelefonoContacto.Trim();

            var pedido = new Pedido
            {
                IdCliente = ClienteId,
                IdCotizacion = cot.IdCotizacion,
                IdLaboratorio = IdLaboratorio,
                Telefono = tel,
                FechaRegisEp = hoy,
                FechaPromesa = FechaPromesa ?? hoy.AddDays(5),
                Anticipo = AnticipoMonto > 0m,
                AnticipoTotal = decimal.Round(AnticipoMonto, 2),
                SaldoPendiente = saldoPendiente,
                Estado = "En laboratorio"
            };

            _context.Pedidos.Add(pedido);
            await _context.SaveChangesAsync();

            _context.HistorialPedido.Add(new HistorialPedido
            {
                FolioPedido = pedido.FolioPedido,
                IdEmpleado = empleadoId,
                Estado = "En laboratorio",
                FechaCambio = DateTime.Now,
                Comentario = $"Pedido creado desde Cotización #{cot.IdCotizacion}. Anticipo: ${AnticipoMonto:0.00}. Saldo: ${saldoPendiente:0.00}." + (anticipoBajoMinimo ? $" (menor al mínimo {PorcentajeAnticipoMinimo}%, autorizado por el encargado.)" : "")
            });

            if (AnticipoMonto > 0m)
            {
                // La venta del anticipo se liga al armazón cotizado o, si la
                // cotización no tiene armazón (solo mica), al producto genérico
                // 'Anticipo pedido'. Nunca al producto 1 ('Ray-Ban Clubmaster'),
                // un armazón real no vendido.
                int? idProductoVentaAnticipo = armazon?.IdProducto;
                if (!idProductoVentaAnticipo.HasValue)
                {
                    var prodGenerico = await _context.Productos
                        .AsNoTracking()
                        .FirstOrDefaultAsync(p => p.Nombre == "Anticipo pedido");
                    if (prodGenerico == null)
                    {
                        await tx.RollbackAsync();
                        TempData["ErrorMessage"] = "Falta el producto genérico 'Anticipo pedido' en la base de datos. Agrégalo en el catálogo antes de convertir con anticipo.";
                        return Page();
                    }
                    idProductoVentaAnticipo = prodGenerico.IdProducto;
                }

                var ventaAnticipo = new Venta
                {
                    IdCliente = ClienteId,
                    IdEmpleado = empleadoId,
                    IdProducto = idProductoVentaAnticipo.Value,
                    IdCajaTurno = caja.IdCajaTurno,
                    IdPedido = pedido.FolioPedido,
                    Fecha = hoy,
                    Cantidad = 1,
                    PrecioVenta = decimal.Round(AnticipoMonto, 2),
                    Descuento = 0m,
                    Total = decimal.Round(AnticipoMonto, 2),
                    FormaPago = FormaPagoAnticipo,
                    EfectivoRecibido = FormaPagoAnticipo == "Efectivo" ? decimal.Round(AnticipoMonto, 2) : null,
                    Cambio = 0m,
                    ExamenComprado = false,
                    CreditoExamenUsado = false,
                    Estado = "Activa"
                };

                _context.Venta.Add(ventaAnticipo);
                await _context.SaveChangesAsync();

                _context.PagoVenta.Add(new PagoVenta
                {
                    FolioVenta = ventaAnticipo.FolioVenta,
                    FormaPago = FormaPagoAnticipo,
                    Monto = decimal.Round(AnticipoMonto, 2),
                    Referencia = $"Anticipo Pedido #{pedido.FolioPedido}"
                });

                _context.Tickets.Add(new Ticket { FolioVenta = ventaAnticipo.FolioVenta });
            }

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["SuccessMessage"] = $"Pedido #{pedido.FolioPedido} generado y enviado a laboratorio.";
            return RedirectToPage("/TableroPedidos");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            TempData["ErrorMessage"] = $"Error al guardar cotización/pedido: {ex.Message}";
            return Page();
        }
    }

    private bool TryObtenerIdEmpleado(out int idEmpleado)
    {
        idEmpleado = 0;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out idEmpleado) && idEmpleado > 0;
    }
}