using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Emuns;
using Proyecto.Models.Enums;
using Proyecto.Security;
using Proyecto.Services;
using Proyecto.Strategies;

namespace Proyecto.Models.Domain
{
    public static class LoadDataBase
    {
        public const string GrupoAdministrador = "Administrador";
        public const string GrupoVendedor = "Vendedor";
        public const string GrupoDeposito = "Encargado de Depósito";

        /// <summary>Permisos con los que nace cada grupo predefinido (luego el administrador los puede cambiar).</summary>
        public static readonly Dictionary<string, string[]> PermisosIniciales = new()
        {
            [GrupoAdministrador] = CatalogoPermisos.TodasLasPatentes().Select(p => p.Codigo).ToArray(),
            [GrupoVendedor] = new[]
            {
                Permisos.PedidosVer, Permisos.PedidosCrear, Permisos.PedidosModificar,
                Permisos.PedidosConfirmar, Permisos.PedidosCancelar,
                Permisos.ClientesVer, Permisos.ClientesGestionar,
                Permisos.ProductosVer, Permisos.InventarioVer, Permisos.ReportesVer
            },
            [GrupoDeposito] = new[]
            {
                Permisos.PedidosVer, Permisos.PedidosActualizarEstado,
                Permisos.ProductosVer, Permisos.InventarioVer, Permisos.InventarioIngresar, Permisos.InventarioBaja,
                Permisos.ProveedoresVer
            }
        };

