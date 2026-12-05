using System.Globalization;
using System.Text;

namespace BackendAba.Services;

/// <summary>
/// La forma de un nombre con la que se comparan productos y proveedores: sin espacios al inicio ni al
/// final, con espacios repetidos juntados, sin acentos y en minúsculas. «Maíz  Quebrado» y «maiz quebrado»
/// son el mismo nombre.
/// </summary>
public static class NameNormalizer
{
    public static string Normalize(string name)
    {
        var collapsed = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var builder = new StringBuilder(collapsed.Length);

        foreach (var character in collapsed.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
