using System;
using Proyecto.Models.Emuns;

namespace Proyecto.Strategies
{
    // =====================================================================
    // PATRÓN STRATEGY (Comportamiento)
    // Cada estrategia encapsula una regla distinta para decidir si un lote
    // está Disponible, Próximo a Vencer o Vencido según el tipo de producto.
    // =====================================================================
    public interface IEvaluadorEstadoStrategy
    {
        /// <param name="fechaVencimiento">Fecha impresa en el lote.</param>
        /// <param name="hoy">Fecha de referencia (si es null se usa la fecha actual). Permite probar la regla.</param>
        EstadoLote EvaluarEstado(DateTime fechaVencimiento, DateTime? hoy = null);
    }
}
