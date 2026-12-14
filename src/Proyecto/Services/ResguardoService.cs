using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;

namespace Proyecto.Services
{
    public class ResguardoInfo
    {
        public int BackupSetId { get; set; }
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; } = "";
        public long TamanioBytes { get; set; }
        public string Archivo { get; set; } = "";
        public string? Usuario { get; set; }
        public Guid BackupSetUuid { get; set; }
        public Guid? BaseDiferencial { get; set; }
    }

    public interface IResguardoService
    {
        bool Disponible { get; }
        string NombreBase { get; }
        Task<List<ResguardoInfo>> ListarAsync();
        Task<Resultado> GenerarAsync(bool diferencial);
        Task<Resultado> VerificarAsync(int backupSetId);
        Task<Resultado> RestaurarAsync(int backupSetId);
    }

    /// <summary>
    /// Resguardo y restauración (T07) usando los comandos nativos de SQL Server.
    /// Política: backup COMPLETO semanal + DIFERENCIAL diario. El historial se lee de msdb,
    /// por lo que también aparecen los backups hechos por la tarea programada (scripts/).
    /// </summary>
    public class ResguardoService : IResguardoService
    {
        private readonly DBContext _context;
        private readonly IConfiguration _config;
        private readonly IAuditoriaService _auditoria;
        private readonly IHttpContextAccessor _http;

        public ResguardoService(DBContext context, IConfiguration config, IAuditoriaService auditoria, IHttpContextAccessor http)
        {
            _context = context;
            _config = config;
            _auditoria = auditoria;
            _http = http;
        }

        public bool Disponible => _context.Database.IsSqlServer();

        public string NombreBase => new SqlConnectionStringBuilder(_context.Database.GetConnectionString()).InitialCatalog;

        private string Usuario => _http.HttpContext?.User?.Identity?.Name ?? "Sistema";

        private static string Q(string nombre) => "[" + nombre.Replace("]", "]]") + "]";

        private SqlConnection ConexionMaster()
        {
            var cs = new SqlConnectionStringBuilder(_context.Database.GetConnectionString()) { InitialCatalog = "master" };
            return new SqlConnection(cs.ConnectionString);
        }

        public async Task<List<ResguardoInfo>> ListarAsync()
        {
            var lista = new List<ResguardoInfo>();
            if (!Disponible) return lista;

            await using var cn = ConexionMaster();
            await cn.OpenAsync();
            await using var cmd = new SqlCommand(@"
                SELECT TOP 100 bs.backup_set_id, bs.backup_finish_date, bs.type, bs.backup_size,
                       bmf.physical_device_name, bs.user_name, bs.backup_set_uuid, bs.differential_base_guid
                FROM msdb.dbo.backupset bs
                JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                WHERE bs.database_name = @db AND bs.type IN ('D','I')
                ORDER BY bs.backup_finish_date DESC", cn);
            cmd.Parameters.AddWithValue("@db", NombreBase);

            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
            {
                lista.Add(new ResguardoInfo
                {
                    BackupSetId = rd.GetInt32(0),
                    Fecha = rd.GetDateTime(1),
                    Tipo = rd.GetString(2) == "D" ? "Completo" : "Diferencial",
                    TamanioBytes = rd.IsDBNull(3) ? 0 : Convert.ToInt64(rd.GetValue(3)),
                    Archivo = rd.GetString(4),
                    Usuario = rd.IsDBNull(5) ? null : rd.GetString(5),
                    BackupSetUuid = rd.GetGuid(6),
                    BaseDiferencial = rd.IsDBNull(7) ? null : rd.GetGuid(7)
                });
            }
            return lista;
        }

        public async Task<Resultado> GenerarAsync(bool diferencial)
        {
            if (!Disponible) return Resultado.Error("El resguardo sólo está disponible con SQL Server.");

            var lista = await ListarAsync();
            if (diferencial && !lista.Any(r => r.Tipo == "Completo"))
                return Resultado.Error("No existe un backup completo previo: el diferencial necesita uno como base.");

            var carpeta = await CarpetaDestinoAsync();
            var tipo = diferencial ? "DIF" : "FULL";
            var ruta = Path.Combine(carpeta, $"{NombreBase}_{tipo}_{DateTime.Now:yyyyMMdd_HHmmss}.bak");

            await using var cn = ConexionMaster();
            await cn.OpenAsync();

            var sql = $"BACKUP DATABASE {Q(NombreBase)} TO DISK = @ruta WITH INIT, CHECKSUM, NAME = @nombre"
                      + (diferencial ? ", DIFFERENTIAL" : "");
            await using (var cmd = new SqlCommand(sql, cn) { CommandTimeout = 600 })
            {
                cmd.Parameters.AddWithValue("@ruta", ruta);
                cmd.Parameters.AddWithValue("@nombre", $"FoodRoute {(diferencial ? "diferencial" : "completo")} - {Usuario}");
                await cmd.ExecuteNonQueryAsync();
            }

            // Verificación inmediata de que el archivo se puede restaurar
            await using (var verif = new SqlCommand("RESTORE VERIFYONLY FROM DISK = @ruta WITH CHECKSUM", cn) { CommandTimeout = 600 })
            {
                verif.Parameters.AddWithValue("@ruta", ruta);
                await verif.ExecuteNonQueryAsync();
            }

            await _auditoria.RegistrarEventoAsync(Usuario, "Resguardo", "BaseDeDatos", NombreBase,
                $"Backup {(diferencial ? "diferencial" : "completo")} generado y verificado: {ruta}");

            return Resultado.Ok($"Backup {(diferencial ? "diferencial" : "completo")} generado y verificado en {ruta}.");
        }

        public async Task<Resultado> VerificarAsync(int backupSetId)
        {
            var info = (await ListarAsync()).FirstOrDefault(r => r.BackupSetId == backupSetId);
            if (info == null) return Resultado.Error("No se encontró el resguardo.");

            try
            {
                await using var cn = ConexionMaster();
                await cn.OpenAsync();
                await using var cmd = new SqlCommand("RESTORE VERIFYONLY FROM DISK = @ruta WITH CHECKSUM", cn) { CommandTimeout = 600 };
                cmd.Parameters.AddWithValue("@ruta", info.Archivo);
                await cmd.ExecuteNonQueryAsync();
                return Resultado.Ok($"El archivo {Path.GetFileName(info.Archivo)} es válido y puede restaurarse.");
            }
            catch (SqlException ex)
            {
                return Resultado.Error($"El resguardo NO es válido: {ex.Message}");
            }
        }

        public async Task<Resultado> RestaurarAsync(int backupSetId)
        {
            var lista = await ListarAsync();
            var info = lista.FirstOrDefault(r => r.BackupSetId == backupSetId);
            if (info == null) return Resultado.Error("No se encontró el resguardo.");

            // Para un diferencial hay que restaurar primero el completo en el que se basa.
            ResguardoInfo? completo = null;
            if (info.Tipo == "Diferencial")
            {
                completo = lista.FirstOrDefault(r => r.Tipo == "Completo" && r.BackupSetUuid == info.BaseDiferencial);
                if (completo == null)
                    return Resultado.Error("No se encontró el backup completo base de este diferencial.");
            }

            var db = Q(NombreBase);
            var usuario = Usuario;

            await using (var cn = ConexionMaster())
            {
                await cn.OpenAsync();
                async Task Ejecutar(string sql, string? ruta = null)
                {
                    await using var cmd = new SqlCommand(sql, cn) { CommandTimeout = 1200 };
                    if (ruta != null) cmd.Parameters.AddWithValue("@ruta", ruta);
                    await cmd.ExecuteNonQueryAsync();
                }

                await Ejecutar($"ALTER DATABASE {db} SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
                try
                {
                    if (completo != null)
                    {
                        await Ejecutar($"RESTORE DATABASE {db} FROM DISK = @ruta WITH REPLACE, NORECOVERY", completo.Archivo);
                        await Ejecutar($"RESTORE DATABASE {db} FROM DISK = @ruta WITH RECOVERY", info.Archivo);
                    }
                    else
                    {
                        await Ejecutar($"RESTORE DATABASE {db} FROM DISK = @ruta WITH REPLACE, RECOVERY", info.Archivo);
                    }
                }
                finally
                {
                    await Ejecutar($"IF DATABASEPROPERTYEX(N'{NombreBase.Replace("'", "''")}', 'Status') = 'ONLINE' ALTER DATABASE {db} SET MULTI_USER");
                }
            }

            // Las conexiones abiertas antes de la restauración quedaron inválidas
            SqlConnection.ClearAllPools();

            await _auditoria.RegistrarEventoAsync(usuario, "Restauracion", "BaseDeDatos", NombreBase,
                $"Base restaurada desde {info.Tipo.ToLower()} del {info.Fecha:dd/MM/yyyy HH:mm} ({Path.GetFileName(info.Archivo)})");

            return Resultado.Ok($"Base restaurada al {info.Fecha:dd/MM/yyyy HH:mm}. Todos los usuarios deben volver a iniciar sesión.");
        }

        private async Task<string> CarpetaDestinoAsync()
        {
            var configurada = _config["Resguardo:Carpeta"];
            if (!string.IsNullOrWhiteSpace(configurada)) return configurada;

            // Carpeta de backups por defecto de la instancia (el servicio de SQL Server tiene permiso de escritura)
            await using var cn = ConexionMaster();
            await cn.OpenAsync();
            await using var cmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000))", cn);
            var valor = await cmd.ExecuteScalarAsync() as string;
            return string.IsNullOrWhiteSpace(valor) ? @"C:\FoodRouteBackups" : valor;
        }
    }
}
