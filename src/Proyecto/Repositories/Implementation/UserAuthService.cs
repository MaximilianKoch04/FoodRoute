using Microsoft.AspNetCore.Identity;
using Proyecto.Models.Domain;
using Proyecto.Models.DTO;
using Proyecto.Repositories.Abstract;
using Proyecto.Services;

namespace Proyecto.Repositories.Implementation
{
    public class UserAuthService : IUserAuthService
    {
        private readonly UserManager<ApplicationUser> userManager;
        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly IAuditoriaService auditoria;

        public UserAuthService(UserManager<ApplicationUser> userManager,
                               SignInManager<ApplicationUser> signInManager,
                               IAuditoriaService auditoria)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.auditoria = auditoria;
        }

        public async Task<Status> LoginAsync(LoginModel login)
        {
            var user = await userManager.FindByNameAsync(login.Username!)
                       ?? await userManager.FindByEmailAsync(login.Username!);

            if (user == null)
            {
                await auditoria.RegistrarEventoAsync(login.Username!, AccionesAuditoria.LoginFallido,
                    AccionesAuditoria.EntidadSesion, null, "Usuario inexistente");
                // Mismo mensaje para usuario o clave incorrecta: no se revela qué usuarios existen.
                return new Status { StatusCode = 0, Message = "Usuario o contraseña incorrectos." };
            }

            // lockoutOnFailure: true -> tras 5 intentos fallidos la cuenta se bloquea 15 minutos
            var resultado = await signInManager.PasswordSignInAsync(user, login.Password!, login.Recordarme, lockoutOnFailure: true);

            if (resultado.Succeeded)
            {
                await auditoria.RegistrarEventoAsync(user.UserName!, AccionesAuditoria.Login,
                    AccionesAuditoria.EntidadSesion, user.Id, "Inicio de sesión exitoso");
                return new Status { StatusCode = 1, Message = "Inicio de sesión exitoso." };
            }

            string motivo;
            string mensaje;
            if (resultado.IsLockedOut)
            {
                var hasta = await userManager.GetLockoutEndDateAsync(user);
                var inhabilitado = hasta.HasValue && hasta.Value.Year >= 9000;
                motivo = inhabilitado ? "Usuario deshabilitado" : "Cuenta bloqueada por intentos fallidos";
                mensaje = inhabilitado
                    ? "Su usuario está deshabilitado. Contacte al administrador."
                    : "Cuenta bloqueada temporalmente por demasiados intentos fallidos. Intente más tarde.";
            }
            else
            {
                motivo = "Contraseña incorrecta";
                mensaje = "Usuario o contraseña incorrectos.";
            }

            await auditoria.RegistrarEventoAsync(user.UserName!, AccionesAuditoria.LoginFallido,
                AccionesAuditoria.EntidadSesion, user.Id, motivo);

            return new Status { StatusCode = 0, Message = mensaje };
        }

        public async Task LogoutAsync()
        {
            var principal = signInManager.Context.User;
            var nombre = principal?.Identity?.Name;
            await signInManager.SignOutAsync();

            if (!string.IsNullOrEmpty(nombre))
            {
                await auditoria.RegistrarEventoAsync(nombre, AccionesAuditoria.Logout,
                    AccionesAuditoria.EntidadSesion, userManager.GetUserId(principal!), "Cierre de sesión");
            }
        }
    }
}
