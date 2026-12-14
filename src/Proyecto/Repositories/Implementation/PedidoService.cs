using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Enums;
using Proyecto.Repositories.Abstract;
using Proyecto.Services;

namespace Proyecto.Repositories.Implementation
{
    /// <summary>
    /// Núcleo transaccional del sistema (RF01 - Gestión del Ciclo de Vida del Pedido).
    /// Toda operación que toca cabecera, detalle y stock se hace dentro de una transacción
    /// para que se registre de forma atómica.
    /// </summary>
    public class PedidoService : IPedidoService
    {
        private readonly DBContext _context;
        private readonly IInventarioService _inventario;

        public PedidoService(DBContext context, IInventarioService inventario)
        {
            _context = context;
            _inventario = inventario;
        }

        public async Task<IEnumerable<Pedido>> ObtenerTodosAsync(EstadoPedido? estado = null, string? busqueda = null, bool ocultarCancelados = false)
        {
            var q = _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Vendedor)
                .AsNoTracking()
                .AsQueryable();

            if (estado.HasValue) q = q.Where(p => p.EstadoActual == estado.Value);
            if (ocultarCancelados) q = q.Where(p => p.EstadoActual != EstadoPedido.CANCELADO);

            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var texto = busqueda.Trim();
                if (int.TryParse(texto, out var nro))
                    q = q.Where(p => p.Idpedido == nro || p.Cliente!.RazonSocial!.Contains(texto));
                else
                    q = q.Where(p => p.Cliente!.RazonSocial!.Contains(texto) || p.Cliente!.Cuit!.Contains(texto));
            }

