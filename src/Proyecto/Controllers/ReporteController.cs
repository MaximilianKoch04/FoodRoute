using Microsoft.AspNetCore.Mvc;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>
    /// RF06 / A02 - Reportes y tablero de control. Cada reporte se puede exportar a PDF
    /// con el botón "Exportar PDF" (usa la impresión del navegador con estilos de impresión).
    /// </summary>
    [Permiso(Permisos.ReportesVer)]
    public class ReporteController : Controller
    {
        private readonly IReporteService _reportes;

        public ReporteController(IReporteService reportes) => _reportes = reportes;

        public IActionResult Index() => View();

        /// <summary>Reporte 1: productos más vendidos (gráfico de barras).</summary>
        public async Task<IActionResult> ProductosMasVendidos(DateTime? desde, DateTime? hasta, int top = 10)
        {
            var d = desde ?? DateTime.Today.AddMonths(-3);
            var h = hasta ?? DateTime.Today;
            if (d > h) (d, h) = (h, d);

            ViewBag.Desde = d;
            ViewBag.Hasta = h;
            ViewBag.Top = Math.Clamp(top, 1, 50);
            return View(await _reportes.ProductosMasVendidosAsync(d, h, Math.Clamp(top, 1, 50)));
        }

        /// <summary>Reporte 2: pedidos entregados y facturación por mes (gráfico de líneas).</summary>
        public async Task<IActionResult> PedidosPorMes(int? anio)
        {
            var a = anio ?? DateTime.Today.Year;
            ViewBag.Anio = a;
            return View(await _reportes.PedidosPorMesAsync(a));
        }

        /// <summary>Reporte 3: merma por motivo (gráfico de torta) + productos críticos.</summary>
        public async Task<IActionResult> Mermas(DateTime? desde, DateTime? hasta)
        {
            var d = desde ?? DateTime.Today.AddMonths(-3);
            var h = hasta ?? DateTime.Today;
            if (d > h) (d, h) = (h, d);

            ViewBag.Desde = d;
            ViewBag.Hasta = h;
            ViewBag.Criticos = await _reportes.ProductosCriticosAsync();
            return View(await _reportes.MermasPorMotivoAsync(d, h));
        }
    }
}
