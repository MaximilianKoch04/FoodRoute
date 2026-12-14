using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>T07 - Resguardo y restauración de la base de datos.</summary>
    [Permiso(Permisos.ResguardoGestionar)]
    public class ResguardoController : Controller
    {
        private readonly IResguardoService _resguardo;
        private readonly ILogger<ResguardoController> _logger;

        public ResguardoController(IResguardoService resguardo, ILogger<ResguardoController> logger)
        {
            _resguardo = resguardo;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Disponible = _resguardo.Disponible;
            ViewBag.Base = _resguardo.Disponible ? _resguardo.NombreBase : "";
            try
            {
                return View(await _resguardo.ListarAsync());
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "No se pudo leer el historial de backups");
                TempData["Error"] = "No se pudo leer el historial de backups de SQL Server: " + ex.Message;
                return View(new List<ResguardoInfo>());
            }
        }

        [HttpPost]
        public async Task<IActionResult> Generar(bool diferencial)
        {
            await Ejecutar(() => _resguardo.GenerarAsync(diferencial));
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Verificar(int id)
        {
            await Ejecutar(() => _resguardo.VerificarAsync(id));
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Restaurar(int id, string? confirmacion)
        {
            if (!string.Equals(confirmacion?.Trim(), "RESTAURAR", StringComparison.Ordinal))
            {
                TempData["Error"] = "Para restaurar escriba RESTAURAR en el campo de confirmación.";
                return RedirectToAction(nameof(Index));
            }

            await Ejecutar(() => _resguardo.RestaurarAsync(id));
            return RedirectToAction(nameof(Index));
        }

        private async Task Ejecutar(Func<Task<Resultado>> accion)
        {
            try
            {
                var res = await accion();
                TempData[res.Exito ? "Msg" : "Error"] = res.MensajeCompleto;
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "Error en resguardo/restauración");
                TempData["Error"] = "SQL Server devolvió un error: " + ex.Message;
            }
        }
    }
}
