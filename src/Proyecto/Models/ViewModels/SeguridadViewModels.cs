using System.ComponentModel.DataAnnotations;

namespace Proyecto.Models.ViewModels
{
    public class UsuarioListadoVM
    {
        public string Id { get; set; } = "";
        public string? NombreCompleto { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public List<string> Grupos { get; set; } = new();
        public bool Habilitado { get; set; }
        public bool BloqueadoTemporal { get; set; }
    }

    public class UsuarioFormVM
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio")]
        [Display(Name = "Nombre completo")]
        public string? NombreCompleto { get; set; }

        [Required(ErrorMessage = "El nombre de usuario es obligatorio")]
        [RegularExpression(@"^[a-zA-Z0-9._@-]+$", ErrorMessage = "Sólo letras, números y . _ @ -")]
        [Display(Name = "Usuario")]
        public string? UserName { get; set; }

        [Required(ErrorMessage = "El email es obligatorio")]
        [EmailAddress(ErrorMessage = "Email inválido")]
        public string? Email { get; set; }

        // Sólo en el alta
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña inicial")]
        public string? Password { get; set; }

        public bool Habilitado { get; set; } = true;

        /// <summary>Ids de los grupos (roles) asignados. Un usuario puede tener uno o varios.</summary>
        public List<string> GruposSeleccionados { get; set; } = new();
    }

    public class GrupoListadoVM
    {
        public string Id { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int CantidadUsuarios { get; set; }
        public int CantidadPermisos { get; set; }
        public bool Protegido { get; set; }
    }

    public class GrupoFormVM
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "El nombre del grupo es obligatorio")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Entre 3 y 50 caracteres")]
        public string? Nombre { get; set; }

        public List<string> PermisosSeleccionados { get; set; } = new();
        public bool Protegido { get; set; }
    }

    public class CambiarClaveVM
    {
        [Required(ErrorMessage = "Ingrese su contraseña actual")]
        [DataType(DataType.Password)]
        public string? ClaveActual { get; set; }

        [Required(ErrorMessage = "Ingrese la nueva contraseña")]
        [DataType(DataType.Password)]
        public string? ClaveNueva { get; set; }

        [Required(ErrorMessage = "Repita la nueva contraseña")]
        [DataType(DataType.Password)]
        [Compare(nameof(ClaveNueva), ErrorMessage = "Las contraseñas no coinciden")]
        public string? ConfirmarClave { get; set; }
    }

    public class RecuperarClaveVM
    {
        [Required(ErrorMessage = "Ingrese su email")]
        [EmailAddress(ErrorMessage = "Email inválido")]
        public string? Email { get; set; }
    }

    public class RestablecerClaveVM
    {
        [Required] public string? Email { get; set; }
        [Required] public string? Token { get; set; }

        [Required(ErrorMessage = "Ingrese la nueva contraseña")]
        [DataType(DataType.Password)]
        public string? ClaveNueva { get; set; }

        [Required(ErrorMessage = "Repita la nueva contraseña")]
        [DataType(DataType.Password)]
        [Compare(nameof(ClaveNueva), ErrorMessage = "Las contraseñas no coinciden")]
        public string? ConfirmarClave { get; set; }
    }
}
