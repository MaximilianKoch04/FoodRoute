using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;

namespace Proyecto.Services
{
    public class FiltroAuditoria
    {
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }
        public string? Usuario { get; set; }
        public string? Entidad { get; set; }
        public string? Accion { get; set; }
        public string? EntidadId { get; set; }
        public int Pagina { get; set; } = 1;
    }

    public interface IAuditoriaService
    {
        Task RegistrarEventoAsync(string usuario, string accion, string entidad, string? entidadId, string? detalle);
        Task<(List<Auditoria> Registros, int Total)> BuscarAsync(FiltroAuditoria filtro, int tamPagina = 50);
        Task<Auditoria?> ObtenerAsync(long id);
        Task<List<Auditoria>> TrazabilidadPedidoAsync(int idPedido);
        Task<List<string>> EntidadesAsync();
    }

    public class AuditoriaService : IAuditoriaService
    {
        private readonly DBContext _context;
        private readonly IHttpContextAccessor _http;

        public AuditoriaService(DBContext context, IHttpContextAccessor http)
        {
            _context = context;
            _http = http;
        }

        public async Task RegistrarEventoAsync(string usuario, string accion, string entidad, string? entidadId, string? detalle)
        {
            _context.Auditorias.Add(new Auditoria
            {
                Fecha = DateTime.Now,
                Usuario = string.IsNullOrWhiteSpace(usuario) ? "Desconocido" : usuario,
                Accion = accion,
                Entidad = entidad,
                EntidadId = entidadId,
                Detalle = detalle?.Length > 500 ? detalle[..500] : detalle,
                DireccionIp = _http.HttpContext?.Connection?.RemoteIpAddress?.ToString()
            });
            await _context.SaveChangesAsync();
        }

        public async Task<(List<Auditoria> Registros, int Total)> BuscarAsync(FiltroAuditoria filtro, int tamPagina = 50)
        {
            var q = _context.Auditorias.AsNoTracking().AsQueryable();

            if (filtro.Desde.HasValue) q = q.Where(a => a.Fecha >= filtro.Desde.Value.Date);
            if (filtro.Hasta.HasValue) q = q.Where(a => a.Fecha < filtro.Hasta.Value.Date.AddDays(1));
            if (!string.IsNullOrWhiteSpace(filtro.Usuario)) q = q.Where(a => a.Usuario.Contains(filtro.Usuario));
            if (!string.IsNullOrWhiteSpace(filtro.Entidad)) q = q.Where(a => a.Entidad == filtro.Entidad);
            if (!string.IsNullOrWhiteSpace(filtro.Accion)) q = q.Where(a => a.Accion == filtro.Accion);
            if (!string.IsNullOrWhiteSpace(filtro.EntidadId)) q = q.Where(a => a.EntidadId == filtro.EntidadId);

            var total = await q.CountAsync();
            var pagina = Math.Max(1, filtro.Pagina);
            var registros = await q.OrderByDescending(a => a.Fecha).ThenByDescending(a => a.Id)
                                   .Skip((pagina - 1) * tamPagina).Take(tamPagina)
                                   .ToListAsync();
            return (registros, total);
        }

        public Task<Auditoria?> ObtenerAsync(long id) =>
            _context.Auditorias.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);

        /// <summary>
        /// Historia completa de un pedido: la cabecera y todas sus líneas, desde el alta hasta hoy.
        /// </summary>
        public async Task<List<Auditoria>> TrazabilidadPedidoAsync(int idPedido)
        {
            var id = idPedido.ToString();
            var lineas = await _context.LineasDePedido.Where(l => l.PedidoId == idPedido)
                                       .Select(l => l.Id.ToString()).ToListAsync();

            // Las líneas que ya fueron borradas (modificación del pedido) no están en la tabla,
            // pero su registro de auditoría guarda el PedidoId en el JSON.
            var patron1 = $"\"PedidoId\":{idPedido},";
            var patron2 = $"\"PedidoId\":{idPedido}}}";

            return await _context.Auditorias.AsNoTracking()
                .Where(a => (a.Entidad == nameof(Pedido) && a.EntidadId == id)
                         || (a.Entidad == nameof(LineaDePedido) &&
                             (lineas.Contains(a.EntidadId!)
                              || (a.ValoresAnteriores != null && (a.ValoresAnteriores.Contains(patron1) || a.ValoresAnteriores.Contains(patron2)))
                              || (a.ValoresNuevos != null && (a.ValoresNuevos.Contains(patron1) || a.ValoresNuevos.Contains(patron2))))))
                .OrderBy(a => a.Fecha).ThenBy(a => a.Id)
                .ToListAsync();
        }

        public Task<List<string>> EntidadesAsync() =>
            _context.Auditorias.Select(a => a.Entidad).Distinct().OrderBy(e => e).ToListAsync();
    }
}
