using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Models.Domain
{
    public class Proveedor
    {
        [Key]
        [Required]
        public int IdProveedor { get; set; }

        [Required(ErrorMessage = "El nombre de contacto es obligatorio")]
        public string? Nombre { get; set; }
        [Required(ErrorMessage = "La razón social es obligatoria")]
        public string? RazonSocial { get; set; }
        [Required(ErrorMessage = "El CUIT es obligatorio")]
        public string? Cuit { get; set; }
        public string? Telefono { get; set; }

        public ICollection<RemitoIngreso> Remitos {get;set;} = new List<RemitoIngreso>();
        }
    }

