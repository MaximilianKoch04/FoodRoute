using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Repositories.Abstract;
using Proyecto.Security;

namespace Proyecto.Controllers
{
    /// <summary>RF03 - Gestión de cartera de clientes.</summary>
    [Permiso(Permisos.ClientesVer)]
    public class ClienteController : Controller
    {
        private readonly IClienteService _clienteService;
        private readonly DBContext _context;

        public ClienteController(IClienteService clienteService, DBContext context)
        {
            _clienteService = clienteService;
            _context = context;
        }

        public async Task<IActionResult> Index(string? buscar)
        {
            var clientes = await _clienteService.ObtenerTodosAsync();
            if (!string.IsNullOrWhiteSpace(buscar))
                clientes = clientes.Where(c => (c.RazonSocial ?? "").Contains(buscar, StringComparison.OrdinalIgnoreCase)
                                            || (c.Cuit ?? "").Contains(buscar));
            ViewBag.Buscar = buscar;
            return View(clientes.OrderBy(c => c.RazonSocial));
        }

        [HttpGet]
        [Permiso(Permisos.ClientesGestionar)]
        public IActionResult Crear() => View();

        [HttpPost]
        [Permiso(Permisos.ClientesGestionar)]
        public async Task<IActionResult> Crear(Cliente cliente)
        {
            ModelState.Remove(nameof(Cliente.Pedidos));
            if (await CuitDuplicadoAsync(cliente)) ModelState.AddModelError(nameof(Cliente.Cuit), "Ya existe un cliente con ese CUIT.");
            if (!ModelState.IsValid) return View(cliente);

            if (await _clienteService.AgregarAsync(cliente))
            {
                TempData["Msg"] = "Cliente agregado con éxito.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Error = "Ocurrió un error al guardar el cliente.";
            return View(cliente);
        }

        [HttpGet]
        [Permiso(Permisos.ClientesGestionar)]
        public async Task<IActionResult> Editar(int id)
        {
            var cliente = await _clienteService.ObtenerPorIdAsync(id);
            if (cliente == null)
            {
                TempData["Error"] = "Cliente no encontrado.";
                return RedirectToAction(nameof(Index));
            }
            return View(cliente);
        }

        [HttpPost]
        [Permiso(Permisos.ClientesGestionar)]
        public async Task<IActionResult> Editar(Cliente cliente)
        {
            ModelState.Remove(nameof(Cliente.Pedidos));
            if (await CuitDuplicadoAsync(cliente)) ModelState.AddModelError(nameof(Cliente.Cuit), "Ya existe otro cliente con ese CUIT.");
            if (!ModelState.IsValid) return View(cliente);

            if (await _clienteService.ActualizarAsync(cliente))
            {
                TempData["Msg"] = "Cliente actualizado correctamente.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Error = "Error al actualizar el cliente.";
            return View(cliente);
        }

        [HttpPost]
        [Permiso(Permisos.ClientesGestionar)]
        public async Task<IActionResult> Eliminar(int id)
        {
            if (await _context.Pedidos.AnyAsync(p => p.ClienteId == id))
            {
                TempData["Error"] = "No se puede eliminar: el cliente tiene pedidos. Para darlo de baja cambie su estado a INACTIVO.";
                return RedirectToAction(nameof(Index));
            }

            var exito = await _clienteService.EliminarAsync(id);
            TempData[exito ? "Msg" : "Error"] = exito ? "Cliente eliminado del sistema." : "No se pudo eliminar el cliente.";
            return RedirectToAction(nameof(Index));
        }

        private Task<bool> CuitDuplicadoAsync(Cliente c) =>
            _context.Clientes.AnyAsync(x => x.Cuit == c.Cuit && x.Idcliente != c.Idcliente);
    }
}
