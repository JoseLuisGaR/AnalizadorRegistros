using System.Text;

namespace OrdenamientoBench.Util;

/// <summary>Fila leída de un CSV con su número de línea (para mensajes de error útiles).</summary>
public sealed record FilaCsv(int Linea, string[] Campos);

/// <summary>Lectura y escritura de CSV (RFC 4180: comillas dobles, separador coma, UTF-8).</summary>
public static class Csv
{
    /// <summary>
    /// Lee un CSV con encabezado. Verifica el encabezado (sin distinguir mayúsculas) y el número de columnas
    /// de cada fila. Omite líneas vacías y el BOM de Excel.
    /// </summary>
    public static List<FilaCsv> Leer(string ruta, string[] encabezadoEsperado)
    {
        if (!File.Exists(ruta))
            throw new ErrorDeUso($"No existe el archivo: {ruta}");

        var filas = new List<FilaCsv>();
        using var r = new StreamReader(ruta, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string linea;
        int num = 0;
        bool encabezado = true;

        while ((linea = r.ReadLine()) is not null)
        {
            num++;
            if (string.IsNullOrWhiteSpace(linea))
                continue;

            string[] campos = Dividir(linea, num);
            if (encabezado)
            {
                ValidarEncabezado(campos, encabezadoEsperado, ruta);
                encabezado = false;
                continue;
            }
            if (campos.Length != encabezadoEsperado.Length)
                throw new ErrorDeUso(
                    $"{Path.GetFileName(ruta)}, línea {num}: se esperaban {encabezadoEsperado.Length} columnas y hay {campos.Length}");
            filas.Add(new FilaCsv(num, campos));
        }

        if (encabezado)
            throw new ErrorDeUso($"El archivo {ruta} está vacío (falta el encabezado).");
        return filas;
    }

    private static void ValidarEncabezado(string[] campos, string[] esperado, string ruta)
    {
        bool ok = campos.Length == esperado.Length;
        for (int i = 0; ok && i < esperado.Length; i++)
            ok = string.Equals(campos[i].Trim(), esperado[i], StringComparison.OrdinalIgnoreCase);
        if (!ok)
            throw new ErrorDeUso($"Encabezado inválido en {Path.GetFileName(ruta)}. Se esperaba: {string.Join(",", esperado)}");
    }

    public static string[] Dividir(string linea, int num)
    {
        var campos = new List<string>();
        var sb = new StringBuilder();
        bool comillas = false;

        for (int i = 0; i < linea.Length; i++)
        {
            char c = linea[i];
            if (comillas)
            {
                if (c == '"')
                {
                    if (i + 1 < linea.Length && linea[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else
                    {
                        comillas = false;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            else if (c == '"')
            {
                comillas = true;
            }
            else if (c == ',')
            {
                campos.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        if (comillas)
            throw new ErrorDeUso($"Línea {num}: comillas sin cerrar");
        campos.Add(sb.ToString());
        return campos.ToArray();
    }

    public static string Escapar(string campo)
    {
        campo ??= "";
        return campo.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
            ? "\"" + campo.Replace("\"", "\"\"") + "\""
            : campo;
    }

    public static void Escribir<T>(string ruta, string[] encabezado, IEnumerable<T> filas, Func<T, string[]> aCampos)
    {
        string dir = Path.GetDirectoryName(Path.GetFullPath(ruta));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        using var w = new StreamWriter(ruta, false, new UTF8Encoding(false));
        w.WriteLine(string.Join(",", encabezado.Select(Escapar)));
        foreach (T f in filas)
            w.WriteLine(string.Join(",", aCampos(f).Select(Escapar)));
    }
}
