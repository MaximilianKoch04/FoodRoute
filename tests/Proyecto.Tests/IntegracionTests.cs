using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;
using Proyecto.Models.Enums;
using Proyecto.Repositories.Abstract;
using Proyecto.Security;
using Proyecto.Services;

namespace Proyecto.Tests
{
    /// <summary>
    /// Pruebas de integración / validación: seguridad (grupos y permisos), auditoría y
    /// el ciclo de vida completo del pedido (requerimiento CORE) contra la aplicación real.
    /// </summary>
    public class IntegracionTests : IClassFixture<FoodRouteFactory>
    {
        private const string Admin = "Maxi.Koch";
        private const string ClaveAdmin = "Admin2468$";
        private readonly FoodRouteFactory _f;

        public IntegracionTests(FoodRouteFactory f) => _f = f;

        private async Task<ApplicationUser> CrearUsuarioAsync(string nombre, params string[] grupos)
        {
            using var scope = _f.Services.CreateScope();
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var u = await um.FindByNameAsync(nombre);
            if (u != null) return u;
            u = new ApplicationUser { UserName = nombre, Email = $"{nombre}@test.com", Nombre_completo = nombre, EmailConfirmed = true };
            var r = await um.CreateAsync(u, "Clave1234");
            Assert.True(r.Succeeded, string.Join(",", r.Errors.Select(e => e.Description)));
            if (grupos.Length > 0) await um.AddToRolesAsync(u, grupos);
            return u;
        }

        // ------------------------- SEGURIDAD -------------------------

        [Fact]
        public async Task SinSesion_RedirigeAlLogin()
        {
            var r = await _f.Cliente().GetAsync("/Pedido");
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Contains("/UserAuth/Login", r.Headers.Location!.ToString());
        }

        [Fact]
        public async Task LoginCorrecto_SeAudita_YLoginFallido_Tambien()
        {
            await FoodRouteFactory.LoginAsync(_f, Admin, ClaveAdmin);

            var http = _f.Cliente();
            var r = await FoodRouteFactory.PostFormAsync(http, "/UserAuth/Login", "/UserAuth/Login",
                new() { ["Username"] = Admin, ["Password"] = "incorrecta" });
            Assert.Equal(HttpStatusCode.OK, r.StatusCode); // vuelve a mostrar el formulario con error

            using var scope = _f.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DBContext>();
            Assert.True(await db.Auditorias.AnyAsync(a => a.Accion == AccionesAuditoria.Login && a.Usuario == Admin));
            Assert.True(await db.Auditorias.AnyAsync(a => a.Accion == AccionesAuditoria.LoginFallido && a.Usuario == Admin));
        }

        [Fact]
        public async Task Vendedor_NoPuedeEntrarASeguridad_PeroSiAPedidos()
        {
            await CrearUsuarioAsync("vendedor1", LoadDataBase.GrupoVendedor);
            var http = await FoodRouteFactory.LoginAsync(_f, "vendedor1", "Clave1234");

            var pedidos = await http.GetAsync("/Pedido");
            Assert.Equal(HttpStatusCode.OK, pedidos.StatusCode);

            foreach (var url in new[] { "/Usuario", "/Grupo", "/Auditoria", "/Resguardo" })
            {
                var r = await http.GetAsync(url);
                Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
                Assert.Contains("AccesoDenegado", r.Headers.Location!.ToString());
            }
        }

