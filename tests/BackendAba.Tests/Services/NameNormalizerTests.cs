using BackendAba.Services;

namespace BackendAba.Tests.Services;

public sealed class NameNormalizerTests
{
    [Theory]
    [InlineData("Maíz  Quebrado", "maiz quebrado")]
    [InlineData("  maiz quebrado ", "maiz quebrado")]
    [InlineData("FORRAJERÍA\tLÓPEZ", "forrajeria lopez")]
    [InlineData("Avena Rolada", "avena rolada")]
    public void Junta_espacios_quita_acentos_y_pasa_a_minusculas(string name, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(name));
    }
}
