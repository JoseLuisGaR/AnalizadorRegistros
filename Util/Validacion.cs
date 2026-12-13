using System.Globalization;
using System.Text.RegularExpressions;

namespace OrdenamientoBench.Util;

/// <summary>Conversiones de texto con mensajes de error precisos (siempre con cultura invariante).</summary>
public static class Validacion
{
    private static readonly Regex Importe = new(@"^\d{1,8}(\.\d{1,2})?$", RegexOptions.Compiled);

    public static int Entero(string texto, string campo, int min, int max)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: valor vacío");
        if (!int.TryParse(texto.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
            throw new ErrorDeUso($"{campo}: '{texto}' no es un entero válido");
        if (v < min || v > max)
            throw new ErrorDeUso($"{campo}: {v} fuera de rango [{min}, {max}]");
        return v;
    }

    public static double Decimal(string texto, string campo, double min, double max)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: valor vacío");
        if (!double.TryParse(texto.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            || double.IsNaN(v) || v < min || v > max)
            throw new ErrorDeUso($"{campo}: '{texto}' no es un número válido en [{min}, {max}]");
        return v;
    }

    /// <summary>Convierte un importe con hasta 2 decimales a centavos (entero exacto, sin coma flotante).</summary>
    public static int Centavos(string texto, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: valor vacío");
        string t = texto.Trim();
        if (!Importe.IsMatch(t))
            throw new ErrorDeUso($"{campo}: '{texto}' debe ser un importe no negativo con hasta 2 decimales (máx. 99999999.99)");

        int punto = t.IndexOf('.');
        long c;
        if (punto < 0)
        {
            c = long.Parse(t, CultureInfo.InvariantCulture) * 100;
        }
        else
        {
            string ent = t.Substring(0, punto);
            string dec = (t.Substring(punto + 1) + "0").Substring(0, 2);
            c = long.Parse(ent, CultureInfo.InvariantCulture) * 100 + long.Parse(dec, CultureInfo.InvariantCulture);
        }
        if (c > int.MaxValue)
            throw new ErrorDeUso($"{campo}: importe demasiado grande");
        return (int)c;
    }

    public static DateOnly Fecha(string texto, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: fecha vacía");
        if (!DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateOnly f))
            throw new ErrorDeUso($"{campo}: '{texto}' no es una fecha AAAA-MM-DD válida");
        return f;
    }

    public static DateTime FechaHora(string texto, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: fecha y hora vacías");
        string[] formatos = { "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd" };
        if (!DateTime.TryParseExact(texto.Trim(), formatos, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out DateTime f))
            throw new ErrorDeUso($"{campo}: '{texto}' no es una fecha-hora válida (AAAA-MM-DDTHH:mm:ss)");
        return f;
    }

    public static string NoVacio(string texto, string campo)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ErrorDeUso($"{campo}: valor vacío");
        return texto.Trim();
    }

    public static string FormatoCentavos(long centavos) =>
        (centavos / 100m).ToString("N2", CultureInfo.InvariantCulture);
}