            return await q.OrderByDescending(p => p.FechaEmision).ToListAsync();
        }

        public async Task<Pedido?> ObtenerPorIdAsync(int id)
        {
            return await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Vendedor)
                .Include(p => p.Lineas).ThenInclude(l => l.Producto)
                .Include(p => p.Lineas).ThenInclude(l => l.Asignaciones).ThenInclude(a => a.Lote)
                .FirstOrDefaultAsync(p => p.Idpedido == id);
        }

        // ------------------------------------------------------------------
        // CUD-01 Registrar nuevo pedido
        // ------------------------------------------------------------------
        public async Task<Resultado> CrearAsync(int clienteId, MediosDePago formaPago, DateTime? fechaEntregaEstimada,
                                                string? observaciones, IEnumerable<ItemPedido> items, string? vendedorId)
        {
            var lineas = ValidadorPedido.Agrupar(items);
            var cliente = await _context.Clientes.FindAsync(clienteId);

            var errores = await ValidarAsync(cliente, lineas, fechaEntregaEstimada);
            if (errores.Count > 0) return Resultado.Error(errores.ToArray());

            var productos = await ProductosAsync(lineas);

            var pedido = new Pedido
            {
                ClienteId = clienteId,
                VendedorId = vendedorId,
                FormaPago = formaPago,
                FechaEmision = DateTime.Now,
                FechaEntregaEstimada = fechaEntregaEstimada,
                Observaciones = observaciones?.Trim(),
                EstadoActual = EstadoPedido.PENDIENTE
            };
            CargarLineas(pedido, lineas, productos);

            using var tx = await _context.Database.BeginTransactionAsync();
            _context.Pedidos.Add(pedido);          // cabecera + detalle en un solo SaveChanges
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Resultado.Ok($"Pedido #{pedido.Idpedido} registrado en estado PENDIENTE por ${pedido.TotalFinal:N2}.", pedido.Idpedido);
        }

        // ------------------------------------------------------------------
        // CUD-02 Modificar pedido (sólo PENDIENTE)
        // ------------------------------------------------------------------
        public async Task<Resultado> ModificarAsync(int id, MediosDePago formaPago, DateTime? fechaEntregaEstimada,
                                                    string? observaciones, IEnumerable<ItemPedido> items)
        {
            var pedido = await _context.Pedidos.Include(p => p.Lineas).FirstOrDefaultAsync(p => p.Idpedido == id);
            if (pedido == null) return Resultado.Error("El pedido no existe.");

            if (!MaquinaEstadosPedido.PuedeModificarse(pedido.EstadoActual))
                return Resultado.Error("El pedido ya está en área de logística: sólo se pueden modificar pedidos PENDIENTES.");

            var lineas = ValidadorPedido.Agrupar(items);
            var cliente = await _context.Clientes.FindAsync(pedido.ClienteId);
            var errores = await ValidarAsync(cliente, lineas, fechaEntregaEstimada);
            if (errores.Count > 0) return Resultado.Error(errores.ToArray());

            var productos = await ProductosAsync(lineas);

            using var tx = await _context.Database.BeginTransactionAsync();

            // Se actualizan las líneas existentes, se agregan las nuevas y se borran las quitadas
            foreach (var linea in pedido.Lineas.ToList())
            {
                var item = lineas.FirstOrDefault(i => i.IdProducto == linea.IdProducto);
                if (item == null)
                {
                    _context.LineasDePedido.Remove(linea);
                    pedido.Lineas.Remove(linea);
                }
                else
                {
                    var precio = productos[item.IdProducto].PrecioBase;
                    linea.CantidadSolicitada = item.Cantidad;
                    linea.PrecioUnitarioHistorico = precio;
                    linea.SubtotalLinea = precio * item.Cantidad;
                }
            }

            foreach (var item in lineas.Where(i => pedido.Lineas.All(l => l.IdProducto != i.IdProducto)))
            {
                var precio = productos[item.IdProducto].PrecioBase;
                pedido.Lineas.Add(new LineaDePedido
                {
                    IdProducto = item.IdProducto,
                    CantidadSolicitada = item.Cantidad,
                    PrecioUnitarioHistorico = precio,
                    SubtotalLinea = precio * item.Cantidad
                });
            }

            pedido.FormaPago = formaPago;
            pedido.FechaEntregaEstimada = fechaEntregaEstimada;
            pedido.Observaciones = observaciones?.Trim();
            RecalcularTotales(pedido);

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Resultado.Ok($"Pedido #{pedido.Idpedido} actualizado. Nuevo total: ${pedido.TotalFinal:N2}.", pedido.Idpedido);
        }

        // ------------------------------------------------------------------
        // Confirmar: PENDIENTE -> CONFIRMADO. RN-02: recién acá se descuenta el stock (FEFO)
        // ------------------------------------------------------------------
        public async Task<Resultado> ConfirmarAsync(int id)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Cliente)
                .Include(p => p.Lineas).ThenInclude(l => l.Producto)
                .FirstOrDefaultAsync(p => p.Idpedido == id);
            if (pedido == null) return Resultado.Error("El pedido no existe.");

            if (!MaquinaEstadosPedido.PuedeTransicionar(pedido.EstadoActual, EstadoPedido.CONFIRMADO))
                return Resultado.Error($"No se puede confirmar un pedido en estado {pedido.EstadoActual}.");

            if (pedido.Cliente?.EstadoCuenta != EstadoCliente.ACTIVO)
                return Resultado.Error($"RN-03: el cliente está {pedido.Cliente?.EstadoCuenta}; no se puede confirmar el pedido.");

            await _inventario.ActualizarEstadosLotesAsync(); // no vender lotes que vencieron hoy

            using var tx = await _context.Database.BeginTransactionAsync();

            foreach (var linea in pedido.Lineas)
            {
                var pendiente = linea.CantidadSolicitada;
                var lotes = await _inventario.LotesFefoAsync(linea.IdProducto); // First Expired, First Out

                foreach (var lote in lotes)
                {
                    if (pendiente == 0) break;
                    var tomar = Math.Min(pendiente, lote.StockActualLote);
                    lote.DescontarStock(tomar);
                    linea.Asignaciones.Add(new AsignacionLote { IdLote = lote.IdLote, Cantidad = tomar });
                    pendiente -= tomar;
                }

                if (pendiente > 0)
                {
                    await tx.RollbackAsync();
                    _context.ChangeTracker.Clear();
                    return Resultado.Error($"Stock insuficiente de {linea.Producto?.Nombre}: faltan {pendiente} unidades para confirmar el pedido.");
                }
            }

            pedido.EstadoActual = EstadoPedido.CONFIRMADO;
            pedido.FechaConfirmacion = DateTime.Now;

            await _context.SaveChangesAsync();
            await _inventario.RecalcularStockAsync(pedido.Lineas.Select(l => l.IdProducto));
            await tx.CommitAsync();

            return Resultado.Ok($"Pedido #{pedido.Idpedido} CONFIRMADO. El stock fue descontado por FEFO y pasó al depósito.", pedido.Idpedido);
        }

        // ------------------------------------------------------------------
        // CUD-04 Actualizar estado logístico
        // ------------------------------------------------------------------
        public async Task<Resultado> ActualizarEstadoAsync(int id, EstadoPedido nuevoEstado, string? hojaDeRuta)
        {
            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null) return Resultado.Error("El pedido no existe.");

            if (nuevoEstado is EstadoPedido.CONFIRMADO) return await ConfirmarAsync(id);
            if (nuevoEstado is EstadoPedido.CANCELADO) return Resultado.Error("Para cancelar use la opción Cancelar indicando el motivo.");

            if (!MaquinaEstadosPedido.PuedeTransicionar(pedido.EstadoActual, nuevoEstado))
                return Resultado.Error($"Transición inválida: {pedido.EstadoActual} → {nuevoEstado}.");

            if (nuevoEstado == EstadoPedido.EN_REPARTO)
            {
                // RN-05: no sale a reparto sin documento de ruteo
                if (string.IsNullOrWhiteSpace(hojaDeRuta))
                    return Resultado.Error("RN-05: para pasar a EN_REPARTO debe ingresar el número de hoja de ruta.");
                pedido.HojaDeRuta = hojaDeRuta.Trim();
            }

            if (nuevoEstado == EstadoPedido.ENTREGADO) pedido.FechaEntregaReal = DateTime.Now;

            var anterior = pedido.EstadoActual;
            pedido.EstadoActual = nuevoEstado;
            await _context.SaveChangesAsync();

            return Resultado.Ok($"Pedido #{id}: {anterior} → {nuevoEstado}.", id);
        }

        // ------------------------------------------------------------------
        // CUD-03 Cancelar pedido (baja lógica)
        // ------------------------------------------------------------------
        public async Task<Resultado> CancelarAsync(int id, string motivo)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                return Resultado.Error("Debe indicar el motivo de la cancelación.");

            var pedido = await _context.Pedidos
                .Include(p => p.Lineas).ThenInclude(l => l.Asignaciones).ThenInclude(a => a.Lote)
                .FirstOrDefaultAsync(p => p.Idpedido == id);
            if (pedido == null) return Resultado.Error("El pedido no existe.");

            if (!MaquinaEstadosPedido.PuedeCancelarse(pedido.EstadoActual))
                return Resultado.Error($"El pedido está {pedido.EstadoActual}: no se puede cancelar, debe iniciarse un proceso de Devolución.");

            using var tx = await _context.Database.BeginTransactionAsync();

            // Si el stock ya se había descontado, se devuelve a los mismos lotes de los que salió
            if (MaquinaEstadosPedido.StockDescontado(pedido.EstadoActual))
            {
                foreach (var asignacion in pedido.Lineas.SelectMany(l => l.Asignaciones))
                {
                    asignacion.Lote?.ReponerStock(asignacion.Cantidad);
                }
            }

            pedido.EstadoActual = EstadoPedido.CANCELADO;
            pedido.MotivoCancelacion = motivo.Trim();

            await _context.SaveChangesAsync();
            await _inventario.RecalcularStockAsync(pedido.Lineas.Select(l => l.IdProducto));
            await tx.CommitAsync();

            return Resultado.Ok($"Pedido #{id} CANCELADO.", id);
        }

        // ------------------------------------------------------------------
        // Auxiliares
        // ------------------------------------------------------------------
        private async Task<List<string>> ValidarAsync(Cliente? cliente, List<ItemPedido> lineas, DateTime? fechaEntrega)
        {
            var productos = await ProductosAsync(lineas);
            var stock = await _inventario.ObtenerStockDisponibleAsync();
            var errores = ValidadorPedido.Validar(cliente, lineas, productos, stock);

            if (fechaEntrega.HasValue && fechaEntrega.Value.Date < DateTime.Today)
                errores.Add("La fecha de entrega estimada no puede ser anterior a hoy.");

            return errores;
        }

        private async Task<Dictionary<int, Producto>> ProductosAsync(List<ItemPedido> lineas)
        {
            var ids = lineas.Select(l => l.IdProducto).ToList();
            return await _context.Productos.Where(p => ids.Contains(p.IdProducto)).ToDictionaryAsync(p => p.IdProducto);
        }

        private static void CargarLineas(Pedido pedido, List<ItemPedido> lineas, Dictionary<int, Producto> productos)
        {
            foreach (var item in lineas)
            {
                // El precio se toma SIEMPRE de la base (nunca del formulario) y queda congelado como histórico
                var precio = productos[item.IdProducto].PrecioBase;
                pedido.Lineas.Add(new LineaDePedido
                {
                    IdProducto = item.IdProducto,
                    CantidadSolicitada = item.Cantidad,
                    PrecioUnitarioHistorico = precio,
                    SubtotalLinea = precio * item.Cantidad
                });
            }
            RecalcularTotales(pedido);
        }

        private static void RecalcularTotales(Pedido pedido)
        {
            pedido.SubtotalBruto = pedido.Lineas.Sum(l => l.SubtotalLinea);
            pedido.TotalFinal = pedido.SubtotalBruto;
        }
    }
}
