using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Security;

namespace Proyecto.Services
{
    public interface IPermisoService
    {
        Task<HashSet<string>> ObtenerPermisosAsync(ClaimsPrincipal usuario);
        Task<bool> TienePermisoAsync(ClaimsPrincipal usuario, string permiso);
        Task<List<string>> ObtenerPermisosDeGrupoAsync(string roleId);
        Task AsignarPermisosAGrupoAsync(string roleId, IEnumerable<string> permisos);
    }

    public class PermisoService : IPermisoService
    {
        private readonly DBContext _context;

        // Cache por request (el servicio es Scoped) para no consultar la base varias veces.
        private readonly Dictionary<string, HashSet<string>> _cache = new();

        public PermisoService(DBContext context) => _context = context;

        public async Task<HashSet<string>> ObtenerPermisosAsync(ClaimsPrincipal usuario)
        {
            var userId = usuario.FindFirstValue(ClaimTypes.NameIdentifier);
            if (usuario.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(userId))
                return new HashSet<string>();

            if (_cache.TryGetValue(userId, out var cacheados)) return cacheados;

            var permisos = await (from ur in _context.UserRoles
                                  join rc in _context.RoleClaims on ur.RoleId equals rc.RoleId
                                  where ur.UserId == userId && rc.ClaimType == Permisos.ClaimType
                                  select rc.ClaimValue!)
                                 .Distinct()
                                 .ToListAsync();

            var set = new HashSet<string>(permisos, StringComparer.OrdinalIgnoreCase);
            _cache[userId] = set;
            return set;
        }

        public async Task<bool> TienePermisoAsync(ClaimsPrincipal usuario, string permiso) =>
            (await ObtenerPermisosAsync(usuario)).Contains(permiso);

        public async Task<List<string>> ObtenerPermisosDeGrupoAsync(string roleId) =>
            await _context.RoleClaims
                .Where(rc => rc.RoleId == roleId && rc.ClaimType == Permisos.ClaimType)
                .Select(rc => rc.ClaimValue!)
                .ToListAsync();

        public async Task AsignarPermisosAGrupoAsync(string roleId, IEnumerable<string> permisos)
        {
            // Sólo se aceptan patentes que existan en el catálogo (evita inyectar permisos inventados).
            var nuevos = permisos.Where(CatalogoPermisos.Existe)
                                 .Distinct(StringComparer.OrdinalIgnoreCase)
                                 .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var actuales = await _context.RoleClaims
                .Where(rc => rc.RoleId == roleId && rc.ClaimType == Permisos.ClaimType)
                .ToListAsync();

            _context.RoleClaims.RemoveRange(actuales.Where(a => !nuevos.Contains(a.ClaimValue!)));

            var yaAsignados = actuales.Select(a => a.ClaimValue!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var permiso in nuevos.Where(n => !yaAsignados.Contains(n)))
            {
                _context.RoleClaims.Add(new IdentityRoleClaim<string>
                {
                    RoleId = roleId,
                    ClaimType = Permisos.ClaimType,
                    ClaimValue = permiso
                });
            }

            await _context.SaveChangesAsync();
            _cache.Clear();
        }
    }
}
