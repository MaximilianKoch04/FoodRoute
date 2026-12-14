using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.Enums;
using Proyecto.Models.ViewModels;
using Proyecto.Repositories.Abstract;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>RF01 - Gestión del Ciclo de Vida del Pedido (requerimiento CORE).</summary>
    [Permiso(Permisos.PedidosVer)]
    public class PedidoController : Controller
    {
        private readonly IPedidoService _pedidos;
        private readonly IInventarioService _inventario;
        private readonly IAuditoriaService _auditoria;
        private readonly IPermisoService _permisos;
        private readonly DBContext _context;

        public PedidoController(IPedidoService pedidos, IInventarioService inventario, IAuditoriaService auditoria,
                                IPermisoService permisos, DBContext context)
        {
            _pedidos = pedidos;
            _inventario = inventario;
            _auditoria = auditoria;
            _permisos = permisos;
            _context = context;
        }

        // ---------------- CU Consultar / Buscar pedidos ----------------
        public async Task<IActionResult> Index(EstadoPedido? estado, string? buscar)
        {
            // El personal de depósito no ve los pedidos cancelados (postcondición CUD-03)
            var ocultarCancelados = !await _permisos.TienePermisoAsync(User, Permisos.PedidosCrear) && estado != EstadoPedido.CANCELADO;
            var lista = await _pedidos.ObtenerTodosAsync(estado, buscar, ocultarCancelados);

            ViewBag.Estado = estado;
            ViewBag.Buscar = buscar;
            return View(lista);
        }

        public async Task<IActionResult> Detalle(int id)
        {
            var pedido = await _pedidos.ObtenerPorIdAsync(id);
            if (pedido == null) return NotFound();

            if (await _permisos.TienePermisoAsync(User, Permisos.AuditoriaVer))
                ViewBag.Trazabilidad = await _auditoria.TrazabilidadPedidoAsync(id);

            ViewBag.Permisos = await _permisos.ObtenerPermisosAsync(User);
            return View(pedido);
        }

        // ---------------- CUD-01 Registrar nuevo pedido ----------------
        [HttpGet]
        [Permiso(Permisos.PedidosCrear)]
        public async Task<IActionResult> Crear(int? clienteId)
        {
            await CargarCombosAsync();
            return View("Form", new PedidoFormVM { ClienteId = clienteId ?? 0, FechaEntregaEstimada = DateTime.Today.AddDays(1) });
        }

        [HttpPost]
        [Permiso(Permisos.PedidosCrear)]
        public async Task<IActionResult> Crear(PedidoFormVM model)
        {
            if (!ModelState.IsValid)
            {
                await CargarCombosAsync();
                return View("Form", model);
            }

            var res = await _pedidos.CrearAsync(model.ClienteId, model.FormaPago, model.FechaEntregaEstimada, model.Observaciones,
                                                Items(model), User.FindFirstValue(ClaimTypes.NameIdentifier));
            if (!res.Exito)
            {
                foreach (var e in res.Errores) ModelState.AddModelError(string.Empty, e);
                await CargarCombosAsync();
                return View("Form", model);
            }

            TempData["Msg"] = res.Mensaje;
            return RedirectToAction(nameof(Detalle), new { id = res.Id });
        }

        // ---------------- CUD-02 Modificar pedido ----------------
        [HttpGet]
        [Permiso(Permisos.PedidosModificar)]
        public async Task<IActionResult> Editar(int id)
        {
            var pedido = await _pedidos.ObtenerPorIdAsync(id);
            if (pedido == null) return NotFound();

            if (!MaquinaEstadosPedido.PuedeModificarse(pedido.EstadoActual))
            {
                TempData["Error"] = "El pedido ya está en área de logística: no se puede modificar.";
                return RedirectToAction(nameof(Detalle), new { id });
            }

            await CargarCombosAsync();
            return View("Form", new PedidoFormVM
            {
                Id = pedido.Idpedido,
                ClienteId = pedido.ClienteId,
                FormaPago = pedido.FormaPago,
                FechaEntregaEstimada = pedido.FechaEntregaEstimada,
                Observaciones = pedido.Observaciones,
                Lineas = pedido.Lineas.Select(l => new LineaPedidoVM { IdProducto = l.IdProducto, Cantidad = l.CantidadSolicitada }).ToList()
            });
        }

        [HttpPost]
        [Permiso(Permisos.PedidosModificar)]
        public async Task<IActionResult> Editar(int id, PedidoFormVM model)
        {
            model.Id = id;
            if (!ModelState.IsValid)
            {
                await CargarCombosAsync();
                return View("Form", model);
            }

            var res = await _pedidos.ModificarAsync(id, model.FormaPago, model.FechaEntregaEstimada, model.Observaciones, Items(model));
            if (!res.Exito)
            {
                foreach (var e in res.Errores) ModelState.AddModelError(string.Empty, e);
                await CargarCombosAsync();
                return View("Form", model);
            }

            TempData["Msg"] = res.Mensaje;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // ---------------- Confirmar (descuenta stock FEFO) ----------------
        [HttpPost]
        [Permiso(Permisos.PedidosConfirmar)]
        public async Task<IActionResult> Confirmar(int id)
        {
            var res = await _pedidos.ConfirmarAsync(id);
            TempData[res.Exito ? "Msg" : "Error"] = res.MensajeCompleto;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // ---------------- CUD-04 Actualizar estado ----------------
        [HttpPost]
        [Permiso(Permisos.PedidosActualizarEstado)]
        public async Task<IActionResult> CambiarEstado(int id, EstadoPedido nuevoEstado, string? hojaDeRuta)
        {
            var res = await _pedidos.ActualizarEstadoAsync(id, nuevoEstado, hojaDeRuta);
            TempData[res.Exito ? "Msg" : "Error"] = res.MensajeCompleto;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // ---------------- CUD-03 Cancelar pedido ----------------
        [HttpPost]
        [Permiso(Permisos.PedidosCancelar)]
        public async Task<IActionResult> Cancelar(int id, string? motivo)
        {
            var res = await _pedidos.CancelarAsync(id, motivo ?? "");
            TempData[res.Exito ? "Msg" : "Error"] = res.MensajeCompleto;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        // ---------------- Generar comprobante (imprimible / PDF) ----------------
        public async Task<IActionResult> Comprobante(int id)
        {
            var pedido = await _pedidos.ObtenerPorIdAsync(id);
            if (pedido == null) return NotFound();
            return View(pedido);
        }

        // ---------------- Auxiliares ----------------
        private static IEnumerable<ItemPedido> Items(PedidoFormVM model) =>
            model.Lineas.Where(l => l.IdProducto > 0).Select(l => new ItemPedido(l.IdProducto, l.Cantidad));

        private async Task CargarCombosAsync()
        {
            var clientes = await _context.Clientes.AsNoTracking().OrderBy(c => c.RazonSocial).ToListAsync();
            ViewBag.Clientes = clientes.Select(c => new SelectListItem
            {
                Value = c.Idcliente.ToString(),
                Text = c.EstadoCuenta == EstadoCliente.ACTIVO
                    ? $"{c.RazonSocial} ({c.Cuit})"
                    : $"{c.RazonSocial} ({c.Cuit}) - {c.EstadoCuenta}"
            }).ToList();

            await _inventario.ActualizarEstadosLotesAsync();
            var stock = await _inventario.ObtenerStockDisponibleAsync();
            ViewBag.Productos = await _context.Productos.AsNoTracking().OrderBy(p => p.Nombre)
                .Select(p => new ProductoParaPedidoVM { Id = p.IdProducto, Nombre = p.Nombre!, Precio = p.PrecioBase })
                .ToListAsync();
            foreach (var p in (List<ProductoParaPedidoVM>)ViewBag.Productos)
                p.Disponible = stock.TryGetValue(p.Id, out var s) ? s : 0;
        }
    }
}
