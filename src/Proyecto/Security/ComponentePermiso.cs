namespace Proyecto.Security
{
    // =====================================================================
    // PATRÓN COMPOSITE (Estructural)
    // ---------------------------------------------------------------------
    // Componente: ComponentePermiso (abstracto)
    // Hoja:       Patente  -> un permiso atómico (ej. "Pedidos.Crear")
    // Compuesto:  Familia  -> agrupa patentes y/o otras familias (ej. "Pedidos")
    //
    // El cliente (pantalla de grupos, autorización, menú) trata a una patente
    // y a una familia completa de la misma forma: puede preguntar si
    // "Contiene" un permiso o pedir todas sus patentes sin importar la
    // profundidad del árbol.
    // =====================================================================
    public abstract class ComponentePermiso
    {
        protected ComponentePermiso(string codigo, string nombre)
        {
            Codigo = codigo;
            Nombre = nombre;
        }

        public string Codigo { get; }
        public string Nombre { get; }

        public abstract bool EsFamilia { get; }
        public abstract IReadOnlyList<ComponentePermiso> Hijos { get; }

        /// <summary>Indica si este componente es o contiene el permiso indicado.</summary>
        public abstract bool Contiene(string codigo);

        /// <summary>Devuelve todas las patentes (hojas) que cuelgan de este componente.</summary>
        public abstract IEnumerable<Patente> ObtenerPatentes();
    }

    public class Patente : ComponentePermiso
    {
        public Patente(string codigo, string nombre) : base(codigo, nombre) { }

        public override bool EsFamilia => false;
        public override IReadOnlyList<ComponentePermiso> Hijos => Array.Empty<ComponentePermiso>();

        public override bool Contiene(string codigo) =>
            string.Equals(Codigo, codigo, StringComparison.OrdinalIgnoreCase);

        public override IEnumerable<Patente> ObtenerPatentes()
        {
            yield return this;
        }
    }

    public class Familia : ComponentePermiso
    {
        private readonly List<ComponentePermiso> _hijos = new();

        public Familia(string codigo, string nombre) : base(codigo, nombre) { }

        public override bool EsFamilia => true;
        public override IReadOnlyList<ComponentePermiso> Hijos => _hijos;

        public Familia Agregar(ComponentePermiso componente)
        {
            if (componente == this || (componente is Familia f && f.Contiene(Codigo)))
                throw new InvalidOperationException("No se puede agregar una familia dentro de sí misma (referencia circular).");

            _hijos.Add(componente);
            return this;
        }

        public void Quitar(ComponentePermiso componente) => _hijos.Remove(componente);

        public override bool Contiene(string codigo) =>
            string.Equals(Codigo, codigo, StringComparison.OrdinalIgnoreCase)
            || _hijos.Any(h => h.Contiene(codigo));

        public override IEnumerable<Patente> ObtenerPatentes() =>
            _hijos.SelectMany(h => h.ObtenerPatentes());
    }
}
