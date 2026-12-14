using Proyecto.Models.Enums;
using Proyecto.Services;

namespace Proyecto.Tests
{
    public class MaquinaEstadosTests
    {
        [Theory]
        [InlineData(EstadoPedido.PENDIENTE, EstadoPedido.CONFIRMADO, true)]
        [InlineData(EstadoPedido.CONFIRMADO, EstadoPedido.EN_PREPARACION, true)]
        [InlineData(EstadoPedido.EN_PREPARACION, EstadoPedido.EN_REPARTO, true)]
        [InlineData(EstadoPedido.EN_REPARTO, EstadoPedido.ENTREGADO, true)]
        [InlineData(EstadoPedido.PENDIENTE, EstadoPedido.ENTREGADO, false)]   // no se saltean pasos
        [InlineData(EstadoPedido.EN_REPARTO, EstadoPedido.CANCELADO, false)]  // CUD-03: requiere devolución
        [InlineData(EstadoPedido.ENTREGADO, EstadoPedido.PENDIENTE, false)]
        [InlineData(EstadoPedido.CANCELADO, EstadoPedido.CONFIRMADO, false)]
        public void Transiciones(EstadoPedido desde, EstadoPedido hacia, bool permitida) =>
            Assert.Equal(permitida, MaquinaEstadosPedido.PuedeTransicionar(desde, hacia));

        [Fact]
        public void SoloPendientesSeModifican()
        {
            Assert.True(MaquinaEstadosPedido.PuedeModificarse(EstadoPedido.PENDIENTE));
            Assert.False(MaquinaEstadosPedido.PuedeModificarse(EstadoPedido.CONFIRMADO));
        }
    }
}
