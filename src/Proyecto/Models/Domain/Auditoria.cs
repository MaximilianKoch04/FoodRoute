using System.ComponentModel.DataAnnotations;

namespace Proyecto.Models.Domain
{
    /// <summary>
    /// Registro de auditoría (T06). Guarda la trazabilidad completa de los elementos críticos:
    /// quién hizo la acción, cuándo, sobre qué entidad, los valores originales y los nuevos.
    /// También registra los inicios y cierres de sesión (Entidad = "Sesion").
    /// </summary>
    public class Auditoria
    {
        [Key]
        public long Id { get; set; }

        public DateTime Fecha { get; set; } = DateTime.Now;

        [MaxLength(256)]
        public string Usuario { get; set; } = "Sistema";

        /// <summary>Alta, Modificacion, Baja, Login, Logout, LoginFallido, etc.</summary>
        [MaxLength(50)]
        public string Accion { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Entidad { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? EntidadId { get; set; }

        /// <summary>JSON con los valores antes del cambio (null en un alta).</summary>
        public string? ValoresAnteriores { get; set; }

        /// <summary>JSON con los valores después del cambio (null en una baja).</summary>
        public string? ValoresNuevos { get; set; }

        [MaxLength(500)]
        public string? Detalle { get; set; }

        [MaxLength(64)]
        public string? DireccionIp { get; set; }
    }

    public static class AccionesAuditoria
    {
        public const string Alta = "Alta";
        public const string Modificacion = "Modificacion";
        public const string Baja = "Baja";
        public const string Login = "Login";
        public const string LoginFallido = "LoginFallido";
        public const string Logout = "Logout";
        public const string Resguardo = "Resguardo";
        public const string Restauracion = "Restauracion";
        public const string EntidadSesion = "Sesion";
    }
}
