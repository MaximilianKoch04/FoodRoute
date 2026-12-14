using Proyecto.Models.Domain;
using Proyecto.Models.Enums;
using Proyecto.Services;

namespace Proyecto.Repositories.Abstract
{
    public interface IPedidoService
    {
        // Listado general (con los datos del cliente), filtrable por estado y texto
        Task<IEnumerable<Pedido>> ObtenerTodosAsync(EstadoPedido? estado = null, string? busqueda = null, bool ocultarCancelados = false);

        // Pedido completo: cabecera + cliente + vendedor + líneas + productos + lotes asignados
        Task<Pedido?> ObtenerPorIdAsync(int id);

        // CUD-01: registra el pedido en estado PENDIENTE (no descuenta stock - RN-02)
        Task<Resultado> CrearAsync(int clienteId, MediosDePago formaPago, DateTime? fechaEntregaEstimada,
                                   string? observaciones, IEnumerable<ItemPedido> items, string? vendedorId);

        // CUD-02: modifica las líneas de un pedido PENDIENTE
        Task<Resultado> ModificarAsync(int id, MediosDePago formaPago, DateTime? fechaEntregaEstimada,
                                       string? observaciones, IEnumerable<ItemPedido> items);

        // PENDIENTE -> CONFIRMADO: descuenta el stock físico por FEFO (RN-02)
        Task<Resultado> ConfirmarAsync(int id);

        // CUD-04: transiciones logísticas (EN_PREPARACION, EN_REPARTO, ENTREGADO)
        Task<Resultado> ActualizarEstadoAsync(int id, EstadoPedido nuevoEstado, string? hojaDeRuta);

        // CUD-03: baja lógica (CANCELADO) devolviendo el stock si ya se había descontado
        Task<Resultado> CancelarAsync(int id, string motivo);
    }
}
