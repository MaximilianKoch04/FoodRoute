using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Models.Enums;
using Proyecto.Models.ViewModels;

namespace Proyecto.Services
{
    /// <summary>
    /// Reportes / indicadores (A02 y RF06). Cruza pedidos, líneas, lotes y mermas para
    /// generar información que asiste a la gerencia en la toma de decisiones.
    /// </summary>
    public interface IReporteService
    {
        Task<List<ProductoVendidoVM>> ProductosMasVendidosAsync(DateTime desde, DateTime hasta, int top = 10);
        Task<List<PedidosMesVM>> PedidosPorMesAsync(int anio);
        Task<List<MermaMotivoVM>> MermasPorMotivoAsync(DateTime desde, DateTime hasta);
        Task<List<ProductoCriticoVM>> ProductosCriticosAsync();
    }

    public class ReporteService : IReporteService
    {
        private static readonly EstadoPedido[] EstadosVendidos =
            { EstadoPedido.CONFIRMADO, EstadoPedido.EN_PREPARACION, EstadoPedido.EN_REPARTO, EstadoPedido.ENTREGADO };

        private readonly DBContext _context;
        public ReporteService(DBContext context) => _context = context;

        public async Task<List<ProductoVendidoVM>> ProductosMasVendidosAsync(DateTime desde, DateTime hasta, int top = 10)
        {
            var hastaExcl = hasta.Date.AddDays(1);
            var lineas = await _context.LineasDePedido.AsNoTracking()
                .Where(l => EstadosVendidos.Contains(l.Pedido!.EstadoActual)
                            && l.Pedido.FechaEmision >= desde.Date && l.Pedido.FechaEmision < hastaExcl)
                .Select(l => new { Producto = l.Producto!.Nombre, l.CantidadSolicitada, l.SubtotalLinea })
                .ToListAsync();

            return lineas.GroupBy(l => l.Producto ?? "(sin nombre)")
                .Select(g => new ProductoVendidoVM
                {
                    Producto = g.Key,
                    Cantidad = g.Sum(x => x.CantidadSolicitada),
                    Importe = g.Sum(x => x.SubtotalLinea)
                })
                .OrderByDescending(x => x.Cantidad).ThenByDescending(x => x.Importe)
                .Take(top)
                .ToList();
        }

        public async Task<List<PedidosMesVM>> PedidosPorMesAsync(int anio)
        {
            var pedidos = await _context.Pedidos.AsNoTracking()
                .Where(p => p.FechaEmision.Year == anio)
                .Select(p => new { p.FechaEmision.Month, p.EstadoActual, p.TotalFinal })
                .ToListAsync();

            var cultura = new CultureInfo("es-AR");
            return Enumerable.Range(1, 12).Select(mes =>
            {
                var delMes = pedidos.Where(p => p.Month == mes).ToList();
                return new PedidosMesVM
                {
                    Mes = mes,
                    NombreMes = cultura.TextInfo.ToTitleCase(cultura.DateTimeFormat.GetAbbreviatedMonthName(mes)),
                    Registrados = delMes.Count,
                    Entregados = delMes.Count(p => p.EstadoActual == EstadoPedido.ENTREGADO),
                    Cancelados = delMes.Count(p => p.EstadoActual == EstadoPedido.CANCELADO),
                    Facturado = delMes.Where(p => EstadosVendidos.Contains(p.EstadoActual)).Sum(p => p.TotalFinal)
                };
            }).ToList();
        }

        public async Task<List<MermaMotivoVM>> MermasPorMotivoAsync(DateTime desde, DateTime hasta)
        {
            var hastaExcl = hasta.Date.AddDays(1);
            var bajas = await _context.BajasPorMerma.AsNoTracking()
                .Where(b => b.FechaBaja >= desde.Date && b.FechaBaja < hastaExcl)
                .Select(b => new { b.Motivo, b.CantidadDescontada, Precio = b.Lote!.Producto.PrecioBase })
                .ToListAsync();

            return bajas.GroupBy(b => b.Motivo)
                .Select(g => new MermaMotivoVM
                {
                    Motivo = NombreMotivo(g.Key),
                    Cantidad = g.Sum(x => x.CantidadDescontada),
                    ValorPerdido = g.Sum(x => x.CantidadDescontada * x.Precio)
                })
                .OrderByDescending(m => m.ValorPerdido)
                .ToList();
        }

        public async Task<List<ProductoCriticoVM>> ProductosCriticosAsync()
        {
            var hoy = DateTime.Today;
            var productos = await _context.Productos.AsNoTracking()
                .Select(p => new
                {
                    p.Nombre, p.StockFisicoTotal, p.StockMinimo,
                    Lotes = p.Lotes.Where(l => l.StockActualLote > 0 && l.FechaVencimiento >= hoy)
                                   .Select(l => new { l.FechaVencimiento, l.Estado }).ToList()
                })
                .ToListAsync();

            return productos.Select(p => new ProductoCriticoVM
                {
                    Producto = p.Nombre ?? "",
                    Stock = p.StockFisicoTotal,
                    StockMinimo = p.StockMinimo,
                    LotesPorVencer = p.Lotes.Count(l => l.Estado == EstadoLote.ProximoAVencer),
                    ProximoVencimiento = p.Lotes.OrderBy(l => l.FechaVencimiento).Select(l => (DateTime?)l.FechaVencimiento).FirstOrDefault()
                })
                .Where(p => p.Stock <= p.StockMinimo || p.LotesPorVencer > 0)
                .OrderBy(p => p.Stock - p.StockMinimo)
                .ToList();
        }

        public static string NombreMotivo(MotivoBaja motivo) => motivo switch
        {
            MotivoBaja.RoturaTraslado => "Rotura en traslado",
            MotivoBaja.Vencimiento => "Vencimiento",
            MotivoBaja.MalaCalidadOrigen => "Mala calidad de origen",
            MotivoBaja.Extravio => "Extravío",
            _ => motivo.ToString()
        };
    }
}
