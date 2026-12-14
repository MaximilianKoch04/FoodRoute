using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Models.Domain;
using Proyecto.Services;

namespace Proyecto.Tests
{
    /// <summary>
    /// Levanta la aplicación completa en memoria (TestServer) usando una base SQLite temporal
    /// en lugar de SQL Server, para probar los flujos de punta a punta.
    /// </summary>
    public class FoodRouteFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _conexion = new("DataSource=:memory:");

        public FoodRouteFactory() => _conexion.Open();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                var registro = services.Single(d => d.ServiceType == typeof(DbContextOptions<DBContext>));
                services.Remove(registro);
                services.AddDbContext<DBContext>((sp, opt) =>
                {
                    opt.UseSqlite(_conexion);
                    opt.AddInterceptors(sp.GetRequiredService<AuditoriaInterceptor>());
                });
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _conexion.Dispose();
        }

        public HttpClient Cliente() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        /// <summary>Lee el token antiforgery de un formulario.</summary>
        public static async Task<string> TokenAsync(HttpClient http, string url)
        {
            var html = await http.GetStringAsync(url);
            var m = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
            if (!m.Success) throw new InvalidOperationException($"No se encontró token antiforgery en {url}");
            return m.Groups[1].Value;
        }

        public static async Task<HttpResponseMessage> PostFormAsync(HttpClient http, string urlForm, string urlPost, Dictionary<string, string> datos)
        {
            datos["__RequestVerificationToken"] = await TokenAsync(http, urlForm);
            return await http.PostAsync(urlPost, new FormUrlEncodedContent(datos));
        }

        public static async Task<HttpClient> LoginAsync(FoodRouteFactory f, string usuario, string clave)
        {
            var http = f.Cliente();
            var r = await PostFormAsync(http, "/UserAuth/Login", "/UserAuth/Login",
                new() { ["Username"] = usuario, ["Password"] = clave });
            if (r.StatusCode != HttpStatusCode.Redirect)
                throw new InvalidOperationException($"Login de {usuario} falló ({r.StatusCode})");
            return http;
        }
    }
}
