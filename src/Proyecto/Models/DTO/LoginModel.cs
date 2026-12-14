using System.ComponentModel.DataAnnotations;

namespace Proyecto.Models.DTO
{
    public class LoginModel
    {
        [Required(ErrorMessage = "Ingrese su usuario")]
        public string? Username { get; set; }

        [Required(ErrorMessage = "Ingrese su contraseña")]
        public string? Password { get; set; }

        public bool Recordarme { get; set; }
    }
}
