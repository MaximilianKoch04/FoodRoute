using Microsoft.AspNetCore.Mvc;
using Proyecto.Models.Domain;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>T06 - Reportes de auditoría: trazabilidad de cambios y sesiones (login / logout).</summary>
    [Permiso(Permisos.AuditoriaVer)]
    public class AuditoriaController : Controller
    {
        private readonly IAuditoriaService _auditoria;
        public const int TamPagina = 50;

        public AuditoriaController(IAuditoriaService auditoria) => _auditoria = auditoria;

        /// <summary>Trazabilidad: altas, modificaciones y bajas de los elementos críticos.</summary>
        public async Task<IActionResult> Index(FiltroAuditoria filtro)
        {
            var (registros, total) = await _auditoria.BuscarAsync(filtro, TamPagina);
            ViewBag.Filtro = filtro;
            ViewBag.Total = total;
            ViewBag.Paginas = (int)Math.Ceiling(total / (double)TamPagina);
            ViewBag.Entidades = await _auditoria.EntidadesAsync();
            return View(registros);
        }

        /// <summary>Inicios y cierres de sesión (incluye intentos fallidos).</summary>
        public async Task<IActionResult> Sesiones(FiltroAuditoria filtro)
        {
            filtro.Entidad = AccionesAuditoria.EntidadSesion;
            var (registros, total) = await _auditoria.BuscarAsync(filtro, TamPagina);
            ViewBag.Filtro = filtro;
            ViewBag.Total = total;
            ViewBag.Paginas = (int)Math.Ceiling(total / (double)TamPagina);
            return View(registros);
        }

        /// <summary>Detalle de un registro: valores originales vs. valores nuevos.</summary>
        public async Task<IActionResult> Detalle(long id)
        {
            var registro = await _auditoria.ObtenerAsync(id);
            return registro == null ? NotFound() : View(registro);
        }
    }
}
