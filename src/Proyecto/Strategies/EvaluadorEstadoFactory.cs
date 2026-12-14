using Proyecto.Models.Domain;
using Proyecto.Models.Emuns;

namespace Proyecto.Strategies
{
    // =====================================================================
    // PATRÓN FACTORY (Creacional)
    // Centraliza la decisión de QUÉ estrategia crear según el producto.
    // Los controladores y servicios ya no hacen "new EstadoFrescosStrategy()":
    // le piden la estrategia a la fábrica. Si mañana aparece otra categoría
    // (ej. congelados a -18°C) sólo se toca esta clase.
    // =====================================================================
    public static class EvaluadorEstadoFactory
    {
        public static IEvaluadorEstadoStrategy CrearPara(Producto producto) =>
            producto.RequiereFrio
                ? new EstadoFrescosStrategy()
                : new EstadoCongeladosStrategy();

        /// <summary>
        /// Recalcula el estado de un lote. Los lotes Agotados, Descartados o En Inspección
        /// no cambian por fecha (ya salieron del circuito de venta).
        /// </summary>
        public static void ActualizarEstado(Lote lote, DateTime? hoy = null)
        {
            if (lote.Estado is EstadoLote.Agotado or EstadoLote.Descartado or EstadoLote.EnInspeccion) return;
            if (lote.StockActualLote == 0) { lote.Estado = EstadoLote.Agotado; return; }

            lote.Estado = CrearPara(lote.Producto).EvaluarEstado(lote.FechaVencimiento, hoy);
        }
    }
}
