using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Models.Enums;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly DBContext _context;
        private readonly IInventarioService _inventario;

        public HomeController(DBContext context, IInventarioService inventario)
        {
            _context = context;
            _inventario = inventario;
        }

        /// <summary>Tablero principal: indicadores de inventario (FEFO) y de pedidos.</summary>
        public async Task<IActionResult> Index()
        {
            // 1) Factory + Strategy: se recalcula el estado de cada lote según su fecha de vencimiento
            await _inventario.ActualizarEstadosLotesAsync();

            // 2) Recién después se calculan los indicadores (antes se calculaban con el estado viejo)
            var lotes = await _context.Lotes.Include(l => l.Producto).AsNoTracking()
                .Where(l => l.StockActualLote > 0)
                .OrderBy(l => l.FechaVencimiento)
                .ToListAsync();

            var hoy = DateTime.Today;
            ViewBag.StockTotal = lotes.Where(l => l.Estado != EstadoLote.Vencido).Sum(l => l.StockActualLote);
            ViewBag.ProximosAVencer = lotes.Count(l => l.Estado == EstadoLote.ProximoAVencer);
            ViewBag.LotesVencidos = lotes.Count(l => l.Estado == EstadoLote.Vencido);
            ViewBag.IngresosHoy = await _context.Lotes.CountAsync(l => l.FechaIngreso >= hoy);
            ViewBag.PedidosPendientes = await _context.Pedidos.CountAsync(p => p.EstadoActual == EstadoPedido.PENDIENTE);
            ViewBag.PedidosParaPreparar = await _context.Pedidos.CountAsync(p => p.EstadoActual == EstadoPedido.CONFIRMADO || p.EstadoActual == EstadoPedido.EN_PREPARACION);
            ViewBag.PedidosEnReparto = await _context.Pedidos.CountAsync(p => p.EstadoActual == EstadoPedido.EN_REPARTO);

            var productos = await _context.Productos.AsNoTracking().ToListAsync();
            ViewBag.BajoStock = productos.Count(p => p.StockFisicoTotal <= p.StockMinimo);

            return View(lotes);
        }

        [AllowAnonymous]
        public IActionResult Error() => View();
    }
}
