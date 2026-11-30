using Microsoft.EntityFrameworkCore;
using Proyecto.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Services;

public class ResultadoAutorizacion
{
    public bool Autorizado { get; set; }
    public int? IdEncargadoAutoriza { get; set; }
    public int? IdAutorizacionUsada { get; set; }
    public string Mensaje { get; set; } = string.Empty;
}

public class AutorizacionService
{
    private readonly MiApplicationDbContext _context;

    public AutorizacionService(MiApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ResultadoAutorizacion> ResolverOSolicitarAsync(
        int idEmpleadoActor,
        bool actorEsEncargado,
        string tipoAccion,
        string motivo,
        string? detalle = null,
        string? folioReferencia = null,
        string? contrasenaEncargado = null)
    {
        if (actorEsEncargado)
        {
            return new ResultadoAutorizacion
            {
                Autorizado = true,
                IdEncargadoAutoriza = idEmpleadoActor,
                Mensaje = "Autorizado directamente por Encargado."
            };
        }

        // 1. Verificar si ingresó contraseña de un Encargado activo en el momento
        if (!string.IsNullOrWhiteSpace(contrasenaEncargado))
        {
            var encargados = await _context.Empleados
                .Include(e => e.IdRolNavigation)
                .Where(e => e.Activo && e.IdRolNavigation.NombreRol == "Encargado")
                .ToListAsync();

            foreach (var enc in encargados)
            {
                if (PasswordHelper.VerifyPassword(contrasenaEncargado, enc.Contrasena, out bool rehash))
                {
                    if (rehash)
                    {
                        enc.Contrasena = PasswordHelper.HashPassword(contrasenaEncargado);
                    }

                    var registroAuth = new Autorizacion
                    {
                        IdEmpleadoSolicita = idEmpleadoActor,
                        IdEncargadoAutoriza = enc.IdEmpleado,
                        TipoAccion = tipoAccion,
                        FolioReferencia = folioReferencia,
                        Motivo = motivo,
                        Detalle = detalle,
                        Estado = "Aprobada",
                        Usada = true,
                        FechaSolicitud = DateTime.Now,
                        FechaResolucion = DateTime.Now
                    };
                    _context.Autorizaciones.Add(registroAuth);
                    await _context.SaveChangesAsync();

                    return new ResultadoAutorizacion
                    {
                        Autorizado = true,
                        IdEncargadoAutoriza = enc.IdEmpleado,
                        IdAutorizacionUsada = registroAuth.IdAutorizacion,
                        Mensaje = $"Autorizado en sitio por {enc.Nombre}."
                    };
                }
            }

            return new ResultadoAutorizacion
            {
                Autorizado = false,
                Mensaje = "Contraseña de Encargado incorrecta."
            };
        }

        // 2. Verificar si existe una autorización aprobada vigente (últimas 2 horas) y no usada.
        // La aprobación está atada al folio: una aprobación para cancelar la
        // venta A no puede usarse para cancelar la venta B (otro día u otro
        // vendedor). Si el llamador no pasa folio, se mantiene el criterio
        // anterior (la más reciente de ese empleado y acción).
        var limiteVigencia = DateTime.Now.AddHours(-2);
        var aprobada = await _context.Autorizaciones
            .Where(a => a.IdEmpleadoSolicita == idEmpleadoActor
                     && a.TipoAccion == tipoAccion
                     && a.Estado == "Aprobada"
                     && !a.Usada
                     && a.FechaResolucion != null
                     && a.FechaResolucion >= limiteVigencia
                     && (folioReferencia == null || a.FolioReferencia == folioReferencia))
            .OrderByDescending(a => a.FechaResolucion)
            .FirstOrDefaultAsync();

        if (aprobada != null)
        {
            aprobada.Usada = true;
            return new ResultadoAutorizacion
            {
                Autorizado = true,
                IdEncargadoAutoriza = aprobada.IdEncargadoAutoriza,
                IdAutorizacionUsada = aprobada.IdAutorizacion,
                Mensaje = "Autorización aprobada aplicada."
            };
        }

        // 3. Crear solicitud pendiente si no existe una idéntica pendiente
        bool yaPendiente = await _context.Autorizaciones.AnyAsync(a =>
            a.IdEmpleadoSolicita == idEmpleadoActor &&
            a.TipoAccion == tipoAccion &&
            a.Estado == "Pendiente" &&
            a.FolioReferencia == folioReferencia);

        if (!yaPendiente)
        {
            _context.Autorizaciones.Add(new Autorizacion
            {
                IdEmpleadoSolicita = idEmpleadoActor,
                TipoAccion = tipoAccion,
                FolioReferencia = folioReferencia,
                Motivo = motivo,
                Detalle = detalle,
                Estado = "Pendiente",
                Usada = false,
                FechaSolicitud = DateTime.Now
            });
            await _context.SaveChangesAsync();
        }

        return new ResultadoAutorizacion
        {
            Autorizado = false,
            Mensaje = "Se requiere autorización de un Encargado. Ingresa su contraseña o solicita aprobación en la Bandeja de Autorizaciones."
        };
    }

    // Busca una autorización aprobada vigente (últimas 2 h) y sin usar,
    // para este empleado, acción y folio. Es el mismo criterio que usa el
    // paso 2 de ResolverOSolicitarAsync, más el filtro por folio: sirve
    // para que, una vez aprobada una solicitud, completar la acción ya no
    // pida volver a llenar el motivo (está guardado en la autorización).
    public async Task<Autorizacion?> BuscarAprobadaVigenteAsync(
        int idEmpleadoSolicita, string tipoAccion, string? folioReferencia)
    {
        var limiteVigencia = DateTime.Now.AddHours(-2);
        return await _context.Autorizaciones
            .Where(a => a.IdEmpleadoSolicita == idEmpleadoSolicita
                     && a.TipoAccion == tipoAccion
                     && a.Estado == "Aprobada"
                     && !a.Usada
                     && a.FechaResolucion != null
                     && a.FechaResolucion >= limiteVigencia
                     && (folioReferencia == null || a.FolioReferencia == folioReferencia))
            .OrderByDescending(a => a.FechaResolucion)
            .FirstOrDefaultAsync();
    }

    // Valida o consume una autorización para una acción sensible.
    // A diferencia de ResolverOSolicitarAsync, aquí se puede verificar a un
    // Encargado concreto (usuarioEncargado) y consumir una autorización
    // aprobada específica (idAutorizacionPrevia), de un solo uso.
    public async Task<ResultadoAutorizacion> ValidarOConsumirAutorizacionAsync(
        int idEmpleadoSolicita,
        bool esEncargadoActual,
        string tipoAccion,
        string? folioReferencia = null,
        string? motivo = null,
        string? detalle = null,
        string? usuarioEncargado = null,
        string? contrasenaEncargado = null,
        int? idAutorizacionPrevia = null,
        decimal? montoADevolver = null)
    {
        // 1. El actor ya es Encargado: autorizado directo.
        if (esEncargadoActual)
        {
            return new ResultadoAutorizacion
            {
                Autorizado = true,
                IdEncargadoAutoriza = idEmpleadoSolicita,
                Mensaje = "Autorizado directamente por Encargado."
            };
        }

        // 2. Consumir una autorización aprobada específica (un solo uso).
        // Si ya no es válida, se sigue con los demás métodos.
        if (idAutorizacionPrevia.HasValue)
        {
            var previa = await _context.Autorizaciones.FirstOrDefaultAsync(a =>
                a.IdAutorizacion == idAutorizacionPrevia.Value &&
                a.Estado == "Aprobada" &&
                !a.Usada);

            if (previa != null)
            {
                previa.Usada = true;
                await _context.SaveChangesAsync();

                return new ResultadoAutorizacion
                {
                    Autorizado = true,
                    IdEncargadoAutoriza = previa.IdEncargadoAutoriza,
                    IdAutorizacionUsada = previa.IdAutorizacion,
                    Mensaje = "Autorización aprobada aplicada."
                };
            }
        }

        // 3. Verificar usuario + contraseña de un Encargado (concreto o cualquiera).
        if (!string.IsNullOrWhiteSpace(contrasenaEncargado))
        {
            var query = _context.Empleados
                .Include(e => e.IdRolNavigation)
                .Where(e => e.Activo && e.IdRolNavigation.NombreRol == "Encargado");

            if (!string.IsNullOrWhiteSpace(usuarioEncargado))
            {
                string usuario = usuarioEncargado;
                query = query.Where(e => e.Usuario == usuario);
            }

            foreach (var enc in await query.ToListAsync())
            {
                if (PasswordHelper.VerifyPassword(contrasenaEncargado, enc.Contrasena, out bool rehash))
                {
                    if (rehash)
                    {
                        enc.Contrasena = PasswordHelper.HashPassword(contrasenaEncargado);
                    }

                    var registroAuth = new Autorizacion
                    {
                        IdEmpleadoSolicita = idEmpleadoSolicita,
                        IdEncargadoAutoriza = enc.IdEmpleado,
                        TipoAccion = tipoAccion,
                        FolioReferencia = folioReferencia,
                        Motivo = motivo ?? string.Empty,
                        Detalle = detalle,
                        MontoADevolver = montoADevolver,
                        Estado = "Aprobada",
                        Usada = true,
                        FechaSolicitud = DateTime.Now,
                        FechaResolucion = DateTime.Now
                    };
                    _context.Autorizaciones.Add(registroAuth);
                    await _context.SaveChangesAsync();

                    return new ResultadoAutorizacion
                    {
                        Autorizado = true,
                        IdEncargadoAutoriza = enc.IdEmpleado,
                        IdAutorizacionUsada = registroAuth.IdAutorizacion,
                        Mensaje = $"Autorizado en sitio por {enc.Nombre}."
                    };
                }
            }

            return new ResultadoAutorizacion
            {
                Autorizado = false,
                Mensaje = "Usuario o contraseña de Encargado incorrectos."
            };
        }

        // 4. Sin credenciales: buscar una aprobada vigente y consumirla; si no
        // hay, crear la solicitud pendiente (misma lógica que ResolverOSolicitarAsync).
        return await ResolverOSolicitarAsync(
            idEmpleadoSolicita,
            false,
            tipoAccion,
            motivo ?? string.Empty,
            detalle,
            folioReferencia,
            null);
    }

    public async Task<ResultadoAutorizacion> ResolverSolicitudPendienteAsync(
        int idAutorizacion,
        int idEncargado,
        bool aprobar,
        string? motivoRechazo = null,
        decimal? montoADevolver = null,
        string? motivoAprobacion = null)
    {
        var auth = await _context.Autorizaciones.FirstOrDefaultAsync(a => a.IdAutorizacion == idAutorizacion);
        if (auth == null || auth.Estado != "Pendiente")
        {
            return new ResultadoAutorizacion
            {
                Autorizado = false,
                Mensaje = "La solicitud no existe o ya fue resuelta."
            };
        }

        auth.IdEncargadoAutoriza = idEncargado;
        auth.FechaResolucion = DateTime.Now;
        auth.Estado = aprobar ? "Aprobada" : "Rechazada";

        if (aprobar)
        {
            // El Encargado decide cuánto del anticipo se devuelve (cancelación
            // de pedido) y con qué razón. Queda guardado en la autorización
            // para que al completar la cancelación se aplique ese monto.
            auth.MontoADevolver = montoADevolver;
            if (montoADevolver.HasValue || !string.IsNullOrWhiteSpace(motivoAprobacion))
            {
                string decision = $"Decisión: devolver ${montoADevolver ?? 0m:0.00}."
                    + (!string.IsNullOrWhiteSpace(motivoAprobacion) ? $" {motivoAprobacion.Trim()}" : "");
                string combinado = string.IsNullOrWhiteSpace(auth.Detalle) ? decision : $"{auth.Detalle} | {decision}";
                auth.Detalle = combinado.Length > 255 ? combinado.Substring(0, 255) : combinado;
            }
        }

        if (!aprobar && !string.IsNullOrWhiteSpace(motivoRechazo))
        {
            auth.Detalle = string.IsNullOrWhiteSpace(auth.Detalle)
                ? $"Rechazada: {motivoRechazo.Trim()}"
                : $"{auth.Detalle} | Rechazada: {motivoRechazo.Trim()}";
        }

        RegistrarBitacoraSinGuardar(
            idEmpleado: auth.IdEmpleadoSolicita,
            idEncargado: idEncargado,
            tipoAccion: aprobar ? $"Aprobación: {auth.TipoAccion}" : $"Rechazo: {auth.TipoAccion}",
            folioReferencia: auth.FolioReferencia ?? auth.IdAutorizacion.ToString(),
            cambioRealizado: auth.Detalle ?? auth.Motivo,
            motivo: aprobar ? auth.Motivo : (motivoRechazo ?? auth.Motivo),
            estado: auth.Estado);

        await _context.SaveChangesAsync();

        return new ResultadoAutorizacion
        {
            Autorizado = true,
            Mensaje = aprobar ? "Solicitud aprobada correctamente." : "Solicitud rechazada."
        };
    }

    public void RegistrarBitacoraSinGuardar(
        int idEmpleado,
        int idEncargado,
        string tipoAccion,
        string? folioReferencia,
        string? cambioRealizado,
        string? motivo,
        string? estado = "Aplicado")
    {
        _context.Bitacoras.Add(new Bitacora
        {
            IdEmpleado = idEmpleado,
            IdEncargado = idEncargado,
            FechaReporte = DateOnly.FromDateTime(DateTime.Now),
            FechaHora = DateTime.Now,
            TipoAccion = tipoAccion,
            FolioReferencia = folioReferencia,
            CambioRealizado = cambioRealizado,
            Motivo = motivo,
            Estado = estado
        });
    }
}