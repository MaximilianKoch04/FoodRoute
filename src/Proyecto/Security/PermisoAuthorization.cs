using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Proyecto.Services;

namespace Proyecto.Security
{
    /// <summary>
    /// Uso: [Permiso(Permisos.PedidosCrear)] sobre un controlador o acción.
    /// Genera dinámicamente una política "PERMISO:Pedidos.Crear".
    /// </summary>
    public class PermisoAttribute : AuthorizeAttribute
    {
        public const string Prefijo = "PERMISO:";

        public PermisoAttribute(string permiso)
        {
            Policy = Prefijo + permiso;
        }
    }

    public class PermisoRequirement : IAuthorizationRequirement
    {
        public PermisoRequirement(string permiso) => Permiso = permiso;
        public string Permiso { get; }
    }

    /// <summary>Crea las políticas "PERMISO:xxx" a demanda (no hace falta registrarlas una por una).</summary>
    public class PermisoPolicyProvider : DefaultAuthorizationPolicyProvider
    {
        public PermisoPolicyProvider(IOptions<AuthorizationOptions> options) : base(options) { }

        public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
        {
            if (policyName.StartsWith(PermisoAttribute.Prefijo, StringComparison.OrdinalIgnoreCase))
            {
                var permiso = policyName.Substring(PermisoAttribute.Prefijo.Length);
                return new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermisoRequirement(permiso))
                    .Build();
            }

            return await base.GetPolicyAsync(policyName);
        }
    }

    /// <summary>
    /// Verifica contra la base de datos si alguno de los grupos del usuario tiene la patente.
    /// Se consulta la base (y no el cookie) para que un cambio de permisos impacte al instante.
    /// </summary>
    public class PermisoHandler : AuthorizationHandler<PermisoRequirement>
    {
        private readonly IPermisoService _permisos;

        public PermisoHandler(IPermisoService permisos) => _permisos = permisos;

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermisoRequirement requirement)
        {
            if (await _permisos.TienePermisoAsync(context.User, requirement.Permiso))
            {
                context.Succeed(requirement);
            }
        }
    }
}
