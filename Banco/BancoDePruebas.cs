using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using OrdenamientoBench.Algoritmos;
using OrdenamientoBench.Util;

namespace OrdenamientoBench.Banco;

/// <summary>Condición inicial de los datos antes de ordenarlos.</summary>
public enum Condicion
{
    Aleatorio,
    Ordenado,
    Inverso
}

/// <summary>Resultado de medir un algoritmo con un tamaño y una condición.</summary>
public sealed record Resultado(AlgoritmoInfo Algoritmo, int N, Condicion Condicion, double PromedioMs,
                               double MinimoMs, int Repeticiones, int Pasadas, bool Correcto);

/// <summary>
/// Banco de pruebas de los siete algoritmos (pestaña "Banco de pruebas" de la aplicación).
/// Genera enteros aleatorios en [0, 999 999] con semilla fija, los prepara en tres condiciones (aleatorio,
/// ordenado, inverso) FUERA del cronómetro, mide cada algoritmo con Stopwatch y verifica la salida contra una
/// referencia (Array.Sort): mismo tamaño, mismos valores y mismo orden.
/// </summary>
public static class BancoDePruebas
{
    /// <summary>Rango de los valores: 0 a 999,999 (no negativos, requisito de Radix; d = 6 dígitos).</summary>
    public const int ValorMaximo = 1_000_000;

    public static int[] GenerarAleatorios(int n, int semilla)
    {
        if (n < 0)
            throw new ArgumentOutOfRangeException(nameof(n), "n no puede ser negativo.");
        var rnd = new Random(semilla);
        int[] datos = new int[n];
        for (int i = 0; i < n; i++)
            datos[i] = rnd.Next(0, ValorMaximo);
        return datos;
    }

    /// <summary>Copia de los datos aleatorios en la condición pedida (no se cronometra).</summary>
    public static int[] Preparar(int[] aleatorio, Condicion condicion)
    {
        int[] copia = (int[])aleatorio.Clone();
        if (condicion != Condicion.Aleatorio)
        {
            Array.Sort(copia);
            if (condicion == Condicion.Inverso)
                Array.Reverse(copia);
        }
        return copia;
    }

    // ------------------------------------------------------------------
    // Ejecución
    // ------------------------------------------------------------------
    public static List<Resultado> Ejecutar(IList<AlgoritmoInfo> algoritmos, IList<int> tamanos, int repeticiones,
                                           int repeticionesBurbuja, int semilla, string dirTemporal, TextWriter salida,
                                           IProgress<Resultado> progreso = null)
    {
        if (algoritmos.Count == 0 || tamanos.Count == 0)
            throw new ErrorDeUso("Debe haber al menos un algoritmo y un tamaño.");

        var lista = new List<Resultado>();
        string raiz = string.IsNullOrEmpty(dirTemporal) ? Path.GetTempPath() : dirTemporal;
        string dir = Path.Combine(raiz, "OrdenamientoBench_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);

        try
        {
            salida.WriteLine("Calentando el compilador JIT (Tiered PGO)...");
            Calentar(algoritmos, dir);

            Condicion[] condiciones = Enum.GetValues<Condicion>();
            int total = algoritmos.Count * tamanos.Count * condiciones.Length;
            int hecho = 0;

            foreach (int n in tamanos)
            {
                int[] baseAleatoria = GenerarAleatorios(n, semilla);
                int[] referencia = (int[])baseAleatoria.Clone();
                Array.Sort(referencia);

                foreach (AlgoritmoInfo alg in algoritmos)
                {
                    int reps = alg.Id == Algoritmo.Burbuja ? Math.Min(repeticiones, repeticionesBurbuja) : repeticiones;
                    foreach (Condicion cond in condiciones)
                    {
                        hecho++;
                        salida.Write(string.Format(CultureInfo.InvariantCulture, "[{0,2}/{1}] {2,-15} n={3,9:N0}  {4,-9} ... ",
                            hecho, total, alg.Nombre, n, cond));
                        salida.Flush();

                        Resultado r = Medir(alg, baseAleatoria, referencia, cond, reps, dir);
                        lista.Add(r);
                        progreso?.Report(r);

                        salida.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,12:F3} ms{1}{2}", r.PromedioMs,
                            alg.EsExterno ? $"  ({r.Pasadas} pasadas)" : "",
                            r.Correcto ? "" : "  ** RESULTADO INCORRECTO **"));
                    }
                }
            }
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

