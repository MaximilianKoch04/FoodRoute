using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Strategies;

namespace Proyecto.Services
{
    public interface IInventarioService
    {
        /// <summary>Recalcula el estado (Disponible / Próximo a vencer / Vencido) de los lotes con stock.</summary>
        Task ActualizarEstadosLotesAsync();

        /// <summary>Stock vendible por producto: lotes no vencidos con stock (FEFO).</summary>
        Task<Dictionary<int, int>> ObtenerStockDisponibleAsync();

        /// <summary>Lotes de los que se puede descontar, ordenados First Expired First Out.</summary>
        Task<List<Lote>> LotesFefoAsync(int idProducto);

        /// <summary>Vuelve a calcular Producto.StockFisicoTotal sumando sus lotes.</summary>
        Task RecalcularStockAsync(IEnumerable<int> idsProducto);

        Task<Resultado> IngresarLoteAsync(Lote lote);
        Task<Resultado> RegistrarBajaAsync(int idLote, int cantidad, MotivoBaja motivo, string? observaciones, string usuario);
    }

    public class InventarioService : IInventarioService
    {
        private readonly DBContext _context;

        public InventarioService(DBContext context) => _context = context;

        private static readonly EstadoLote[] EstadosVendibles = { EstadoLote.Disponible, EstadoLote.ProximoAVencer };

        public async Task ActualizarEstadosLotesAsync()
        {
            var lotes = await _context.Lotes.Include(l => l.Producto)
                .Where(l => l.Estado != EstadoLote.Agotado && l.Estado != EstadoLote.Descartado && l.Estado != EstadoLote.EnInspeccion)
                .ToListAsync();

            foreach (var lote in lotes)
            {
                EvaluadorEstadoFactory.ActualizarEstado(lote); // Factory + Strategy
            }

            if (_context.ChangeTracker.HasChanges()) await _context.SaveChangesAsync();
        }

        public async Task<Dictionary<int, int>> ObtenerStockDisponibleAsync()
        {
            var hoy = DateTime.Today;
            return await _context.Lotes
                .Where(l => l.StockActualLote > 0 && EstadosVendibles.Contains(l.Estado) && l.FechaVencimiento >= hoy)
                .GroupBy(l => l.IdProducto)
                .Select(g => new { g.Key, Total = g.Sum(l => l.StockActualLote) })
                .ToDictionaryAsync(x => x.Key, x => x.Total);
        }

        public async Task<List<Lote>> LotesFefoAsync(int idProducto)
        {
            var hoy = DateTime.Today;
            return await _context.Lotes
                .Include(l => l.Producto)
                .Where(l => l.IdProducto == idProducto && l.StockActualLote > 0
                            && EstadosVendibles.Contains(l.Estado) && l.FechaVencimiento >= hoy)
                .OrderBy(l => l.FechaVencimiento).ThenBy(l => l.IdLote)
                .ToListAsync();
        }

        public async Task RecalcularStockAsync(IEnumerable<int> idsProducto)
        {
            var ids = idsProducto.Distinct().ToList();
            if (ids.Count == 0) return;

            // Se guardan antes los cambios pendientes de los lotes para que la suma sea correcta.
            if (_context.ChangeTracker.HasChanges()) await _context.SaveChangesAsync();

            var sumas = await _context.Lotes
                .Where(l => ids.Contains(l.IdProducto) && l.Estado != EstadoLote.Descartado)
                .GroupBy(l => l.IdProducto)
                .Select(g => new { g.Key, Total = g.Sum(l => l.StockActualLote) })
                .ToDictionaryAsync(x => x.Key, x => x.Total);

            var productos = await _context.Productos.Where(p => ids.Contains(p.IdProducto)).ToListAsync();
            foreach (var p in productos)
            {
                p.StockFisicoTotal = sumas.TryGetValue(p.IdProducto, out var t) ? t : 0;
            }
            await _context.SaveChangesAsync();
        }

        /// <summary>CUI-01: Registrar ingreso de mercadería (un lote).</summary>
        public async Task<Resultado> IngresarLoteAsync(Lote lote)
        {
            var producto = await _context.Productos.FindAsync(lote.IdProducto);
            if (producto == null)
                return Resultado.Error("A1: el producto no está catalogado. Solicite al Administrador que lo dé de alta.");

            if (lote.StockActualLote <= 0)
                return Resultado.Error("La cantidad recibida debe ser mayor a 0.");

            // A2: mercadería vencida o que vence hoy
            if (lote.FechaVencimiento.Date <= DateTime.Today)
                return Resultado.Error("A2: Mercadería caducada. Rechazar lote al proveedor (la fecha de vencimiento debe ser futura).");

            var codigo = lote.CodigoLote!.Trim();
            if (await _context.Lotes.AnyAsync(l => l.CodigoLote == codigo && l.IdProducto == lote.IdProducto))
                return Resultado.Error($"Ya existe un lote con el código {codigo} para {producto.Nombre}.");

            lote.CodigoLote = codigo;
            lote.FechaIngreso = DateTime.Now;
            lote.Producto = producto;
            lote.Estado = EstadoLote.Disponible;
            EvaluadorEstadoFactory.ActualizarEstado(lote);

            _context.Lotes.Add(lote);
            await _context.SaveChangesAsync();
            await RecalcularStockAsync(new[] { lote.IdProducto });

            return Resultado.Ok($"Lote {lote.CodigoLote} ingresado: {lote.StockActualLote} unidades de {producto.Nombre}.", lote.IdLote);
        }

        /// <summary>CUI-03: Dar de baja stock por merma (rotura, vencimiento, mala calidad...).</summary>
        public async Task<Resultado> RegistrarBajaAsync(int idLote, int cantidad, MotivoBaja motivo, string? observaciones, string usuario)
        {
            var lote = await _context.Lotes.Include(l => l.Producto).FirstOrDefaultAsync(l => l.IdLote == idLote);
            if (lote == null) return Resultado.Error("El lote no existe.");

            if (lote.StockActualLote <= 0) return Resultado.Error("El lote no tiene stock para dar de baja.");
            if (cantidad <= 0) return Resultado.Error("La cantidad a descontar debe ser mayor a 0.");
            if (!Enum.IsDefined(motivo)) return Resultado.Error("Debe seleccionar un motivo válido.");

            using var tx = await _context.Database.BeginTransactionAsync();

            // A1: no se puede descontar más de lo que hay
            if (!lote.DescontarStock(cantidad))
                return Resultado.Error($"Stock insuficiente para descuento: el lote tiene {lote.StockActualLote}.");

            if (lote.StockActualLote == 0 && motivo == MotivoBaja.Vencimiento)
                lote.Estado = EstadoLote.Descartado;

            _context.BajasPorMerma.Add(new BajaPorMerma
            {
                IdLote = lote.IdLote,
                CantidadDescontada = cantidad,
                Motivo = motivo,
                Observaciones = observaciones,
                FechaBaja = DateTime.Now,
                Usuario = usuario
            });

            await _context.SaveChangesAsync();
            await RecalcularStockAsync(new[] { lote.IdProducto });
            await tx.CommitAsync();

            return Resultado.Ok($"Se dieron de baja {cantidad} unidades del lote {lote.CodigoLote} ({motivo}).");
        }
    }
}
