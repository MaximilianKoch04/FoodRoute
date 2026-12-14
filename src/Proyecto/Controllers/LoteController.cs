using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Models.ViewModels;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>RF02 - Inventario y caducidad: lotes, ingreso de mercadería y bajas por merma.</summary>
    [Permiso(Permisos.InventarioVer)]
    public class LoteController : Controller
    {
        private readonly DBContext _context;
        private readonly IInventarioService _inventario;

        public LoteController(DBContext context, IInventarioService inventario)
        {
            _context = context;
            _inventario = inventario;
        }

        // CU Consultar stock disponible
        public async Task<IActionResult> Index(int? productoId, EstadoLote? estado, bool verAgotados = false)
        {
            await _inventario.ActualizarEstadosLotesAsync();

            var q = _context.Lotes.Include(l => l.Producto).AsNoTracking().AsQueryable();
            if (productoId.HasValue) q = q.Where(l => l.IdProducto == productoId);
            if (estado.HasValue) q = q.Where(l => l.Estado == estado);
            else if (!verAgotados) q = q.Where(l => l.StockActualLote > 0);

            ViewBag.Productos = new SelectList(await _context.Productos.OrderBy(p => p.Nombre).ToListAsync(), "IdProducto", "Nombre", productoId);
            ViewBag.Estado = estado;
            ViewBag.VerAgotados = verAgotados;
            return View(await q.OrderBy(l => l.FechaVencimiento).ToListAsync()); // orden FEFO
        }

        // ---------------- CUI-01 Registrar ingreso de mercadería ----------------
        [HttpGet]
        [Permiso(Permisos.InventarioIngresar)]
        public async Task<IActionResult> Crear(int? productoId)
        {
            await CargarProductosAsync(productoId);
            return View(new Lote { FechaIngreso = DateTime.Now, FechaVencimiento = DateTime.Today.AddDays(7), IdProducto = productoId ?? 0 });
        }

        [HttpPost]
        [Permiso(Permisos.InventarioIngresar)]
        public async Task<IActionResult> Crear(Lote lote)
        {
            // Desde el formulario sólo llega el IdProducto, no el objeto Producto completo
            ModelState.Remove(nameof(Lote.Producto));

            if (lote.IdProducto <= 0) ModelState.AddModelError(nameof(Lote.IdProducto), "Seleccione un producto");

            if (ModelState.IsValid)
            {
                var res = await _inventario.IngresarLoteAsync(lote);
                if (res.Exito)
                {
                    TempData["Msg"] = res.Mensaje;
                    return RedirectToAction(nameof(Index));
                }
                foreach (var e in res.Errores) ModelState.AddModelError(string.Empty, e);
            }

            await CargarProductosAsync(lote.IdProducto);
            return View(lote);
        }

        // ---------------- CUI-03 Dar de baja stock (merma) ----------------
        [HttpGet]
        [Permiso(Permisos.InventarioBaja)]
        public async Task<IActionResult> Baja(int id)
        {
            var lote = await _context.Lotes.Include(l => l.Producto).FirstOrDefaultAsync(l => l.IdLote == id);
            if (lote == null) return NotFound();
            if (lote.StockActualLote <= 0)
            {
                TempData["Error"] = "El lote no tiene stock para dar de baja.";
                return RedirectToAction(nameof(Index));
            }

            return View(new BajaMermaVM
            {
                IdLote = lote.IdLote,
                CodigoLote = lote.CodigoLote,
                Producto = lote.Producto.Nombre,
                StockActual = lote.StockActualLote,
                Motivo = lote.Estado == EstadoLote.Vencido ? MotivoBaja.Vencimiento : null,
                Cantidad = lote.Estado == EstadoLote.Vencido ? lote.StockActualLote : 0
            });
        }

        [HttpPost]
        [Permiso(Permisos.InventarioBaja)]
        public async Task<IActionResult> Baja(BajaMermaVM model)
        {
            if (ModelState.IsValid)
            {
                var res = await _inventario.RegistrarBajaAsync(model.IdLote, model.Cantidad, model.Motivo!.Value,
                                                               model.Observaciones, User.Identity?.Name ?? "");
                if (res.Exito)
                {
                    TempData["Msg"] = res.Mensaje;
                    return RedirectToAction(nameof(Index));
                }
                foreach (var e in res.Errores) ModelState.AddModelError(string.Empty, e);
            }

            var lote = await _context.Lotes.Include(l => l.Producto).AsNoTracking().FirstOrDefaultAsync(l => l.IdLote == model.IdLote);
            if (lote == null) return NotFound();
            model.CodigoLote = lote.CodigoLote;
            model.Producto = lote.Producto.Nombre;
            model.StockActual = lote.StockActualLote;
            return View(model);
        }

        // Historial de mermas
        public async Task<IActionResult> Mermas()
        {
            var bajas = await _context.BajasPorMerma.Include(b => b.Lote).ThenInclude(l => l!.Producto)
                .AsNoTracking().OrderByDescending(b => b.FechaBaja).Take(200).ToListAsync();
            return View(bajas);
        }

        private async Task CargarProductosAsync(int? seleccionado)
        {
            var productos = await _context.Productos.OrderBy(p => p.Nombre).ToListAsync();
            ViewBag.Productos = new SelectList(productos, "IdProducto", "Nombre", seleccionado);
        }
    }
}
