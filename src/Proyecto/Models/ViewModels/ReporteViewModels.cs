namespace Proyecto.Models.ViewModels
{
    public class ProductoVendidoVM
    {
        public string Producto { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal Importe { get; set; }
    }

    public class PedidosMesVM
    {
        public int Mes { get; set; }
        public string NombreMes { get; set; } = "";
        public int Registrados { get; set; }
        public int Entregados { get; set; }
        public int Cancelados { get; set; }
        public decimal Facturado { get; set; }
    }

    public class MermaMotivoVM
    {
        public string Motivo { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal ValorPerdido { get; set; }
    }

    public class ProductoCriticoVM
    {
        public string Producto { get; set; } = "";
        public int Stock { get; set; }
        public int StockMinimo { get; set; }
        public int LotesPorVencer { get; set; }
        public DateTime? ProximoVencimiento { get; set; }
    }
}
