using System;
using Proyecto.Models.Emuns;

namespace Proyecto.Strategies
{
    /// <summary>
    /// Productos secos / de larga duración (no requieren frío).
    /// Se consideran "próximos a vencer" con 15 días o menos, porque su rotación es más lenta.
    /// </summary>
    public class EstadoCongeladosStrategy : IEvaluadorEstadoStrategy
    {
        public const int DiasAlerta = 15;

        public EstadoLote EvaluarEstado(DateTime fechaVencimiento, DateTime? hoy = null)
        {
            var diasRestantes = (fechaVencimiento.Date - (hoy ?? DateTime.Today).Date).TotalDays;

            if (diasRestantes < 0) return EstadoLote.Vencido;
            if (diasRestantes <= DiasAlerta) return EstadoLote.ProximoAVencer;
            return EstadoLote.Disponible;
        }
    }
}