        [Fact]
        public async Task Admin_CreaGrupoConPermisos_YAlAsignarloElUsuarioObtieneAcceso()
        {
            var empleado = await CrearUsuarioAsync("auditor1"); // sin grupos
            var admin = await FoodRouteFactory.LoginAsync(_f, Admin, ClaveAdmin);

            // 1) Antes de tener grupo no puede ver la auditoría
            var http = await FoodRouteFactory.LoginAsync(_f, "auditor1", "Clave1234");
            Assert.Equal(HttpStatusCode.Redirect, (await http.GetAsync("/Auditoria")).StatusCode);

            // 2) El administrador crea el grupo "Auditores" con el permiso de auditoría
            var crear = await FoodRouteFactory.PostFormAsync(admin, "/Grupo/Crear", "/Grupo/Crear",
                new() { ["Nombre"] = "Auditores", ["PermisosSeleccionados"] = Permisos.AuditoriaVer });
            Assert.Equal(HttpStatusCode.Redirect, crear.StatusCode);

            string idGrupo;
            using (var scope = _f.Services.CreateScope())
            {
                var rm = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                idGrupo = (await rm.FindByNameAsync("Auditores"))!.Id;
            }

            // 3) Le asigna DOS grupos al usuario (Auditores + Vendedor)
            string idVendedor;
            using (var scope = _f.Services.CreateScope())
                idVendedor = (await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().FindByNameAsync(LoadDataBase.GrupoVendedor))!.Id;

            var form = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("__RequestVerificationToken", await FoodRouteFactory.TokenAsync(admin, $"/Usuario/Editar/{empleado.Id}")),
                new KeyValuePair<string, string>("Id", empleado.Id),
                new KeyValuePair<string, string>("NombreCompleto", "Auditor Uno"),
                new KeyValuePair<string, string>("UserName", "auditor1"),
                new KeyValuePair<string, string>("Email", "auditor1@test.com"),
                new KeyValuePair<string, string>("Habilitado", "true"),
                new KeyValuePair<string, string>("GruposSeleccionados", idGrupo),
                new KeyValuePair<string, string>("GruposSeleccionados", idVendedor),
            });
            var editar = await admin.PostAsync("/Usuario/Editar", form);
            Assert.Equal(HttpStatusCode.Redirect, editar.StatusCode);

