using System.Globalization;
using OrdenamientoBench.Algoritmos;
using OrdenamientoBench.Util;

namespace AnalizadorRegistros.Dominio;

public enum Nivel
{
    DEBUG = 0,
    INFO = 1,
    WARN = 2,
    ERROR = 3
}

/// <summary>Una línea de bitácora (log) de una aplicación o servicio.</summary>
public sealed record Entrada(DateTime Marca, Nivel Nivel, string Servicio, int Codigo, int LatenciaMs, string Mensaje)
{
    /// <summary>Época de la clave de tiempo: 2000-01-01T00:00:00. Con segundos en un int de 32 bits alcanza hasta 2068.</summary>
    public static readonly DateTime Epoca = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

    public static readonly DateTime MarcaMaxima = Epoca.AddSeconds(int.MaxValue);

    /// <summary>Clave entera de tiempo (segundos desde 2000-01-01), no negativa: apta para Radix y externos.</summary>
    public int Segundos => (int)((Marca - Epoca).Ticks / TimeSpan.TicksPerSecond);
}

public static class RepositorioEntradas
{
    public static readonly string[] Encabezado = { "marca", "nivel", "servicio", "codigo", "latencia_ms", "mensaje" };

    public static Entrada[] Cargar(string ruta)
    {
        var filas = Csv.Leer(ruta, Encabezado);
        var entradas = new Entrada[filas.Count];

        for (int i = 0; i < filas.Count; i++)
        {
            FilaCsv f = filas[i];
            try
            {
                DateTime marca = Validacion.FechaHora(f.Campos[0], "marca");
                if (marca < Entrada.Epoca || marca > Entrada.MarcaMaxima)
                    throw new ErrorDeUso($"marca: {f.Campos[0]} fuera del rango admitido (2000-01-01 a {Entrada.MarcaMaxima:yyyy-MM-dd})");

                entradas[i] = new Entrada(
                    marca,
                    ParseNivel(f.Campos[1]),
                    Validacion.NoVacio(f.Campos[2], "servicio"),
                    Validacion.Entero(f.Campos[3], "codigo", 100, 599),
                    Validacion.Entero(f.Campos[4], "latencia_ms", 0, int.MaxValue),
                    f.Campos[5].Trim());
            }
            catch (ErrorDeUso e)
            {
                throw new ErrorDeUso($"{Path.GetFileName(ruta)}, línea {f.Linea}: {e.Message}");
            }
        }
        return entradas;
    }

    public static Nivel ParseNivel(string texto)
    {
        string t = Validacion.NoVacio(texto, "nivel").ToUpperInvariant();
        if (t == "WARNING")
            t = "WARN";
        if (!Enum.TryParse(t, ignoreCase: false, out Nivel n) || !Enum.IsDefined(n) || int.TryParse(t, out _))
            throw new ErrorDeUso($"nivel: '{texto}' debe ser DEBUG, INFO, WARN o ERROR");
        return n;
    }

    public static string[] ACampos(Entrada e) => new[]
    {
        e.Marca.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture), e.Nivel.ToString(), e.Servicio,
        e.Codigo.ToString(CultureInfo.InvariantCulture), e.LatenciaMs.ToString(CultureInfo.InvariantCulture), e.Mensaje
    };

    public static Dictionary<string, Criterio<Entrada>> Criterios() =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["tiempo"] = new("tiempo", Comparer<Entrada>.Create((a, b) => a.Marca.CompareTo(b.Marca)), e => e.Segundos),
            ["latencia"] = new("latencia", Comparer<Entrada>.Create((a, b) => a.LatenciaMs.CompareTo(b.LatenciaMs)), e => e.LatenciaMs),
            ["codigo"] = new("codigo", Comparer<Entrada>.Create((a, b) => a.Codigo.CompareTo(b.Codigo)), e => e.Codigo),
            ["nivel"] = new("nivel", Comparer<Entrada>.Create((a, b) => a.Nivel.CompareTo(b.Nivel)), e => (int)e.Nivel),
            ["servicio"] = new("servicio", Comparer<Entrada>.Create((a, b) => string.CompareOrdinal(a.Servicio, b.Servicio)), null)
        };

    /// <summary>Número de corridas ascendentes (tramos ordenados maximales) según un comparador.</summary>
    public static long Corridas<T>(T[] datos, IComparer<T> cmp)
    {
        if (datos.Length == 0)
            return 0;
        long r = 1;
        for (int i = 1; i < datos.Length; i++)
        {
            if (cmp.Compare(datos[i], datos[i - 1]) < 0)
                r++;
        }
        return r;
    }
}
