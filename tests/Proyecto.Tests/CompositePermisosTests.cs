using Proyecto.Security;

namespace Proyecto.Tests
{
    public class CompositePermisosTests
    {
        [Fact]
        public void Familia_ContienePatentesDeSusHijosEnCualquierNivel()
        {
            var raiz = new Familia("A", "A").Agregar(new Familia("B", "B").Agregar(new Patente("p1", "P1")));
            Assert.True(raiz.Contiene("p1"));
            Assert.False(raiz.Contiene("p2"));
            Assert.Single(raiz.ObtenerPatentes());
        }

        [Fact]
        public void Familia_NoPermiteReferenciaCircular()
        {
            var a = new Familia("A", "A");
            var b = new Familia("B", "B");
            a.Agregar(b);
            Assert.Throws<InvalidOperationException>(() => b.Agregar(a));
        }

        [Fact]
        public void Catalogo_TieneTodasLasPatentesDeclaradas()
        {
            var codigos = typeof(Permisos).GetFields()
                .Where(f => f.IsLiteral && f.Name != nameof(Permisos.ClaimType))
                .Select(f => (string)f.GetRawConstantValue()!)
                .ToList();

            Assert.All(codigos, c => Assert.True(CatalogoPermisos.Existe(c), $"Falta {c} en el catálogo"));
            Assert.Equal(codigos.Count, CatalogoPermisos.TodasLasPatentes().Count());
        }
    }
}
