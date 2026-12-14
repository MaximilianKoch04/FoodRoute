using Proyecto.Models.Domain;
using Proyecto.Models.Enums;

namespace Proyecto.Services
{
    /// <summary>Una línea tal como la carga el vendedor (producto + cantidad).</summary>
    public record ItemPedido(int IdProducto, int Cantidad);

    /// <summary>
    /// Reglas de negocio del registro de pedidos, sin dependencias de base de datos
    /// (se puede probar con pruebas unitarias de caja negra).
    /// </summary>
    public static class ValidadorPedido
    {
        public const int CantidadMaximaPorLinea = 100000;

        /// <param name="cliente">Cliente seleccionado (null si no existe).</param>
        /// <param name="items">Líneas cargadas.</param>
        /// <param name="productos">Productos del catálogo por Id (para precio y nombre).</param>
        /// <param name="stockDisponible">Stock vendible por Id de producto (lotes no vencidos).</param>
        public static List<string> Validar(Cliente? cliente,
                                           IReadOnlyCollection<ItemPedido> items,
                                           IReadOnlyDictionary<int, Producto> productos,
                                           IReadOnlyDictionary<int, int> stockDisponible)
        {
            var errores = new List<string>();

            // Precondición CUD-01 / RN-03: cliente existente y ACTIVO
            if (cliente == null)
                errores.Add("Debe seleccionar un cliente existente.");
            else if (cliente.EstadoCuenta == EstadoCliente.DEUDOR)
                errores.Add($"RN-03: el cliente {cliente.RazonSocial} es DEUDOR. Debe regularizar su deuda en cobranzas antes de registrar pedidos.");
            else if (cliente.EstadoCuenta == EstadoCliente.INACTIVO)
                errores.Add($"RN-03: el cliente {cliente.RazonSocial} está INACTIVO.");

            // RN-01: al menos una línea
            if (items.Count == 0)
            {
                errores.Add("RN-01: el pedido debe contener al menos una línea de detalle.");
                return errores;
            }

            decimal total = 0;
            foreach (var item in items)
            {
                if (!productos.TryGetValue(item.IdProducto, out var producto))
                {
                    errores.Add($"El producto #{item.IdProducto} no existe en el catálogo.");
                    continue;
                }

                if (item.Cantidad <= 0)
                {
                    errores.Add($"La cantidad de {producto.Nombre} debe ser mayor a 0.");
                    continue;
                }

                if (item.Cantidad > CantidadMaximaPorLinea)
                {
                    errores.Add($"La cantidad de {producto.Nombre} supera el máximo permitido por línea ({CantidadMaximaPorLinea}).");
                    continue;
                }

                // Validar Stock Físico (CU incluido): no se puede pedir más de lo disponible
                var disponible = stockDisponible.TryGetValue(item.IdProducto, out var s) ? s : 0;
                if (item.Cantidad > disponible)
                    errores.Add($"Stock insuficiente de {producto.Nombre}: pidió {item.Cantidad}, máximo disponible {disponible}.");

                total += item.Cantidad * producto.PrecioBase;
            }

            // RN-01: importe total mayor a $0
            if (errores.Count == 0 && total <= 0)
                errores.Add("RN-01: el importe total del pedido no puede ser $0,00.");

            return errores;
        }

        /// <summary>Une líneas repetidas del mismo producto sumando sus cantidades.</summary>
        public static List<ItemPedido> Agrupar(IEnumerable<ItemPedido> items) =>
            items.Where(i => i.IdProducto > 0)
                 .GroupBy(i => i.IdProducto)
                 .Select(g => new ItemPedido(g.Key, g.Sum(i => i.Cantidad)))
                 .ToList();
    }
}
