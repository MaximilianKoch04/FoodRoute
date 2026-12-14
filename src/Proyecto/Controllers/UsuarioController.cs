using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Models.ViewModels;
using Proyecto.Security;

namespace Proyecto.Controllers
{
    /// <summary>
    /// Gestionar Usuarios (T02): agregar, modificar, eliminar, resetear clave,
    /// habilitar/deshabilitar y asignar UNO O VARIOS grupos a cada usuario.
    /// </summary>
    [Permiso(Permisos.UsuariosGestionar)]
    public class UsuarioController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly DBContext _context;

        public UsuarioController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager, DBContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
        }

        public async Task<IActionResult> Index(string? buscar)
        {
            var q = _userManager.Users.AsQueryable();
            if (!string.IsNullOrWhiteSpace(buscar))
                q = q.Where(u => u.UserName!.Contains(buscar) || u.Email!.Contains(buscar) || u.Nombre_completo!.Contains(buscar));

            var usuarios = await q.OrderBy(u => u.UserName).ToListAsync();
            var gruposPorUsuario = await (from ur in _context.UserRoles
                                          join r in _context.Roles on ur.RoleId equals r.Id
                                          select new { ur.UserId, r.Name }).ToListAsync();

            var ahora = DateTimeOffset.UtcNow;
            var vm = usuarios.Select(u => new UsuarioListadoVM
            {
                Id = u.Id,
                NombreCompleto = u.Nombre_completo,
                UserName = u.UserName,
                Email = u.Email,
                Grupos = gruposPorUsuario.Where(g => g.UserId == u.Id).Select(g => g.Name!).OrderBy(n => n).ToList(),
                Habilitado = !(u.LockoutEnd.HasValue && u.LockoutEnd.Value.Year >= 9000),
                BloqueadoTemporal = u.LockoutEnd.HasValue && u.LockoutEnd > ahora && u.LockoutEnd.Value.Year < 9000
            }).ToList();

            ViewBag.Buscar = buscar;
            return View(vm);
        }

        // ---------------- Agregar ----------------
        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            await CargarGruposAsync();
            return View("Form", new UsuarioFormVM());
        }

        [HttpPost]
        public async Task<IActionResult> Crear(UsuarioFormVM model)
        {
            if (string.IsNullOrWhiteSpace(model.Password))
                ModelState.AddModelError(nameof(model.Password), "La contraseña inicial es obligatoria");
            if (model.GruposSeleccionados.Count == 0)
                ModelState.AddModelError(nameof(model.GruposSeleccionados), "Asigne al menos un grupo");

            if (!ModelState.IsValid)
            {
                await CargarGruposAsync();
                return View("Form", model);
            }

            var user = new ApplicationUser
            {
                UserName = model.UserName!.Trim(),
                Email = model.Email!.Trim(),
                Nombre_completo = model.NombreCompleto!.Trim(),
                EmailConfirmed = true
            };

            var res = await _userManager.CreateAsync(user, model.Password!);
            if (!res.Succeeded)
            {
                foreach (var e in res.Errors) ModelState.AddModelError(string.Empty, e.Description);
                await CargarGruposAsync();
                return View("Form", model);
            }

            await AsignarGruposAsync(user, model.GruposSeleccionados);
            await _userManager.SetLockoutEnabledAsync(user, true);
            if (!model.Habilitado) await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);

            TempData["Msg"] = $"Usuario {user.UserName} creado.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------- Modificar ----------------
        [HttpGet]
        public async Task<IActionResult> Editar(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var nombresGrupos = await _userManager.GetRolesAsync(user);
            var ids = await _roleManager.Roles.Where(r => nombresGrupos.Contains(r.Name!)).Select(r => r.Id).ToListAsync();

            await CargarGruposAsync();
            return View("Form", new UsuarioFormVM
            {
                Id = user.Id,
                NombreCompleto = user.Nombre_completo,
                UserName = user.UserName,
                Email = user.Email,
                Habilitado = !(user.LockoutEnd.HasValue && user.LockoutEnd.Value.Year >= 9000),
                GruposSeleccionados = ids
            });
        }

        [HttpPost]
        public async Task<IActionResult> Editar(UsuarioFormVM model)
        {
            ModelState.Remove(nameof(model.Password));
            if (model.GruposSeleccionados.Count == 0)
                ModelState.AddModelError(nameof(model.GruposSeleccionados), "Asigne al menos un grupo");

            var user = await _userManager.FindByIdAsync(model.Id ?? "");
            if (user == null) return NotFound();

            var esUnoMismo = user.Id == _userManager.GetUserId(User);
            if (esUnoMismo && !model.Habilitado)
                ModelState.AddModelError(string.Empty, "No podés deshabilitar tu propio usuario.");

            if (ModelState.IsValid && !await SigueHabiendoAdministradorAsync(user.Id, model.GruposSeleccionados, model.Habilitado))
                ModelState.AddModelError(string.Empty, "Debe quedar al menos un usuario habilitado en el grupo Administrador.");

            if (!ModelState.IsValid)
            {
                await CargarGruposAsync();
                return View("Form", model);
            }

            user.Nombre_completo = model.NombreCompleto!.Trim();
            user.UserName = model.UserName!.Trim();
            user.Email = model.Email!.Trim();
            var res = await _userManager.UpdateAsync(user);
            if (!res.Succeeded)
            {
                foreach (var e in res.Errors) ModelState.AddModelError(string.Empty, e.Description);
                await CargarGruposAsync();
                return View("Form", model);
            }

            await AsignarGruposAsync(user, model.GruposSeleccionados);
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, model.Habilitado ? null : DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user); // fuerza a revalidar la sesión del usuario

            TempData["Msg"] = $"Usuario {user.UserName} actualizado.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------- Resetear clave ----------------
        [HttpPost]
        public async Task<IActionResult> ResetearClave(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var nueva = GenerarClaveTemporal();
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var res = await _userManager.ResetPasswordAsync(user, token, nueva);
            if (!res.Succeeded)
            {
                TempData["Error"] = string.Join(" ", res.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Index));
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            if (user.LockoutEnd.HasValue && user.LockoutEnd.Value.Year < 9000)
                await _userManager.SetLockoutEndDateAsync(user, null); // desbloquea si estaba bloqueado por intentos

            TempData["Msg"] = $"Clave de {user.UserName} reseteada. Clave temporal: {nueva} (comunicarla al usuario; debe cambiarla al ingresar).";
            return RedirectToAction(nameof(Index));
        }

        // ---------------- Eliminar ----------------
        [HttpPost]
        public async Task<IActionResult> Eliminar(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Error"] = "No podés eliminar tu propio usuario.";
                return RedirectToAction(nameof(Index));
            }

            if (!await SigueHabiendoAdministradorAsync(user.Id, new List<string>(), false))
            {
                TempData["Error"] = "No se puede eliminar al último administrador del sistema.";
                return RedirectToAction(nameof(Index));
            }

            if (await _context.Pedidos.AnyAsync(p => p.VendedorId == user.Id))
            {
                TempData["Error"] = $"{user.UserName} registró pedidos: para conservar la trazabilidad no se elimina. Deshabilitalo desde Editar.";
                return RedirectToAction(nameof(Index));
            }

            var res = await _userManager.DeleteAsync(user);
            TempData[res.Succeeded ? "Msg" : "Error"] = res.Succeeded
                ? $"Usuario {user.UserName} eliminado."
                : string.Join(" ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        // ---------------- Auxiliares ----------------
        private async Task CargarGruposAsync()
        {
            ViewBag.Grupos = await _roleManager.Roles.OrderBy(r => r.Name).ToListAsync();
        }

        private async Task AsignarGruposAsync(ApplicationUser user, List<string> idsGrupos)
        {
            var nuevos = await _roleManager.Roles.Where(r => idsGrupos.Contains(r.Id)).Select(r => r.Name!).ToListAsync();
            var actuales = await _userManager.GetRolesAsync(user);

            var quitar = actuales.Except(nuevos).ToList();
            var agregar = nuevos.Except(actuales).ToList();
            if (quitar.Count > 0) await _userManager.RemoveFromRolesAsync(user, quitar);
            if (agregar.Count > 0) await _userManager.AddToRolesAsync(user, agregar);
        }

        /// <summary>Evita que el sistema quede sin ningún administrador habilitado.</summary>
        private async Task<bool> SigueHabiendoAdministradorAsync(string userIdModificado, List<string> gruposNuevos, bool habilitado)
        {
            var admin = await _roleManager.FindByNameAsync(LoadDataBase.GrupoAdministrador);
            if (admin == null) return true;

            var seguiraSiendoAdmin = habilitado && gruposNuevos.Contains(admin.Id);
            if (seguiraSiendoAdmin) return true;

            var otrosAdmins = await (from ur in _context.UserRoles
                                     join u in _context.Users on ur.UserId equals u.Id
                                     where ur.RoleId == admin.Id && u.Id != userIdModificado
                                     select u.LockoutEnd).ToListAsync();
            return otrosAdmins.Any(fin => !(fin.HasValue && fin.Value.Year >= 9000)); // habilitados
        }

        private static string GenerarClaveTemporal()
        {
            const string may = "ABCDEFGHJKLMNPQRSTUVWXYZ", min = "abcdefghijkmnpqrstuvwxyz", num = "23456789";
            var chars = new[]
            {
                may[RandomNumberGenerator.GetInt32(may.Length)],
                min[RandomNumberGenerator.GetInt32(min.Length)],
                num[RandomNumberGenerator.GetInt32(num.Length)]
            }.Concat(Enumerable.Range(0, 7).Select(_ =>
            {
                var todos = may + min + num;
                return todos[RandomNumberGenerator.GetInt32(todos.Length)];
            })).OrderBy(_ => RandomNumberGenerator.GetInt32(1000)).ToArray();
            return new string(chars);
        }
    }
}
