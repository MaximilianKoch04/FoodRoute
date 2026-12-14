using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.ViewModels;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>
    /// Gestionar Grupos (T02): agregar, modificar y eliminar grupos de usuarios
    /// y asignarles permisos (patentes del árbol Composite).
    /// Técnicamente cada grupo es un IdentityRole y sus permisos son RoleClaims.
    /// </summary>
    [Permiso(Permisos.RolesGestionar)]
    public class GrupoController : Controller
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IPermisoService _permisos;
        private readonly DBContext _context;

        public GrupoController(RoleManager<IdentityRole> roleManager, IPermisoService permisos, DBContext context)
        {
            _roleManager = roleManager;
            _permisos = permisos;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var grupos = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
            var usuarios = await _context.UserRoles.GroupBy(ur => ur.RoleId).Select(g => new { g.Key, C = g.Count() }).ToListAsync();
            var permisos = await _context.RoleClaims.Where(rc => rc.ClaimType == Permisos.ClaimType)
                                         .GroupBy(rc => rc.RoleId).Select(g => new { g.Key, C = g.Count() }).ToListAsync();

            var vm = grupos.Select(g => new GrupoListadoVM
            {
                Id = g.Id,
                Nombre = g.Name!,
                CantidadUsuarios = usuarios.FirstOrDefault(u => u.Key == g.Id)?.C ?? 0,
                CantidadPermisos = permisos.FirstOrDefault(p => p.Key == g.Id)?.C ?? 0,
                Protegido = g.Name == LoadDataBase.GrupoAdministrador
            }).ToList();

            ViewBag.TotalPatentes = CatalogoPermisos.TodasLasPatentes().Count();
            return View(vm);
        }

        [HttpGet]
        public IActionResult Crear() => View("Form", new GrupoFormVM());

        [HttpPost]
        public async Task<IActionResult> Crear(GrupoFormVM model)
        {
            if (!ModelState.IsValid) return View("Form", model);

            var nombre = model.Nombre!.Trim();
            if (await _roleManager.RoleExistsAsync(nombre))
            {
                ModelState.AddModelError(nameof(model.Nombre), "Ya existe un grupo con ese nombre.");
                return View("Form", model);
            }

            var grupo = new IdentityRole(nombre);
            var res = await _roleManager.CreateAsync(grupo);
            if (!res.Succeeded)
            {
                foreach (var e in res.Errors) ModelState.AddModelError(string.Empty, e.Description);
                return View("Form", model);
            }

            await _permisos.AsignarPermisosAGrupoAsync(grupo.Id, model.PermisosSeleccionados);
            TempData["Msg"] = $"Grupo \"{nombre}\" creado con {model.PermisosSeleccionados.Count} permisos.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Editar(string id)
        {
            var grupo = await _roleManager.FindByIdAsync(id);
            if (grupo == null) return NotFound();

            return View("Form", new GrupoFormVM
            {
                Id = grupo.Id,
                Nombre = grupo.Name,
                PermisosSeleccionados = await _permisos.ObtenerPermisosDeGrupoAsync(grupo.Id),
                Protegido = grupo.Name == LoadDataBase.GrupoAdministrador
            });
        }

        [HttpPost]
        public async Task<IActionResult> Editar(GrupoFormVM model)
        {
            var grupo = await _roleManager.FindByIdAsync(model.Id ?? "");
            if (grupo == null) return NotFound();

            var protegido = grupo.Name == LoadDataBase.GrupoAdministrador;
            model.Protegido = protegido;
            if (!ModelState.IsValid) return View("Form", model);

            var nombre = model.Nombre!.Trim();
            if (!protegido && !string.Equals(nombre, grupo.Name, StringComparison.Ordinal))
            {
                if (await _roleManager.RoleExistsAsync(nombre))
                {
                    ModelState.AddModelError(nameof(model.Nombre), "Ya existe un grupo con ese nombre.");
                    return View("Form", model);
                }
                await _roleManager.SetRoleNameAsync(grupo, nombre);
                await _roleManager.UpdateAsync(grupo);
            }

            // El grupo Administrador siempre tiene todos los permisos (no se puede dejar el sistema sin administración)
            var permisos = protegido
                ? CatalogoPermisos.TodasLasPatentes().Select(p => p.Codigo)
                : model.PermisosSeleccionados;
            await _permisos.AsignarPermisosAGrupoAsync(grupo.Id, permisos);

            TempData["Msg"] = protegido
                ? "El grupo Administrador conserva siempre todos los permisos."
                : $"Grupo \"{nombre}\" actualizado.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> Eliminar(string id)
        {
            var grupo = await _roleManager.FindByIdAsync(id);
            if (grupo == null) return NotFound();

            if (grupo.Name == LoadDataBase.GrupoAdministrador)
            {
                TempData["Error"] = "El grupo Administrador no se puede eliminar.";
                return RedirectToAction(nameof(Index));
            }

            var usuarios = await _context.UserRoles.CountAsync(ur => ur.RoleId == id);
            if (usuarios > 0)
            {
                TempData["Error"] = $"El grupo \"{grupo.Name}\" tiene {usuarios} usuario(s) asignado(s). Quitáselos antes de eliminarlo.";
                return RedirectToAction(nameof(Index));
            }

            await _permisos.AsignarPermisosAGrupoAsync(grupo.Id, Array.Empty<string>());
            var res = await _roleManager.DeleteAsync(grupo);
            TempData[res.Succeeded ? "Msg" : "Error"] = res.Succeeded
                ? $"Grupo \"{grupo.Name}\" eliminado."
                : string.Join(" ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }
    }
}
