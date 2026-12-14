using Proyecto.Models.Enums;

namespace Proyecto.Services
{
    /// <summary>
    /// Máquina de estados del ciclo de vida del pedido (diagrama de transición de estados).
    ///
    ///  PENDIENTE ──► CONFIRMADO ──► EN_PREPARACION ──► EN_REPARTO ──► ENTREGADO
    ///      │              │                │
    ///      └──────────────┴────────────────┴──► CANCELADO
    /// </summary>
    public static class MaquinaEstadosPedido
    {
        private static readonly Dictionary<EstadoPedido, EstadoPedido[]> Transiciones = new()
        {
            [EstadoPedido.PENDIENTE] = new[] { EstadoPedido.CONFIRMADO, EstadoPedido.CANCELADO },
            [EstadoPedido.CONFIRMADO] = new[] { EstadoPedido.EN_PREPARACION, EstadoPedido.CANCELADO },
            [EstadoPedido.EN_PREPARACION] = new[] { EstadoPedido.EN_REPARTO, EstadoPedido.CANCELADO },
            [EstadoPedido.EN_REPARTO] = new[] { EstadoPedido.ENTREGADO },
            [EstadoPedido.ENTREGADO] = Array.Empty<EstadoPedido>(),
            [EstadoPedido.CANCELADO] = Array.Empty<EstadoPedido>(),
        };

        public static bool PuedeTransicionar(EstadoPedido desde, EstadoPedido hacia) =>
            Transiciones.TryGetValue(desde, out var destinos) && destinos.Contains(hacia);

        public static IReadOnlyList<EstadoPedido> SiguientesEstados(EstadoPedido actual) =>
            Transiciones.TryGetValue(actual, out var destinos) ? destinos : Array.Empty<EstadoPedido>();

        /// <summary>Estados logísticos que maneja el Encargado de Depósito (excluye confirmar y cancelar).</summary>
        public static IEnumerable<EstadoPedido> SiguientesEstadosLogisticos(EstadoPedido actual) =>
            SiguientesEstados(actual).Where(e => e is EstadoPedido.EN_PREPARACION or EstadoPedido.EN_REPARTO or EstadoPedido.ENTREGADO);

        /// <summary>CUD-02: sólo se modifican pedidos PENDIENTES.</summary>
        public static bool PuedeModificarse(EstadoPedido estado) => estado == EstadoPedido.PENDIENTE;

        /// <summary>CUD-03: se puede cancelar mientras no haya salido a reparto.</summary>
        public static bool PuedeCancelarse(EstadoPedido estado) => PuedeTransicionar(estado, EstadoPedido.CANCELADO);

        /// <summary>RN-02: en estos estados el stock ya fue descontado del depósito.</summary>
        public static bool StockDescontado(EstadoPedido estado) =>
            estado is EstadoPedido.CONFIRMADO or EstadoPedido.EN_PREPARACION or EstadoPedido.EN_REPARTO or EstadoPedido.ENTREGADO;
    }
}
