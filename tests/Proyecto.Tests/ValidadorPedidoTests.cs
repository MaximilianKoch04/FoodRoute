using Proyecto.Models.Domain;
using Proyecto.Models.Enums;
using Proyecto.Services;

namespace Proyecto.Tests
{
    /// <summary>
    /// T09 - Prueba de CAJA NEGRA (partición equivalente + valores límite) de las reglas de negocio
    /// del registro de pedidos: RN-01 (transacción mínima), RN-03 (bloqueo de deudores) y validación de stock.
    /// </summary>
    public class ValidadorPedidoTests
    {
        private static readonly Cliente Activo = new() { Idcliente = 1, RazonSocial = "Activo", EstadoCuenta = EstadoCliente.ACTIVO };
        private static readonly Producto Tomate = new() { IdProducto = 10, Nombre = "Tomate", PrecioBase = 80m };
        private static readonly Dictionary<int, Producto> Productos = new() { [10] = Tomate };
        private static readonly Dictionary<int, int> Stock = new() { [10] = 50 };

        private static List<string> Validar(Cliente? c, params ItemPedido[] items) =>
            ValidadorPedido.Validar(c, items, Productos, Stock);

        [Fact]
        public void PedidoValido_SinErrores() => Assert.Empty(Validar(Activo, new ItemPedido(10, 5)));

        // --- Clases de equivalencia del cliente ---
        [Fact] public void ClienteInexistente_Error() => Assert.NotEmpty(Validar(null, new ItemPedido(10, 1)));

        [Theory]
        [InlineData(EstadoCliente.DEUDOR)]
        [InlineData(EstadoCliente.INACTIVO)]
        public void RN03_ClienteBloqueado_Error(EstadoCliente estado)
        {
            var c = new Cliente { RazonSocial = "X", EstadoCuenta = estado };
            var errores = Validar(c, new ItemPedido(10, 1));
            Assert.Contains(errores, e => e.StartsWith("RN-03"));
        }

        // --- RN-01: sin líneas ---
        [Fact]
        public void RN01_SinLineas_Error() => Assert.Contains(Validar(Activo), e => e.StartsWith("RN-01"));

        // --- RN-01: total $0 (producto con precio 0) ---
        [Fact]
        public void RN01_TotalCero_Error()
        {
            var gratis = new Producto { IdProducto = 20, Nombre = "Gratis", PrecioBase = 0m };
            var errores = ValidadorPedido.Validar(Activo, new[] { new ItemPedido(20, 1) },
                new Dictionary<int, Producto> { [20] = gratis }, new Dictionary<int, int> { [20] = 10 });
            Assert.Contains(errores, e => e.Contains("$0"));
        }

        // --- Valores límite de la cantidad (stock disponible = 50) ---
        [Theory]
        [InlineData(-1, false)]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(49, true)]
        [InlineData(50, true)]
        [InlineData(51, false)]
        public void Cantidad_ValoresLimite(int cantidad, bool valido)
        {
            var errores = Validar(Activo, new ItemPedido(10, cantidad));
            Assert.Equal(valido, errores.Count == 0);
        }

        [Fact]
        public void ProductoInexistente_Error() => Assert.NotEmpty(Validar(Activo, new ItemPedido(999, 1)));

        [Fact]
        public void Agrupar_SumaLineasRepetidas()
        {
            var r = ValidadorPedido.Agrupar(new[] { new ItemPedido(10, 2), new ItemPedido(10, 3), new ItemPedido(0, 9) });
            var unica = Assert.Single(r);
            Assert.Equal(5, unica.Cantidad);
        }
    }
}
