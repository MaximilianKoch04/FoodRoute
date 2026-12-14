using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Strategies;

namespace Proyecto.Tests
{
    /// <summary>
    /// T09 - Prueba de CAJA NEGRA con ANÁLISIS DE VALORES LÍMITE sobre las estrategias de caducidad.
    /// Clases: vencido (días &lt; 0) | por vencer (0..N) | disponible (&gt; N). Se prueban los bordes.
    /// </summary>
    public class EstrategiasTests
    {
        private static readonly DateTime Hoy = new(2026, 6, 15);

        [Theory]
        [InlineData(-1, EstadoLote.Vencido)]
        [InlineData(0, EstadoLote.ProximoAVencer)]
        [InlineData(3, EstadoLote.ProximoAVencer)]
        [InlineData(4, EstadoLote.Disponible)]
        public void Frescos_ValoresLimite(int dias, EstadoLote esperado)
        {
            var estado = new EstadoFrescosStrategy().EvaluarEstado(Hoy.AddDays(dias), Hoy);
            Assert.Equal(esperado, estado);
        }

        [Theory]
        [InlineData(-1, EstadoLote.Vencido)]
        [InlineData(0, EstadoLote.ProximoAVencer)]
        [InlineData(15, EstadoLote.ProximoAVencer)]
        [InlineData(16, EstadoLote.Disponible)]
        public void NoRefrigerados_ValoresLimite(int dias, EstadoLote esperado)
        {
            var estado = new EstadoCongeladosStrategy().EvaluarEstado(Hoy.AddDays(dias), Hoy);
            Assert.Equal(esperado, estado);
        }

        [Fact]
        public void Factory_EligeLaEstrategiaSegunElProducto()
        {
            Assert.IsType<EstadoFrescosStrategy>(EvaluadorEstadoFactory.CrearPara(new Producto { RequiereFrio = true }));
            Assert.IsType<EstadoCongeladosStrategy>(EvaluadorEstadoFactory.CrearPara(new Producto { RequiereFrio = false }));
        }

        [Fact]
        public void Factory_NoCambiaLotesAgotadosNiDescartados()
        {
            var producto = new Producto { RequiereFrio = true };
            var agotado = new Lote { Producto = producto, Estado = EstadoLote.Agotado, StockActualLote = 0, FechaVencimiento = Hoy.AddDays(-5) };
            var descartado = new Lote { Producto = producto, Estado = EstadoLote.Descartado, StockActualLote = 0, FechaVencimiento = Hoy.AddDays(-5) };
            EvaluadorEstadoFactory.ActualizarEstado(agotado, Hoy);
            EvaluadorEstadoFactory.ActualizarEstado(descartado, Hoy);
            Assert.Equal(EstadoLote.Agotado, agotado.Estado);
            Assert.Equal(EstadoLote.Descartado, descartado.Estado);
        }
    }
}
