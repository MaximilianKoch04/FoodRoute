using System;
using Proyecto.Models.Emuns;

namespace Proyecto.Strategies
{
    /// <summary>
    /// Productos frescos / que requieren frío: vida útil corta.
    /// Se consideran "próximos a vencer" cuando les quedan 3 días o menos.
    /// </summary>
    public class EstadoFrescosStrategy : IEvaluadorEstadoStrategy
    {
        public const int DiasAlerta = 3;

        public EstadoLote EvaluarEstado(DateTime fechaVencimiento, DateTime? hoy = null)
        {
            var diasRestantes = (fechaVencimiento.Date - (hoy ?? DateTime.Today).Date).TotalDays;

            if (diasRestantes < 0) return EstadoLote.Vencido;
            if (diasRestantes <= DiasAlerta) return EstadoLote.ProximoAVencer;
            return EstadoLote.Disponible;
        }
    }
}
