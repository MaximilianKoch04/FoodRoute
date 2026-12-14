using System.Net;
using System.Net.Mail;

namespace Proyecto.Services
{
    public interface ICorreoService
    {
        /// <returns>true si se envió por SMTP; false si quedó guardado en la carpeta local (modo desarrollo).</returns>
        Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml);
    }

    /// <summary>
    /// Envía correos por SMTP si está configurada la sección "Smtp" en appsettings.json.
    /// Si no hay servidor configurado (entorno académico / desarrollo), guarda el correo
    /// como archivo .html en App_Data/Correos para poder abrirlo y seguir el enlace.
    /// </summary>
    public class CorreoService : ICorreoService
    {
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<CorreoService> _logger;

        public CorreoService(IConfiguration config, IWebHostEnvironment env, ILogger<CorreoService> logger)
        {
            _config = config;
            _env = env;
            _logger = logger;
        }

        public async Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoHtml)
        {
            var host = _config["Smtp:Host"];
            if (!string.IsNullOrWhiteSpace(host))
            {
                using var cliente = new SmtpClient(host, int.TryParse(_config["Smtp:Puerto"], out var p) ? p : 587)
                {
                    EnableSsl = !bool.TryParse(_config["Smtp:Ssl"], out var ssl) || ssl,
                    Credentials = new NetworkCredential(_config["Smtp:Usuario"], _config["Smtp:Clave"])
                };
                var mensaje = new MailMessage(_config["Smtp:Remitente"] ?? _config["Smtp:Usuario"]!, destinatario, asunto, cuerpoHtml)
                {
                    IsBodyHtml = true
                };
                await cliente.SendMailAsync(mensaje);
                return true;
            }

            var carpeta = Path.Combine(_env.ContentRootPath, "App_Data", "Correos");
            Directory.CreateDirectory(carpeta);
            var archivo = Path.Combine(carpeta, $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.html");
            await File.WriteAllTextAsync(archivo,
                $"<p><b>Para:</b> {WebUtility.HtmlEncode(destinatario)}<br><b>Asunto:</b> {WebUtility.HtmlEncode(asunto)}</p><hr>{cuerpoHtml}");
            _logger.LogInformation("SMTP no configurado: correo guardado en {Archivo}", archivo);
            return false;
        }
    }
}