        return lista;
    }

    private static void Calentar(IEnumerable<AlgoritmoInfo> algoritmos, string dir)
    {
        // Varias vueltas para que el JIT escalonado promueva los métodos calientes a Tier-1.
        int[] muestra = GenerarAleatorios(5_000, 1);
        string ruta = Path.Combine(dir, "calentamiento.bin");

        for (int vuelta = 0; vuelta < 6; vuelta++)
        {
            foreach (AlgoritmoInfo a in algoritmos)
            {
                foreach (Condicion c in Enum.GetValues<Condicion>())
                {
                    int[] datos = Preparar(muestra, c);
                    if (a.EsExterno)
                    {
                        OrdenamientoExterno.EscribirArchivo(ruta, datos);
                        EjecutarExterno(a.Id, ruta);
                    }
                    else
                    {
                        EjecutarInterno(a.Id, datos);
                    }
                }
            }
        }
    }

    public static void EjecutarInterno(Algoritmo a, int[] datos)
    {
        switch (a)
        {
            case Algoritmo.Burbuja: OrdenamientoInterno.Burbuja(datos); break;
            case Algoritmo.Quicksort: OrdenamientoInterno.Quicksort(datos); break;
            case Algoritmo.ShellSort: OrdenamientoInterno.ShellSort(datos); break;
            case Algoritmo.Radix: OrdenamientoInterno.RadixSort(datos); break;
            default: throw new InvalidOperationException($"No es interno: {a}");
        }
    }

    public static int EjecutarExterno(Algoritmo a, string ruta) => a switch
    {
        Algoritmo.Intercalacion => OrdenamientoExterno.IntercalacionDosBloques(ruta),
        Algoritmo.MezclaDirecta => OrdenamientoExterno.MezclaDirecta(ruta),
        Algoritmo.MezclaNatural => OrdenamientoExterno.MezclaNatural(ruta),
        _ => throw new InvalidOperationException($"No es externo: {a}")
    };

    private static Resultado Medir(AlgoritmoInfo alg, int[] baseAleatoria, int[] referencia, Condicion cond,
                                   int repeticiones, string dir)
    {
        double acumulado = 0;
        double minimo = double.MaxValue;
        bool correcto = true;
        int pasadas = 0;
        string ruta = Path.Combine(dir, "datos.bin");

        for (int i = 0; i < repeticiones; i++)
        {
            int[] datos = Preparar(baseAleatoria, cond);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            int[] resultado;
            Stopwatch reloj;
            if (alg.EsExterno)
            {
                OrdenamientoExterno.EscribirArchivo(ruta, datos);
                reloj = Stopwatch.StartNew();
                pasadas = EjecutarExterno(alg.Id, ruta);
                reloj.Stop();
                resultado = OrdenamientoExterno.LeerArchivo(ruta);
            }
            else
            {
                reloj = Stopwatch.StartNew();
                EjecutarInterno(alg.Id, datos);
                reloj.Stop();
                resultado = datos;
            }

            double ms = reloj.Elapsed.TotalMilliseconds;
            acumulado += ms;
            minimo = Math.Min(minimo, ms);
            correcto &= resultado.AsSpan().SequenceEqual(referencia);
        }

        return new Resultado(alg, baseAleatoria.Length, cond, acumulado / repeticiones, minimo, repeticiones, pasadas,
            correcto);
    }

    // ------------------------------------------------------------------
    // Modelo teórico: f(n) para calcular la razón esperada T(n_max)/T(n_min)
    // ------------------------------------------------------------------
    public static double CostoTeorico(Algoritmo a, Condicion c, int n)
    {
        double lg = Math.Log2(n);
        return a switch
        {
            Algoritmo.Burbuja => c == Condicion.Ordenado ? n : (double)n * n,
            Algoritmo.Quicksort or Algoritmo.Intercalacion => n * lg,
            Algoritmo.ShellSort => c == Condicion.Aleatorio ? Math.Pow(n, 1.25) : n * lg,
            Algoritmo.Radix => n, // d = 6 dígitos fijo en [0, 999999]
            Algoritmo.MezclaDirecta => n * Math.Ceiling(lg),
            Algoritmo.MezclaNatural => c == Condicion.Ordenado ? n : n * Math.Ceiling(lg),
            _ => throw new ArgumentOutOfRangeException(nameof(a))
        };
    }

    public static string ModeloTeorico(Algoritmo a, Condicion c) => a switch
    {
        Algoritmo.Burbuja => c == Condicion.Ordenado ? "n" : "n^2",
        Algoritmo.Quicksort => "n log n",
        Algoritmo.ShellSort => c == Condicion.Aleatorio ? "~n^1.25" : "n log n",
        Algoritmo.Radix => "d(n+k)",
        Algoritmo.Intercalacion => "n log n + n",
        Algoritmo.MezclaDirecta => "n ceil(lg n)",
        Algoritmo.MezclaNatural => c == Condicion.Ordenado ? "n" : "n ceil(lg r)",
        _ => "?"
    };

    // ------------------------------------------------------------------
    // Reportes
    // ------------------------------------------------------------------
    public static void ImprimirTablas(IReadOnlyList<Resultado> rs, IList<int> tamanos, TextWriter salida)
    {
        var ci = CultureInfo.InvariantCulture;
        int nMin = tamanos.Min();
        int nMax = tamanos.Max();

        foreach (Condicion c in Enum.GetValues<Condicion>())
        {
            salida.WriteLine();
            salida.WriteLine($"=== Condición: {c} (tiempo promedio en ms) ===");

            var enc = new StringBuilder(string.Format(ci, "{0,-15}", "Algoritmo"));
            foreach (int n in tamanos)
                enc.Append(string.Format(ci, " {0,13}", string.Format(ci, "n={0:N0}", n)));
            if (nMin != nMax)
                enc.Append(string.Format(ci, "  {0,13} {1,8}  {2}", "T(max)/T(min)", "teórico", "modelo"));
            salida.WriteLine(enc.ToString());

            foreach (var grupo in rs.Where(r => r.Condicion == c).GroupBy(r => r.Algoritmo.Id).OrderBy(g => g.Key))
            {
                var porN = grupo.ToDictionary(r => r.N);
                var fila = new StringBuilder(string.Format(ci, "{0,-15}", grupo.First().Algoritmo.Nombre));
                foreach (int n in tamanos)
                    fila.Append(string.Format(ci, " {0,13:F3}", porN.TryGetValue(n, out var rn) ? rn.PromedioMs : double.NaN));

                if (nMin != nMax && porN.TryGetValue(nMin, out var ra) && porN.TryGetValue(nMax, out var rb))
                {
                    double teo = CostoTeorico(grupo.Key, c, nMax) / CostoTeorico(grupo.Key, c, nMin);
                    fila.Append(string.Format(ci, "  {0,13:F1} {1,8:F1}  {2}", rb.PromedioMs / ra.PromedioMs, teo,
                        ModeloTeorico(grupo.Key, c)));
                }
                salida.WriteLine(fila.ToString());
            }
        }

        int incorrectos = rs.Count(r => !r.Correcto);
        salida.WriteLine();
        salida.WriteLine(incorrectos == 0
            ? $"Verificación: las {rs.Count} pruebas produjeron una salida idéntica a la referencia (Array.Sort)."
            : $"ATENCIÓN: {incorrectos} prueba(s) con resultado incorrecto.");
    }

    public static void ExportarCsv(IEnumerable<Resultado> rs, string ruta)
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("algoritmo,tipo,n,condicion,promedio_ms,minimo_ms,repeticiones,pasadas,correcto,modelo\n");
        foreach (Resultado r in rs)
        {
            sb.Append(string.Format(ci, "{0},{1},{2},{3},{4:F4},{5:F4},{6},{7},{8},{9}\n",
                Csv.Escapar(r.Algoritmo.Nombre), r.Algoritmo.EsExterno ? "Externo" : "Interno", r.N, r.Condicion,
                r.PromedioMs, r.MinimoMs, r.Repeticiones, r.Pasadas, r.Correcto ? "true" : "false",
                ModeloTeorico(r.Algoritmo.Id, r.Condicion)));
        }

        string dir = Path.GetDirectoryName(Path.GetFullPath(ruta));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(false));
    }

    // ------------------------------------------------------------------
    // Datos del entorno para el encabezado de cada ejecución
    // ------------------------------------------------------------------
    public static string Entorno(int semilla, int reps, int repsBurbuja) =>
        string.Format(CultureInfo.InvariantCulture, "{0} · {1} · {2} núcleos · semilla {3} · repeticiones {4} (Burbuja {5})",
            RuntimeInformation.FrameworkDescription, RuntimeInformation.OSDescription, Environment.ProcessorCount,
            semilla, reps, Math.Min(reps, repsBurbuja));

    /// <summary>Avisos que invalidan las mediciones (compilación Debug o depurador conectado); vacío si no hay.</summary>
    public static IReadOnlyList<string> Advertencias()
    {
        var avisos = new List<string>();
#if DEBUG
        avisos.Add("Compilación DEBUG: mida siempre con la configuración Release.");
#endif
        if (Debugger.IsAttached)
            avisos.Add("Hay un depurador conectado: los tiempos saldrán inflados (use Ctrl+F5).");
        return avisos;
    }
}
