namespace Proyecto.Security
{
    /// <summary>
    /// Árbol completo de permisos del sistema armado con el patrón Composite.
    /// Es la única fuente de verdad sobre qué patentes existen.
    /// </summary>
    public static class CatalogoPermisos
    {
        public static Familia Raiz { get; } = Construir();

        private static Familia Construir()
        {
            var pedidos = new Familia("Pedidos", "Pedidos (CORE)")
                .Agregar(new Patente(Permisos.PedidosVer, "Consultar pedidos"))
                .Agregar(new Patente(Permisos.PedidosCrear, "Registrar pedidos"))
                .Agregar(new Patente(Permisos.PedidosModificar, "Modificar pedidos pendientes"))
                .Agregar(new Patente(Permisos.PedidosConfirmar, "Confirmar pedidos (descuenta stock)"))
                .Agregar(new Patente(Permisos.PedidosActualizarEstado, "Actualizar estado logístico"))
                .Agregar(new Patente(Permisos.PedidosCancelar, "Cancelar pedidos"));

            var clientes = new Familia("Clientes", "Clientes")
                .Agregar(new Patente(Permisos.ClientesVer, "Consultar clientes"))
                .Agregar(new Patente(Permisos.ClientesGestionar, "Alta / baja / modificación de clientes"));

            var productos = new Familia("Productos", "Catálogo de productos")
                .Agregar(new Patente(Permisos.ProductosVer, "Consultar catálogo"))
                .Agregar(new Patente(Permisos.ProductosGestionar, "Alta / baja / modificación de productos"));

            var inventario = new Familia("Inventario", "Inventario y caducidad")
                .Agregar(new Patente(Permisos.InventarioVer, "Consultar lotes y stock"))
                .Agregar(new Patente(Permisos.InventarioIngresar, "Registrar ingreso de mercadería"))
                .Agregar(new Patente(Permisos.InventarioBaja, "Registrar bajas por merma"));

            var proveedores = new Familia("Proveedores", "Proveedores")
                .Agregar(new Patente(Permisos.ProveedoresVer, "Consultar proveedores"))
                .Agregar(new Patente(Permisos.ProveedoresGestionar, "Alta / baja / modificación de proveedores"));

            var reportes = new Familia("Reportes", "Reportes y tablero")
                .Agregar(new Patente(Permisos.ReportesVer, "Ver reportes estadísticos"));

            var seguridad = new Familia("Seguridad", "Seguridad y administración")
                .Agregar(new Patente(Permisos.UsuariosGestionar, "Gestionar usuarios"))
                .Agregar(new Patente(Permisos.RolesGestionar, "Gestionar grupos y permisos"))
                .Agregar(new Patente(Permisos.AuditoriaVer, "Ver auditoría"))
                .Agregar(new Patente(Permisos.ResguardoGestionar, "Resguardo y restauración de la base"));

            return new Familia("FoodRoute", "Todos los permisos")
                .Agregar(pedidos)
                .Agregar(clientes)
                .Agregar(productos)
                .Agregar(inventario)
                .Agregar(proveedores)
                .Agregar(reportes)
                .Agregar(seguridad);
        }

        public static IEnumerable<Patente> TodasLasPatentes() => Raiz.ObtenerPatentes();

        public static bool Existe(string codigo) =>
            TodasLasPatentes().Any(p => p.Contiene(codigo));

        public static string NombreDe(string codigo) =>
            TodasLasPatentes().FirstOrDefault(p => p.Contiene(codigo))?.Nombre ?? codigo;
    }
}
