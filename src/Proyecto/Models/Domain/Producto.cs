using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;

namespace Proyecto.Models.Domain
{
    public class Producto
    {
        [Key]
        [Required]
        public int IdProducto {get;set;}
        [Required(ErrorMessage = "El nombre es obligatorio")]
        [MaxLength(100)]
        public string? Nombre {get;set;}

        [MaxLength(60)]
        public string? Categoria { get; set; }

        [Range(0.01, 99999999, ErrorMessage = "El precio debe ser mayor a 0")]
        public decimal PrecioBase { get; set; }

        // Se calcula siempre a partir de los lotes (no se edita a mano)
        public int StockFisicoTotal { get; set; }

        [Range(0, 1000000, ErrorMessage = "El stock mínimo no puede ser negativo")]
        public int StockMinimo { get; set; } = 10;

        public bool RequiereFrio { get; set; }


        public ICollection<Lote> Lotes { get; set; } = new List<Lote>();
    }
}