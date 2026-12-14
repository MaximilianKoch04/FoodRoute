namespace Proyecto.Services
{
    /// <summary>Resultado de una operación de negocio: éxito o lista de errores para mostrar al usuario.</summary>
    public class Resultado
    {
        public bool Exito => Errores.Count == 0;
        public List<string> Errores { get; } = new();
        public string Mensaje { get; set; } = string.Empty;
        public int? Id { get; set; }

        public static Resultado Ok(string mensaje = "", int? id = null) => new() { Mensaje = mensaje, Id = id };

        public static Resultado Error(params string[] errores)
        {
            var r = new Resultado();
            r.Errores.AddRange(errores);
            return r;
        }

        public string MensajeCompleto => Exito ? Mensaje : string.Join(" ", Errores);
    }
}
