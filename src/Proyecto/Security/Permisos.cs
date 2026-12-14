namespace Proyecto.Security
{
    /// <summary>
    /// Códigos de todas las "patentes" (permisos atómicos) del sistema.
    /// Cada acción protegida de un controlador usa uno de estos códigos con [Permiso(...)].
    /// Los grupos (roles) guardan las patentes que tienen asignadas en AspNetRoleClaims
    /// con ClaimType = "Permiso".
    /// </summary>
    public static class Permisos
    {
        public const string ClaimType = "Permiso";

        // --- Pedidos (CORE) ---
        public const string PedidosVer = "Pedidos.Ver";
        public const string PedidosCrear = "Pedidos.Crear";
        public const string PedidosModificar = "Pedidos.Modificar";
        public const string PedidosConfirmar = "Pedidos.Confirmar";
        public const string PedidosActualizarEstado = "Pedidos.ActualizarEstado";
        public const string PedidosCancelar = "Pedidos.Cancelar";

        // --- Clientes ---
        public const string ClientesVer = "Clientes.Ver";
        public const string ClientesGestionar = "Clientes.Gestionar";

        // --- Catálogo de productos ---
        public const string ProductosVer = "Productos.Ver";
        public const string ProductosGestionar = "Productos.Gestionar";

        // --- Inventario / Lotes ---
        public const string InventarioVer = "Inventario.Ver";
        public const string InventarioIngresar = "Inventario.Ingresar";
        public const string InventarioBaja = "Inventario.Baja";

        // --- Proveedores ---
        public const string ProveedoresVer = "Proveedores.Ver";
        public const string ProveedoresGestionar = "Proveedores.Gestionar";

        // --- Reportes ---
        public const string ReportesVer = "Reportes.Ver";

        // --- Seguridad / Administración ---
        public const string UsuariosGestionar = "Seguridad.Usuarios";
        public const string RolesGestionar = "Seguridad.Grupos";
        public const string AuditoriaVer = "Seguridad.Auditoria";
        public const string ResguardoGestionar = "Seguridad.Resguardo";
    }
}
