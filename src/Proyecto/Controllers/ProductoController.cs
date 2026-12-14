using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Security;

namespace Proyecto.Controllers
{
    /// <summary>Catálogo maestro de productos (CUI-02 Dar de alta nuevo producto).</summary>
    [Permiso(Permisos.ProductosVer)]
    public class ProductoController : Controller
    {
        private readonly DBContext _context;

        public ProductoController(DBContext context) => _context = context;

        public async Task<IActionResult> Index(string? buscar)
        {
            var q = _context.Productos.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(buscar))
                q = q.Where(p => p.Nombre!.Contains(buscar) || p.Categoria!.Contains(buscar));

            ViewBag.Buscar = buscar;
            return View(await q.OrderBy(p => p.Nombre).ToListAsync());
        }

        [HttpGet]
        [Permiso(Permisos.ProductosGestionar)]
        public IActionResult Crear() => View(new Producto());

        [HttpPost]
        [Permiso(Permisos.ProductosGestionar)]
        public async Task<IActionResult> Crear(Producto producto)
        {
            ModelState.Remove(nameof(Producto.Lotes));
            producto.Nombre = producto.Nombre?.Trim();

            // A1 (CUI-02): nombre duplicado
            if (!string.IsNullOrEmpty(producto.Nombre) && await _context.Productos.AnyAsync(p => p.Nombre == producto.Nombre))
                ModelState.AddModelError(nameof(Producto.Nombre), "El producto ya existe en el catálogo.");

            if (!ModelState.IsValid) return View(producto);

            producto.StockFisicoTotal = 0; // el stock llega sólo por ingreso de lotes
            _context.Productos.Add(producto);
            await _context.SaveChangesAsync();

            TempData["Msg"] = $"Producto {producto.Nombre} dado de alta. Ya puede recibir stock.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Permiso(Permisos.ProductosGestionar)]
        public async Task<IActionResult> Editar(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            return producto == null ? NotFound() : View(producto);
        }

        [HttpPost]
        [Permiso(Permisos.ProductosGestionar)]
        public async Task<IActionResult> Editar(Producto producto)
        {
            ModelState.Remove(nameof(Producto.Lotes));
            producto.Nombre = producto.Nombre?.Trim();

            if (!string.IsNullOrEmpty(producto.Nombre) &&
                await _context.Productos.AnyAsync(p => p.Nombre == producto.Nombre && p.IdProducto != producto.IdProducto))
                ModelState.AddModelError(nameof(Producto.Nombre), "Ya existe otro producto con ese nombre.");

            if (!ModelState.IsValid) return View(producto);

            var actual = await _context.Productos.FindAsync(producto.IdProducto);
            if (actual == null) return NotFound();

            // Sólo se actualizan los datos comerciales; el stock NO se toca desde acá
            actual.Nombre = producto.Nombre;
            actual.Categoria = producto.Categoria;
            actual.PrecioBase = producto.PrecioBase;
            actual.StockMinimo = producto.StockMinimo;
            actual.RequiereFrio = producto.RequiereFrio;
            await _context.SaveChangesAsync();

            TempData["Msg"] = $"Producto {actual.Nombre} actualizado.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Permiso(Permisos.ProductosGestionar)]
        public async Task<IActionResult> Eliminar(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null) return NotFound();

            if (await _context.Lotes.AnyAsync(l => l.IdProducto == id) || await _context.LineasDePedido.AnyAsync(l => l.IdProducto == id))
            {
                TempData["Error"] = $"No se puede eliminar {producto.Nombre}: tiene lotes o pedidos asociados (se conserva para la trazabilidad).";
                return RedirectToAction(nameof(Index));
            }

            _context.Productos.Remove(producto);
            await _context.SaveChangesAsync();
            TempData["Msg"] = $"Producto {producto.Nombre} eliminado.";
            return RedirectToAction(nameof(Index));
        }
    }
}
