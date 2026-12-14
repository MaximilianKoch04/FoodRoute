using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Models.Domain;
using Proyecto.Models.DTO;
using Proyecto.Models.ViewModels;
using Proyecto.Repositories.Abstract;
using Proyecto.Services;

namespace Proyecto.Controllers
{
    /// <summary>Iniciar sesión, cerrar sesión, cambiar clave y recuperar clave.</summary>
    public class UserAuthController : Controller
    {
        private readonly IUserAuthService _authService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ICorreoService _correo;
        private readonly IAuditoriaService _auditoria;
        private readonly IWebHostEnvironment _env;

        public UserAuthController(IUserAuthService authService, UserManager<ApplicationUser> userManager,
                                  SignInManager<ApplicationUser> signInManager, ICorreoService correo,
                                  IAuditoriaService auditoria, IWebHostEnvironment env)
        {
            _authService = authService;
            _userManager = userManager;
            _signInManager = signInManager;
            _correo = correo;
            _auditoria = auditoria;
            _env = env;
        }

        // ---------------- Iniciar sesión ----------------
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(LoginModel login, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            if (!ModelState.IsValid) return View(login);

            var resultado = await _authService.LoginAsync(login);
            if (resultado.StatusCode == 1)
            {
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
                return RedirectToAction("Index", "Home");
            }

            ModelState.AddModelError(string.Empty, resultado.Message ?? "No se pudo iniciar sesión.");
            return View(login);
        }

        // ---------------- Cerrar sesión ----------------
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _authService.LogoutAsync();
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult AccesoDenegado() => View();

        // ---------------- Cambiar clave (usuario logueado) ----------------
        [HttpGet]
        [Authorize]
        public IActionResult CambiarClave() => View(new CambiarClaveVM());

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> CambiarClave(CambiarClaveVM model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            var res = await _userManager.ChangePasswordAsync(user, model.ClaveActual!, model.ClaveNueva!);
            if (!res.Succeeded)
            {
                foreach (var e in res.Errors) ModelState.AddModelError(string.Empty, e.Description);
                return View(model);
            }

            await _signInManager.RefreshSignInAsync(user);
            await _auditoria.RegistrarEventoAsync(user.UserName!, "CambioClave", "Usuario", user.Id, "El usuario cambió su contraseña");
            TempData["Msg"] = "Contraseña actualizada correctamente.";
            return RedirectToAction("Index", "Home");
        }

        // ---------------- Recuperar clave ----------------
        [HttpGet]
        public IActionResult RecuperarClave() => View(new RecuperarClaveVM());

        [HttpPost]
        public async Task<IActionResult> RecuperarClave(RecuperarClaveVM model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email!);
            if (user != null)
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var link = Url.Action(nameof(RestablecerClave), "UserAuth",
                                      new { email = user.Email, token }, Request.Scheme)!;

                var cuerpo = $@"<p>Hola {WebUtility.HtmlEncode(user.Nombre_completo ?? user.UserName)},</p>
                    <p>Recibimos una solicitud para restablecer tu contraseña de FoodRoute.</p>
                    <p><a href=""{WebUtility.HtmlEncode(link)}"">Hacé clic acá para elegir una nueva contraseña</a></p>
                    <p>Si no fuiste vos, ignorá este correo.</p>";

                var enviado = await _correo.EnviarAsync(user.Email!, "FoodRoute - Recuperar contraseña", cuerpo);
                await _auditoria.RegistrarEventoAsync(user.UserName!, "RecuperarClave", "Usuario", user.Id, "Solicitud de recuperación de contraseña");

                // Sin servidor de correo, en Desarrollo se muestra el enlace en pantalla para poder probar el flujo.
                if (!enviado && _env.IsDevelopment()) TempData["LinkDesarrollo"] = link;
            }

            // Siempre el mismo mensaje: no revela si el email existe
            TempData["Msg"] = "Si el email está registrado, te enviamos un enlace para restablecer la contraseña.";
            return RedirectToAction(nameof(RecuperarClave));
        }

        [HttpGet]
        public IActionResult RestablecerClave(string? email, string? token)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token)) return RedirectToAction(nameof(Login));
            return View(new RestablecerClaveVM { Email = email, Token = token });
        }

        [HttpPost]
        public async Task<IActionResult> RestablecerClave(RestablecerClaveVM model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email!);
            if (user == null)
            {
                TempData["Msg"] = "Contraseña restablecida. Ya podés iniciar sesión.";
                return RedirectToAction(nameof(Login));
            }

            var res = await _userManager.ResetPasswordAsync(user, model.Token!, model.ClaveNueva!);
            if (!res.Succeeded)
            {
                foreach (var e in res.Errors) ModelState.AddModelError(string.Empty, e.Description);
                return View(model);
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            await _auditoria.RegistrarEventoAsync(user.UserName!, "RestablecerClave", "Usuario", user.Id, "Contraseña restablecida por enlace de recuperación");
            TempData["Msg"] = "Contraseña restablecida. Ya podés iniciar sesión.";
            return RedirectToAction(nameof(Login));
        }
    }
}
