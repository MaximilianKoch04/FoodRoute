using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;

namespace Proyecto.Tests
{
    /// <summary>
    /// T09 - Prueba de CAJA BLANCA (camino básico) sobre Lote.DescontarStock.
    /// V(G) = 3  =>  3 rutas linealmente independientes:
    ///   Ruta 1: 1 -> 2 -> 6        (cantidad > stock: no descuenta)
    ///   Ruta 2: 1 -> 3 -> 5 -> 6   (descuenta y queda stock)
    ///   Ruta 3: 1 -> 3 -> 4 -> 5 -> 6 (descuenta todo: estado Agotado)
    /// </summary>
    public class LoteTests
    {
        private static Lote NuevoLote(int stock) => new()
        {
            CodigoLote = "TEST",
            StockActualLote = stock,
            Estado = EstadoLote.Disponible,
            FechaVencimiento = DateTime.Today.AddDays(10)
        };

        [Fact]
        public void Ruta1_CantidadMayorAlStock_NoDescuentaYDevuelveFalse()
        {
            var lote = NuevoLote(10);
            var ok = lote.DescontarStock(11);
            Assert.False(ok);
            Assert.Equal(10, lote.StockActualLote);
            Assert.Equal(EstadoLote.Disponible, lote.Estado);
        }

        [Fact]
        public void Ruta2_DescuentoParcial_QuedaStockYSigueDisponible()
        {
            var lote = NuevoLote(10);
            var ok = lote.DescontarStock(4);
            Assert.True(ok);
            Assert.Equal(6, lote.StockActualLote);
            Assert.Equal(EstadoLote.Disponible, lote.Estado);
        }

        [Fact]
        public void Ruta3_DescuentoExacto_QuedaEnCeroYAgotado()
        {
            var lote = NuevoLote(10);
            var ok = lote.DescontarStock(10);
            Assert.True(ok);
            Assert.Equal(0, lote.StockActualLote);
            Assert.Equal(EstadoLote.Agotado, lote.Estado);
        }

        [Fact]
        public void ReponerStock_LoteAgotado_VuelveADisponible()
        {
            var lote = NuevoLote(5);
            lote.DescontarStock(5);
            lote.ReponerStock(3);
            Assert.Equal(3, lote.StockActualLote);
            Assert.Equal(EstadoLote.Disponible, lote.Estado);
        }
    }
}