        public static async Task CargarDatos(DBContext context,
                                             UserManager<ApplicationUser> usuarioManager,
                                             RoleManager<IdentityRole> roleManager,
                                             IPermisoService permisoService,
                                             IInventarioService inventario)
        {
            // ===== 1. GRUPOS (roles) Y SUS PERMISOS =====
            // Compatibilidad con bases creadas con la versión anterior ("Admin" / "Usuario").
            await RenombrarGrupoAsync(roleManager, "Admin", GrupoAdministrador);
            await RenombrarGrupoAsync(roleManager, "Usuario", GrupoDeposito);

            foreach (var (grupo, permisos) in PermisosIniciales)
            {
                var rol = await roleManager.FindByNameAsync(grupo);
                if (rol == null)
                {
                    rol = new IdentityRole(grupo);
                    await roleManager.CreateAsync(rol);
                }

                var actuales = await permisoService.ObtenerPermisosDeGrupoAsync(rol.Id);

                // El Administrador siempre conserva todos los permisos (evita quedar sin acceso a Seguridad).
                // Los demás grupos sólo se inicializan la primera vez.
                if (grupo == GrupoAdministrador || actuales.Count == 0)
                {
                    await permisoService.AsignarPermisosAGrupoAsync(rol.Id,
                        grupo == GrupoAdministrador ? permisos.Union(actuales) : permisos);
                }
            }

            // ===== 2. USUARIO ADMINISTRADOR INICIAL =====
            if (!usuarioManager.Users.Any())
            {
                var usuario = new ApplicationUser
                {
                    Nombre_completo = "Maximiliano Koch",
                    UserName = "Maxi.Koch",
                    Email = "maxi.koch@gmail.com",
                    EmailConfirmed = true,
                };

                var resultado = await usuarioManager.CreateAsync(usuario, "Admin2468$");
                if (resultado.Succeeded)
                {
                    await usuarioManager.AddToRoleAsync(usuario, GrupoAdministrador);
                }
            }

            // ===== 3. PROVEEDORES =====
            if (!context.Proveedores.Any())
            {
                context.Proveedores.AddRange(
                    new Proveedor { Nombre = "Lautaro Berca", RazonSocial = "Huerta El Sol S.R.L.", Cuit = "20-12345678-9", Telefono = "3415453617" },
                    new Proveedor { Nombre = "Juan Cruz Bocadi", RazonSocial = "Granja La Orgánica S.A.", Cuit = "20-98765432-1", Telefono = "3415894267" },
                    new Proveedor { Nombre = "Pedro Lopez", RazonSocial = "Granja del Sol", Cuit = "20-73335367-1", Telefono = "3414623589" },
                    new Proveedor { Nombre = "Carlos López", RazonSocial = "Verduras Del Sur", Cuit = "20-73335368-5", Telefono = "3414624589" });
                await context.SaveChangesAsync();
            }

            // ===== 4. PRODUCTOS (el stock arranca en 0: lo dan los lotes) =====
            if (!context.Productos.Any())
            {
                context.Productos.AddRange(
                    new Producto { Nombre = "Lechuga", Categoria = "Verduras de hoja", PrecioBase = 50.00m, RequiereFrio = false, StockMinimo = 30 },
                    new Producto { Nombre = "Tomate", Categoria = "Hortalizas", PrecioBase = 80.00m, RequiereFrio = false, StockMinimo = 40 },
                    new Producto { Nombre = "Zanahoria", Categoria = "Hortalizas", PrecioBase = 40.00m, RequiereFrio = false, StockMinimo = 40 },
                    new Producto { Nombre = "Milanesas Soja", Categoria = "Elaborados", PrecioBase = 120.00m, RequiereFrio = true, StockMinimo = 10 });
                await context.SaveChangesAsync();
            }

            // ===== 5. LOTES (para el algoritmo FEFO) =====
            if (!context.Lotes.Any())
            {
                var productoLechuga = context.Productos.FirstOrDefault(p => p.Nombre == "Lechuga");
                var productoTomate = context.Productos.FirstOrDefault(p => p.Nombre == "Tomate");
                var productoMilanesa = context.Productos.FirstOrDefault(p => p.Nombre == "Milanesas Soja");

                if (productoTomate != null && productoLechuga != null && productoMilanesa != null)
                {
                    context.Lotes.AddRange(
                        new Lote { CodigoLote = "LOT-TOM-001", Producto = productoTomate, StockActualLote = 150, FechaIngreso = DateTime.Now.AddDays(-2), FechaVencimiento = DateTime.Today.AddDays(25), Estado = EstadoLote.Disponible },
                        new Lote { CodigoLote = "LOT-TOM-002", Producto = productoTomate, StockActualLote = 60, FechaIngreso = DateTime.Now.AddDays(-6), FechaVencimiento = DateTime.Today.AddDays(10), Estado = EstadoLote.Disponible },
                        new Lote { CodigoLote = "LOT-LEC-045", Producto = productoLechuga, StockActualLote = 50, FechaIngreso = DateTime.Now.AddDays(-5), FechaVencimiento = DateTime.Today.AddDays(2), Estado = EstadoLote.Disponible },
                        new Lote { CodigoLote = "LOT-MIL-089", Producto = productoMilanesa, StockActualLote = 20, FechaIngreso = DateTime.Now.AddDays(-30), FechaVencimiento = DateTime.Today.AddDays(-1), Estado = EstadoLote.Disponible },
                        new Lote { CodigoLote = "LOT-MIL-090", Producto = productoMilanesa, StockActualLote = 40, FechaIngreso = DateTime.Now.AddDays(-1), FechaVencimiento = DateTime.Today.AddDays(30), Estado = EstadoLote.Disponible });
                    await context.SaveChangesAsync();
                }
            }

            // ===== 6. CLIENTES =====
            if (!context.Clientes.Any())
            {
                context.Clientes.AddRange(
                    new Cliente { RazonSocial = "Almacén Natural Rosario", Cuit = "30-71234567-8", Telefono = "3414001122", DireccionEntrega = "Bv. Oroño 1234, Rosario", EstadoCuenta = EstadoCliente.ACTIVO },
                    new Cliente { RazonSocial = "Dietética Vida Verde", Cuit = "30-70987654-3", Telefono = "3414556677", DireccionEntrega = "Córdoba 2500, Rosario", EstadoCuenta = EstadoCliente.ACTIVO },
                    new Cliente { RazonSocial = "Restaurante La Huerta", Cuit = "30-71555444-1", Telefono = "3414889900", DireccionEntrega = "Pellegrini 900, Rosario", EstadoCuenta = EstadoCliente.DEUDOR });
                await context.SaveChangesAsync();
            }

            // ===== 7. CONSISTENCIA DE INVENTARIO =====
            // Estado de cada lote según su vencimiento (Factory + Strategy) y stock total por producto.
            await inventario.ActualizarEstadosLotesAsync();
            await inventario.RecalcularStockAsync(await context.Productos.Select(p => p.IdProducto).ToListAsync());
        }

        private static async Task RenombrarGrupoAsync(RoleManager<IdentityRole> roleManager, string viejo, string nuevo)
        {
            var rol = await roleManager.FindByNameAsync(viejo);
            if (rol != null && await roleManager.FindByNameAsync(nuevo) == null)
            {
                await roleManager.SetRoleNameAsync(rol, nuevo);
                await roleManager.UpdateAsync(rol);
            }
        }
    }
}
