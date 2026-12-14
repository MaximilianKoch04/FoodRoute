using System.ComponentModel.DataAnnotations;
using Proyecto.Models.Enums;

namespace Proyecto.Models.ViewModels
{
    public class LineaPedidoVM
    {
        public int IdProducto { get; set; }
        public int Cantidad { get; set; }
    }

    public class PedidoFormVM
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Debe seleccionar un cliente")]
        [Display(Name = "Cliente")]
        public int ClienteId { get; set; }

        [Display(Name = "Forma de pago")]
        public MediosDePago FormaPago { get; set; } = MediosDePago.EFECTIVO;

        [DataType(DataType.Date)]
        [Display(Name = "Entrega estimada")]
        public DateTime? FechaEntregaEstimada { get; set; }

        [MaxLength(500)]
        public string? Observaciones { get; set; }

        public List<LineaPedidoVM> Lineas { get; set; } = new();
    }

    /// <summary>Datos que necesita el armado de pedido en el navegador (precio y stock disponible).</summary>
    public class ProductoParaPedidoVM
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public decimal Precio { get; set; }
        public int Disponible { get; set; }
    }

    public class BajaMermaVM
    {
        public int IdLote { get; set; }
        public string? CodigoLote { get; set; }
        public string? Producto { get; set; }
        public int StockActual { get; set; }

        [Range(1, 1000000, ErrorMessage = "La cantidad debe ser mayor a 0")]
        public int Cantidad { get; set; }

        [Required(ErrorMessage = "El motivo es obligatorio")]
        public Proyecto.Models.Emuns.MotivoBaja? Motivo { get; set; }

        [MaxLength(300)]
        public string? Observaciones { get; set; }
    }
}