            // 4) Ahora sí tiene acceso (los permisos se leen de la base en cada request)
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/Auditoria")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/Pedido/Crear")).StatusCode);

            using (var scope = _f.Services.CreateScope())
            {
                var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var roles = await um.GetRolesAsync((await um.FindByNameAsync("auditor1"))!);
                Assert.Equal(2, roles.Count);
            }
        }

        [Fact]
        public async Task NoSePuedeEliminarElGrupoAdministrador()
        {
            var admin = await FoodRouteFactory.LoginAsync(_f, Admin, ClaveAdmin);
            string id;
            using (var scope = _f.Services.CreateScope())
                id = (await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().FindByNameAsync(LoadDataBase.GrupoAdministrador))!.Id;

            await FoodRouteFactory.PostFormAsync(admin, "/Grupo", $"/Grupo/Eliminar/{id}", new());

            using var s = _f.Services.CreateScope();
            Assert.NotNull(await s.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().FindByNameAsync(LoadDataBase.GrupoAdministrador));
        }

        [Fact]
        public async Task TodasLasPantallasDelAdministradorResponden()
        {
            var admin = await FoodRouteFactory.LoginAsync(_f, Admin, ClaveAdmin);
            var urls = new[]
            {
                "/", "/Pedido", "/Pedido/Crear", "/Cliente", "/Cliente/Crear", "/Producto", "/Producto/Crear",
                "/Lote", "/Lote/Crear", "/Lote/Mermas", "/Proveedor", "/Proveedor/Crear",
                "/Reporte", "/Reporte/ProductosMasVendidos", "/Reporte/PedidosPorMes", "/Reporte/Mermas",
                "/Usuario", "/Usuario/Crear", "/Grupo", "/Grupo/Crear", "/Auditoria", "/Auditoria/Sesiones",
                "/Resguardo", "/UserAuth/CambiarClave"
            };
            foreach (var url in urls)
            {
                var r = await admin.GetAsync(url);
                Assert.True(r.StatusCode == HttpStatusCode.OK, $"{url} devolvió {(int)r.StatusCode}");
            }
        }

        // ------------------------- PEDIDO (CORE) -------------------------

        [Fact]
        public async Task CicloDeVidaCompleto_FEFO_Auditoria_YCancelacionDevuelveStock()
        {
            using var scope = _f.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<DBContext>();
            var pedidos = sp.GetRequiredService<IPedidoService>();

            var cliente = await db.Clientes.FirstAsync(c => c.EstadoCuenta == EstadoCliente.ACTIVO);
            var producto = new Producto { Nombre = "Producto FEFO " + Guid.NewGuid().ToString("N")[..6], PrecioBase = 10m, RequiereFrio = false };
            db.Productos.Add(producto);
            await db.SaveChangesAsync();

            // Dos lotes: el que vence ANTES debe usarse primero (First Expired, First Out)
            var loteViejo = new Lote { CodigoLote = "A", IdProducto = producto.IdProducto, Producto = producto, StockActualLote = 5, FechaIngreso = DateTime.Now, FechaVencimiento = DateTime.Today.AddDays(20), Estado = EstadoLote.Disponible };
            var loteNuevo = new Lote { CodigoLote = "B", IdProducto = producto.IdProducto, Producto = producto, StockActualLote = 10, FechaIngreso = DateTime.Now, FechaVencimiento = DateTime.Today.AddDays(40), Estado = EstadoLote.Disponible };
            db.Lotes.AddRange(loteViejo, loteNuevo);
            await db.SaveChangesAsync();

            // CUD-01: crear (PENDIENTE). RN-02: el stock todavía no se descuenta
            var creado = await pedidos.CrearAsync(cliente.Idcliente, MediosDePago.EFECTIVO, null, null, new[] { new ItemPedido(producto.IdProducto, 8) }, null);
            Assert.True(creado.Exito, creado.MensajeCompleto);
            var id = creado.Id!.Value;
            db.ChangeTracker.Clear();
            Assert.Equal(15, await db.Lotes.Where(l => l.IdProducto == producto.IdProducto).SumAsync(l => l.StockActualLote));
            Assert.Equal(80m, (await db.Pedidos.FindAsync(id))!.TotalFinal);

            // Stock insuficiente: no se puede pedir más de lo disponible
            var excedido = await pedidos.CrearAsync(cliente.Idcliente, MediosDePago.EFECTIVO, null, null, new[] { new ItemPedido(producto.IdProducto, 16) }, null);
            Assert.False(excedido.Exito);

            // CUD-04 inválido: no se puede saltar de PENDIENTE a EN_REPARTO
            Assert.False((await pedidos.ActualizarEstadoAsync(id, EstadoPedido.EN_REPARTO, "HR-1")).Exito);

            // Confirmar: descuenta 5 del lote A (vence antes) y 3 del lote B
            var conf = await pedidos.ConfirmarAsync(id);
            Assert.True(conf.Exito, conf.MensajeCompleto);
            db.ChangeTracker.Clear();
            var a = await db.Lotes.FindAsync(loteViejo.IdLote);
            var b = await db.Lotes.FindAsync(loteNuevo.IdLote);
            Assert.Equal(0, a!.StockActualLote);
            Assert.Equal(EstadoLote.Agotado, a.Estado);
            Assert.Equal(7, b!.StockActualLote);
            Assert.Equal(7, (await db.Productos.FindAsync(producto.IdProducto))!.StockFisicoTotal);

            // CUD-02: ya no se puede modificar
            Assert.False((await pedidos.ModificarAsync(id, MediosDePago.EFECTIVO, null, null, new[] { new ItemPedido(producto.IdProducto, 1) })).Exito);

            // CUD-04 + RN-05: a EN_REPARTO sólo con hoja de ruta
            Assert.True((await pedidos.ActualizarEstadoAsync(id, EstadoPedido.EN_PREPARACION, null)).Exito);
            Assert.False((await pedidos.ActualizarEstadoAsync(id, EstadoPedido.EN_REPARTO, null)).Exito);

            // CUD-03: se cancela en preparación y el stock vuelve a los MISMOS lotes
            var cancel = await pedidos.CancelarAsync(id, "El cliente se arrepintió");
            Assert.True(cancel.Exito, cancel.MensajeCompleto);
            db.ChangeTracker.Clear();
            Assert.Equal(5, (await db.Lotes.FindAsync(loteViejo.IdLote))!.StockActualLote);
            Assert.Equal(10, (await db.Lotes.FindAsync(loteNuevo.IdLote))!.StockActualLote);
            Assert.Equal(EstadoPedido.CANCELADO, (await db.Pedidos.FindAsync(id))!.EstadoActual);

            // Auditoría: trazabilidad completa del pedido con valores originales
            var traza = await sp.GetRequiredService<IAuditoriaService>().TrazabilidadPedidoAsync(id);
            Assert.Contains(traza, t => t.Accion == AccionesAuditoria.Alta && t.Entidad == nameof(Pedido));
            Assert.Contains(traza, t => t.Accion == AccionesAuditoria.Modificacion && t.ValoresAnteriores!.Contains("PENDIENTE") && t.ValoresNuevos!.Contains("CONFIRMADO"));
            Assert.Contains(traza, t => t.ValoresNuevos != null && t.ValoresNuevos.Contains("CANCELADO"));
        }

        [Fact]
        public async Task RN03_ClienteDeudor_NoPuedeRegistrarPedidos()
        {
            using var scope = _f.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DBContext>();
            var deudor = await db.Clientes.FirstAsync(c => c.EstadoCuenta == EstadoCliente.DEUDOR);
            var prod = await db.Productos.FirstAsync();

            var r = await scope.ServiceProvider.GetRequiredService<IPedidoService>()
                .CrearAsync(deudor.Idcliente, MediosDePago.EFECTIVO, null, null, new[] { new ItemPedido(prod.IdProducto, 1) }, null);

            Assert.False(r.Exito);
            Assert.Contains(r.Errores, e => e.StartsWith("RN-03"));
        }

        [Fact]
        public async Task IngresoDeLoteVencido_SeRechaza_YMermaDescuentaStock()
        {
            using var scope = _f.Services.CreateScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<DBContext>();
            var inv = sp.GetRequiredService<IInventarioService>();
            var prod = await db.Productos.FirstAsync(p => p.Nombre == "Zanahoria");

            var vencido = await inv.IngresarLoteAsync(new Lote { CodigoLote = "VENC", IdProducto = prod.IdProducto, StockActualLote = 10, FechaVencimiento = DateTime.Today });
            Assert.False(vencido.Exito);
            Assert.Contains("A2", vencido.MensajeCompleto);

            var ok = await inv.IngresarLoteAsync(new Lote { CodigoLote = "Z-" + Guid.NewGuid().ToString("N")[..5], IdProducto = prod.IdProducto, StockActualLote = 30, FechaVencimiento = DateTime.Today.AddDays(30) });
            Assert.True(ok.Exito, ok.MensajeCompleto);
            var stockAntes = (await db.Productos.AsNoTracking().FirstAsync(p => p.IdProducto == prod.IdProducto)).StockFisicoTotal;

            Assert.False((await inv.RegistrarBajaAsync(ok.Id!.Value, 31, MotivoBaja.RoturaTraslado, null, "test")).Exito); // A1: más de lo que hay
            Assert.True((await inv.RegistrarBajaAsync(ok.Id!.Value, 4, MotivoBaja.RoturaTraslado, "cajón roto", "test")).Exito);

            var stockDespues = (await db.Productos.AsNoTracking().FirstAsync(p => p.IdProducto == prod.IdProducto)).StockFisicoTotal;
            Assert.Equal(stockAntes - 4, stockDespues);
            Assert.True(await db.BajasPorMerma.AnyAsync(b => b.IdLote == ok.Id && b.CantidadDescontada == 4));

            // El reporte de mermas cruza la baja con su lote y producto (antes fallaba: FK mal mapeada)
            var mermas = await sp.GetRequiredService<IReporteService>().MermasPorMotivoAsync(DateTime.Today.AddDays(-1), DateTime.Today);
            var rotura = Assert.Single(mermas, m => m.Motivo == ReporteService.NombreMotivo(MotivoBaja.RoturaTraslado));
            Assert.True(rotura.Cantidad >= 4);
            Assert.Equal(rotura.Cantidad * prod.PrecioBase, rotura.ValorPerdido);
        }
    }
}
