using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Proyecto.Models;
using Proyecto.Models.Domain;

namespace Proyecto.Services
{
    /// <summary>
    /// Auditoría automática de trazabilidad (T06).
    /// Intercepta cada SaveChanges de Entity Framework y, para las entidades críticas,
    /// guarda en la tabla Auditorias: usuario, fecha/hora, acción, valores originales y valores nuevos.
    /// Como se ejecuta dentro del mismo SaveChanges/transacción, si la operación falla
    /// tampoco queda registro de auditoría (atomicidad).
    /// </summary>
    public class AuditoriaInterceptor : SaveChangesInterceptor
    {
        private static readonly HashSet<Type> EntidadesAuditadas = new()
        {
            typeof(Pedido), typeof(LineaDePedido), typeof(AsignacionLote),
            typeof(Producto), typeof(Lote), typeof(BajaPorMerma),
            typeof(Cliente), typeof(Proveedor), typeof(RemitoIngreso), typeof(DetalleIngreso),
            typeof(ApplicationUser), typeof(IdentityRole),
            typeof(IdentityUserRole<string>), typeof(IdentityRoleClaim<string>)
        };

        // Campos que nunca se guardan en la auditoría (datos sensibles o técnicos).
        private static readonly HashSet<string> CamposExcluidos = new(StringComparer.OrdinalIgnoreCase)
        {
            "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "AccessFailedCount",
            "NormalizedUserName", "NormalizedEmail", "NormalizedName"
        };

        private static readonly JsonSerializerOptions Json = new()
        {
            Converters = { new JsonStringEnumConverter() },
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly IHttpContextAccessor _http;
        private readonly List<Pendiente> _pendientes = new();
        private bool _guardandoAuditoria;

        public AuditoriaInterceptor(IHttpContextAccessor http) => _http = http;

        private sealed class Pendiente
        {
            public EntityEntry Entrada = null!;
            public string Accion = "";
            public string Entidad = "";
            public string? EntidadId;
            public string? Anteriores;
            public string? Nuevos;
        }

        // ---------------- Antes de guardar: capturamos los cambios ----------------
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (eventData.Context != null && !_guardandoAuditoria) Capturar(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context != null && !_guardandoAuditoria) Capturar(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        // ---------------- Después de guardar: persistimos la auditoría ----------------
        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            if (eventData.Context != null && !_guardandoAuditoria && _pendientes.Count > 0)
            {
                var registros = ArmarRegistros();
                try
                {
                    _guardandoAuditoria = true;
                    eventData.Context.Set<Auditoria>().AddRange(registros);
                    eventData.Context.SaveChanges();
                }
                finally { _guardandoAuditoria = false; }
            }
            return base.SavedChanges(eventData, result);
        }

        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context != null && !_guardandoAuditoria && _pendientes.Count > 0)
            {
                var registros = ArmarRegistros();
                try
                {
                    _guardandoAuditoria = true;
                    eventData.Context.Set<Auditoria>().AddRange(registros);
                    await eventData.Context.SaveChangesAsync(cancellationToken);
                }
                finally { _guardandoAuditoria = false; }
            }
            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            if (!_guardandoAuditoria) _pendientes.Clear();
            base.SaveChangesFailed(eventData);
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!_guardandoAuditoria) _pendientes.Clear();
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        // ---------------- Lógica ----------------
        private void Capturar(DbContext context)
        {
            _pendientes.Clear();

            foreach (var entrada in context.ChangeTracker.Entries())
            {
                if (!EntidadesAuditadas.Contains(entrada.Entity.GetType())) continue;

                var nombreEntidad = NombreEntidad(entrada.Entity.GetType());

                switch (entrada.State)
                {
                    case EntityState.Added:
                        // La clave todavía no existe (identity): se completa después de guardar.
                        _pendientes.Add(new Pendiente { Entrada = entrada, Accion = AccionesAuditoria.Alta, Entidad = nombreEntidad });
                        break;

                    case EntityState.Modified:
                    {
                        // Se leen los valores reales de la base: si el controlador usó Update() con un
                        // objeto desconectado, los "OriginalValues" no son confiables.
                        var enBase = entrada.GetDatabaseValues();
                        var anteriores = new Dictionary<string, object?>();
                        var nuevos = new Dictionary<string, object?>();

                        foreach (var prop in entrada.Properties)
                        {
                            var nombre = prop.Metadata.Name;
                            if (CamposExcluidos.Contains(nombre)) continue;

                            var valorAnterior = enBase != null ? enBase[nombre] : prop.OriginalValue;
                            if (!Equals(valorAnterior, prop.CurrentValue))
                            {
                                anteriores[nombre] = valorAnterior;
                                nuevos[nombre] = prop.CurrentValue;
                            }
                        }

                        if (nuevos.Count == 0) break; // no cambió nada relevante

                        _pendientes.Add(new Pendiente
                        {
                            Entrada = entrada,
                            Accion = AccionesAuditoria.Modificacion,
                            Entidad = nombreEntidad,
                            EntidadId = ObtenerClave(entrada),
                            Anteriores = JsonSerializer.Serialize(anteriores, Json),
                            Nuevos = JsonSerializer.Serialize(nuevos, Json)
                        });
                        break;
                    }

                    case EntityState.Deleted:
                        _pendientes.Add(new Pendiente
                        {
                            Entrada = entrada,
                            Accion = AccionesAuditoria.Baja,
                            Entidad = nombreEntidad,
                            EntidadId = ObtenerClave(entrada),
                            Anteriores = Serializar(entrada, original: true)
                        });
                        break;
                }
            }
        }

        private List<Auditoria> ArmarRegistros()
        {
            var usuario = _http.HttpContext?.User?.Identity?.Name ?? "Sistema";
            var ip = _http.HttpContext?.Connection?.RemoteIpAddress?.ToString();
            var ahora = DateTime.Now;

            var registros = _pendientes.Select(p => new Auditoria
            {
                Fecha = ahora,
                Usuario = usuario,
                Accion = p.Accion,
                Entidad = p.Entidad,
                EntidadId = p.Accion == AccionesAuditoria.Alta ? ObtenerClave(p.Entrada) : p.EntidadId,
                ValoresAnteriores = p.Anteriores,
                ValoresNuevos = p.Accion == AccionesAuditoria.Alta ? Serializar(p.Entrada, original: false) : p.Nuevos,
                DireccionIp = ip
            }).ToList();

            _pendientes.Clear();
            return registros;
        }

        private static string Serializar(EntityEntry entrada, bool original)
        {
            var valores = entrada.Properties
                .Where(p => !CamposExcluidos.Contains(p.Metadata.Name))
                .ToDictionary(p => p.Metadata.Name, p => original ? p.OriginalValue : p.CurrentValue);
            return JsonSerializer.Serialize(valores, Json);
        }

        private static string? ObtenerClave(EntityEntry entrada)
        {
            var clave = entrada.Metadata.FindPrimaryKey();
            if (clave == null) return null;
            return string.Join("|", clave.Properties.Select(p => entrada.Property(p.Name).CurrentValue?.ToString()));
        }

        private static string NombreEntidad(Type tipo) => tipo switch
        {
            _ when tipo == typeof(IdentityRole) => "Grupo",
            _ when tipo == typeof(IdentityUserRole<string>) => "UsuarioGrupo",
            _ when tipo == typeof(IdentityRoleClaim<string>) => "GrupoPermiso",
            _ when tipo == typeof(ApplicationUser) => "Usuario",
            _ => tipo.Name
        };
    }
}
