using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Proyecto.Models.Domain
{
    /// <summary>
    /// Qué cantidad de qué lote se usó para cubrir una línea de pedido (resultado del algoritmo FEFO).
    /// Permite la trazabilidad lote → pedido y devolver el stock exacto si el pedido se cancela.
    /// </summary>
    public class AsignacionLote
    {
        [Key]
        public int Id { get; set; }

        public int Cantidad { get; set; }

        public int LineaDePedidoId { get; set; }
        [ForeignKey(nameof(LineaDePedidoId))]
        public virtual LineaDePedido? LineaDePedido { get; set; }

        public int IdLote { get; set; }
        [ForeignKey(nameof(IdLote))]
        public virtual Lote? Lote { get; set; }
    }
}
