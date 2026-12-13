using System.Diagnostics;
using System.Globalization;

namespace OrdenamientoBench.Algoritmos;

/// <summary>Resultado de ordenar una colección de registros.</summary>
public sealed record InformeOrden(AlgoritmoInfo Algoritmo, int N, TimeSpan Tiempo, int Pasadas)
{
    public override string ToString()
    {
        string s = string.Format(CultureInfo.InvariantCulture, "{0} ordenó {1:N0} registros en {2:F3} ms",
            Algoritmo.Nombre, N, Tiempo.TotalMilliseconds);
        return Algoritmo.EsExterno ? $"{s} ({Pasadas} pasada(s) sobre disco)" : s;
    }
}

/// <summary>
/// Puente entre las aplicaciones y los siete algoritmos: ordena un arreglo de registros con el algoritmo
/// elegido, ascendente o descendente.
///  - Burbuja, Quicksort y ShellSort comparan registros con un IComparer&lt;T&gt;.
///  - Radix ordena por una clave entera no negativa.
///  - Los externos escriben en un archivo temporal registros de 8 bytes (clave &lt;&lt; 32) | índice, los ordenan
///    en disco y reordenan el arreglo según los índices leídos: orden por clave y estable.
/// </summary>
public static class Ordenador
{
    /// <param name="datos">Registros a ordenar (se modifican en su lugar).</param>
    /// <param name="algoritmo">Algoritmo del catálogo.</param>
    /// <param name="comparador">Necesario para Burbuja/Quicksort/ShellSort si no se da clave entera.</param>
    /// <param name="claveEntera">Necesaria para Radix y externos; opcional para los demás.</param>
    /// <param name="descendente">Invierte el orden.</param>
    public static InformeOrden Ordenar<T>(T[] datos, Algoritmo algoritmo, IComparer<T> comparador,
                                          Func<T, int> claveEntera, bool descendente = false)
    {
        ArgumentNullException.ThrowIfNull(datos);
        AlgoritmoInfo info = Catalogo.Info(algoritmo);

        for (int i = 0; i < datos.Length; i++)
        {
            if (datos[i] is null)
                throw new ArgumentException($"El registro {i} es null.");
        }

        if (info.RequiereClaveEntera && claveEntera is null)
            throw new ArgumentException(
                $"{info.Nombre} necesita un criterio numérico entero; este criterio solo admite burbuja, quicksort o shell.");

        IComparer<T> cmp = comparador;
        if (cmp is null && claveEntera is not null)
            cmp = Comparer<T>.Create((x, y) => claveEntera(x).CompareTo(claveEntera(y)));
        if (!info.RequiereClaveEntera && cmp is null)
            throw new ArgumentException("Se requiere un comparador o una clave entera.");

        IComparer<T> efectivo = cmp is null ? null : (descendente ? Comparer<T>.Create((x, y) => cmp.Compare(y, x)) : cmp);
        int pasadas = 0;
        Stopwatch reloj;

        switch (algoritmo)
        {
            case Algoritmo.Burbuja:
                reloj = Stopwatch.StartNew();
                OrdenamientoInterno.Burbuja(datos, efectivo);
                break;

            case Algoritmo.Quicksort:
                reloj = Stopwatch.StartNew();
                OrdenamientoInterno.Quicksort(datos, efectivo);
                break;

            case Algoritmo.ShellSort:
                reloj = Stopwatch.StartNew();
                OrdenamientoInterno.ShellSort(datos, efectivo);
                break;

            case Algoritmo.Radix:
            {
                foreach (T x in datos)
                {
                    int v = claveEntera(x);
                    if (v < 0)
                        throw new ArgumentException($"Radix solo admite claves no negativas (se encontró {v}).");
                }
                Func<T, int> clave = descendente ? x => int.MaxValue - claveEntera(x) : claveEntera;
                reloj = Stopwatch.StartNew();
                OrdenamientoInterno.RadixSort(datos, clave);
                break;
            }

            default:
                reloj = Stopwatch.StartNew();
                pasadas = OrdenarExterno(datos, algoritmo, claveEntera, descendente);
                break;
        }

        reloj.Stop();
        return new InformeOrden(info, datos.Length, reloj.Elapsed, pasadas);
    }

    private static int OrdenarExterno<T>(T[] datos, Algoritmo algoritmo, Func<T, int> clave, bool descendente)
    {
        int n = datos.Length;
        long[] registros = new long[n];
        for (int i = 0; i < n; i++)
        {
            int k = clave(datos[i]);
            if (descendente)
                k = ~k; // invierte el orden sin desbordamiento (~k = -k - 1)
            registros[i] = ((long)k << 32) | (uint)i;
        }

        string dir = Path.Combine(Path.GetTempPath(), "ordenamiento_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string archivo = Path.Combine(dir, "registros.bin");
            OrdenamientoExterno.EscribirArchivo(archivo, registros);

            int pasadas = algoritmo switch
            {
                Algoritmo.Intercalacion => OrdenamientoExterno.IntercalacionDosBloques(archivo, FormatoRegistro.Entero64),
                Algoritmo.MezclaDirecta => OrdenamientoExterno.MezclaDirecta(archivo, FormatoRegistro.Entero64),
                Algoritmo.MezclaNatural => OrdenamientoExterno.MezclaNatural(archivo, FormatoRegistro.Entero64),
                _ => throw new InvalidOperationException($"No es un algoritmo externo: {algoritmo}")
            };

            long[] ordenados = OrdenamientoExterno.LeerArchivoLargos(archivo);
            if (ordenados.Length != n)
                throw new InvalidDataException($"El archivo ordenado perdió registros: {ordenados.Length} de {n}.");

            T[] copia = (T[])datos.Clone();
            bool[] visto = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int idx = (int)(ordenados[i] & 0xFFFFFFFFL);
                if (idx < 0 || idx >= n || visto[idx])
                    throw new InvalidDataException($"Índice corrupto en el archivo ordenado: {idx}.");
                visto[idx] = true;
                datos[i] = copia[idx];
            }
            return pasadas;
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Verificación posterior: el arreglo respeta el orden del comparador.</summary>
    public static bool EstaOrdenado<T>(T[] a, IComparer<T> cmp, bool descendente = false)
    {
        for (int i = 1; i < a.Length; i++)
        {
            int c = cmp.Compare(a[i - 1], a[i]);
            if (descendente ? c < 0 : c > 0)
                return false;
        }
        return true;
    }
}
