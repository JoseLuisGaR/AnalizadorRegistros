using System.Diagnostics;
using AnalizadorRegistros.Dominio;
using OrdenamientoBench.Algoritmos;
using OrdenamientoBench.Util;

namespace AnalizadorRegistros.Servicios;

/// <summary>Resultado de ordenar una copia de la bitácora.</summary>
public sealed record ResultadoOrden(Entrada[] Datos, InformeOrden Informe, string Criterio, long CorridasAntes);

/// <summary>Condiciones del filtro. Un conjunto null significa "todos".</summary>
public sealed record FiltroBitacora(HashSet<Nivel> Niveles, HashSet<string> Servicios, DateTime Desde, DateTime Hasta,
                                    int CodigoMin, int LatenciaMin);

/// <summary>Una fila de la tabla de percentiles de latencia (en ms).</summary>
public sealed record FilaPercentil(string Servicio, int N, int P50, int P90, int P95, int P99, int Maximo, double OrdenMs);

/// <summary>Resultado de fusionar dos bitácoras por tiempo.</summary>
public sealed record ResultadoFusion(Entrada[] Datos, IReadOnlyList<string> Mensajes, double IntercalacionMs, double TotalMs);

/// <summary>
/// Operaciones del analizador de bitácoras, independientes de la interfaz. Todo orden se hace con los siete
/// algoritmos de OrdenamientoBench (carpeta Algoritmos/) y cada resultado se verifica antes de devolverse.
/// </summary>
public static class Analizador
{
    public static IReadOnlyList<string> NombresCriterio { get; } = RepositorioEntradas.Criterios().Keys.ToList();

    public static readonly string[] ServiciosGenerados = { "api-pagos", "api-usuarios", "web", "worker-correo", "busqueda" };

    // ------------------------------------------------------------------
    // Generar: bitácora casi ordenada por tiempo, como las que escriben varios hilos o servidores a la vez.
    // ------------------------------------------------------------------
    public static Entrada[] Generar(int n, int semilla, double desorden, DateTime inicio)
    {
        if (n < 1 || n > 20_000_000)
            throw new ErrorDeUso("El número de entradas debe estar entre 1 y 20,000,000.");
        if (desorden < 0 || desorden > 1)
            throw new ErrorDeUso("El desorden debe estar entre 0 y 1.");
        if (inicio < Entrada.Epoca)
            throw new ErrorDeUso("La fecha de inicio debe ser posterior a 2000-01-01.");

        var rnd = new Random(semilla);
        int[] baseLatencia = { 120, 45, 30, 300, 80 };
        string[] rutas = { "/login", "/carrito", "/pagar", "/perfil", "/buscar", "/reporte" };

        var entradas = new Entrada[n];
        DateTime t = inicio;
        for (int i = 0; i < n; i++)
        {
            t = t.AddSeconds(rnd.Next(0, 4));
            if (t > Entrada.MarcaMaxima)
                throw new ErrorDeUso("Fecha de inicio demasiado tardía: las marcas superarían 2068-01-19.");

            int s = rnd.Next(ServiciosGenerados.Length);
            double u = rnd.NextDouble();
            Nivel nivel = u < 0.02 ? Nivel.ERROR : u < 0.08 ? Nivel.WARN : u < 0.20 ? Nivel.DEBUG : Nivel.INFO;
            int codigo = nivel == Nivel.ERROR ? (rnd.NextDouble() < 0.7 ? 500 : 503)
                       : nivel == Nivel.WARN ? (rnd.NextDouble() < 0.5 ? 404 : 429)
                       : (rnd.NextDouble() < 0.9 ? 200 : 201);
            // Latencia con cola larga: base · e^(N(0,0.6)) y 1 % de picos ×10.
            double normal = Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());
            double lat = baseLatencia[s] * Math.Exp(0.6 * normal) * (rnd.NextDouble() < 0.01 ? 10 : 1);
            entradas[i] = new Entrada(t, nivel, ServiciosGenerados[s], codigo, (int)Math.Min(lat, 600_000),
                $"{(codigo >= 500 ? "Fallo en" : "Solicitud")} {rutas[rnd.Next(rutas.Length)]}");
        }

        // Desorden local: intercambia pares cercanos (distancia 1-50), como llegadas fuera de orden.
        int swaps = (int)(n * desorden / 2);
        for (int k = 0; k < swaps && n > 1; k++)
        {
            int i = rnd.Next(n);
            int j = Math.Min(n - 1, i + rnd.Next(1, 51));
            (entradas[i], entradas[j]) = (entradas[j], entradas[i]);
        }
        return entradas;
    }

    public static Entrada[] Cargar(string ruta) => RepositorioEntradas.Cargar(ruta);

    public static void Guardar(string ruta, IEnumerable<Entrada> entradas) =>
        Csv.Escribir(ruta, RepositorioEntradas.Encabezado, entradas, RepositorioEntradas.ACampos);

    /// <summary>Corridas ascendentes (tramos ya ordenados) según el criterio: lo que aprovecha Mezcla natural.</summary>
    public static long Corridas(Entrada[] datos, string criterio) =>
        RepositorioEntradas.Corridas(datos, ObtenerCriterio(criterio).Comparador);

    // ------------------------------------------------------------------
    // Ordenar: ordena una COPIA de la bitácora (la original no cambia).
    // ------------------------------------------------------------------
    public static ResultadoOrden Ordenar(Entrada[] origen, string criterio, AlgoritmoInfo alg, bool descendente)
    {
        Criterio<Entrada> c = ObtenerCriterio(criterio);
        Entrada[] copia = (Entrada[])origen.Clone();
        long corridas = RepositorioEntradas.Corridas(copia, c.Comparador);
        InformeOrden informe = OrdenarYVerificar(copia, alg, c, descendente);
        return new ResultadoOrden(copia, informe, c.Nombre, corridas);
    }

    // ------------------------------------------------------------------
    // Filtrar: selecciona entradas; luego se ordenan con Ordenar.
    // ------------------------------------------------------------------
    public static Entrada[] Filtrar(Entrada[] todas, FiltroBitacora f)
    {
        if (f.Desde > f.Hasta)
            throw new ErrorDeUso("La fecha 'desde' es posterior a la fecha 'hasta'.");
        return todas.Where(e =>
            (f.Niveles is null || f.Niveles.Contains(e.Nivel)) &&
            (f.Servicios is null || f.Servicios.Contains(e.Servicio)) &&
            e.Marca >= f.Desde && e.Marca <= f.Hasta &&
            e.Codigo >= f.CodigoMin && e.LatenciaMs >= f.LatenciaMin).ToArray();
    }

    // ------------------------------------------------------------------
    // Percentiles de latencia por el método del rango más cercano: P_p = x_(ceil(p·n/100)).
    // ------------------------------------------------------------------
    public static List<FilaPercentil> Percentiles(Entrada[] todas, HashSet<Nivel> niveles, bool porServicio, AlgoritmoInfo alg)
    {
        Entrada[] datos = niveles is null ? todas : todas.Where(e => niveles.Contains(e.Nivel)).ToArray();
        if (datos.Length == 0)
            throw new ErrorDeUso("No hay entradas para analizar con los niveles elegidos.");

        Criterio<Entrada> criterio = ObtenerCriterio("latencia");
        var grupos = porServicio
            ? datos.GroupBy(e => e.Servicio, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => (Nombre: g.Key, Datos: g.ToArray())).ToList()
            : new List<(string Nombre, Entrada[] Datos)> { ("(todos)", (Entrada[])datos.Clone()) };

        var filas = new List<FilaPercentil>();
        foreach (var (nombre, grupo) in grupos)
        {
            InformeOrden inf = OrdenarYVerificar(grupo, alg, criterio, false);
            int P(double p) => grupo[(int)Math.Ceiling(p / 100.0 * grupo.Length) - 1].LatenciaMs;
            filas.Add(new FilaPercentil(nombre, grupo.Length, P(50), P(90), P(95), P(99), grupo[^1].LatenciaMs,
                inf.Tiempo.TotalMilliseconds));
        }
        return filas;
    }

    // ------------------------------------------------------------------
    // Fusionar: une dos bitácoras por tiempo con la INTERCALACIÓN externa (Theta(n+m)). Si alguna no está
    // ordenada, primero se ordena en disco con el algoritmo externo indicado.
    // ------------------------------------------------------------------
    public static ResultadoFusion Fusionar(Entrada[] ea, string nombreA, Entrada[] eb, string nombreB, AlgoritmoInfo previo)
    {
        if (!previo.EsExterno)
            throw new ErrorDeUso("El algoritmo previo debe ser externo: Intercalación, Mezcla directa o Mezcla natural.");
        if ((long)ea.Length + eb.Length > int.MaxValue)
            throw new ErrorDeUso("Demasiadas entradas para fusionar en una sola ejecución.");

        var mensajes = new List<string>();
        string dir = Path.Combine(Path.GetTempPath(), "fusion_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string fa = Path.Combine(dir, "a.bin"), fb = Path.Combine(dir, "b.bin"), fs = Path.Combine(dir, "s.bin");
            var reloj = Stopwatch.StartNew();
            mensajes.Add(PrepararCorrida(ea, 0, fa, previo, nombreA));
            mensajes.Add(PrepararCorrida(eb, ea.Length, fb, previo, nombreB));

            TimeSpan t0 = reloj.Elapsed;
            OrdenamientoExterno.Intercalacion(fa, fb, fs, FormatoRegistro.Entero64);
            TimeSpan tIntercalacion = reloj.Elapsed - t0;

            long[] orden = OrdenamientoExterno.LeerArchivoLargos(fs);
            var resultado = new Entrada[orden.Length];
            for (int i = 0; i < orden.Length; i++)
            {
                int idx = (int)(orden[i] & 0xFFFFFFFFL);
                resultado[i] = idx < ea.Length ? ea[idx] : eb[idx - ea.Length];
            }
            reloj.Stop();

            if (!Ordenador.EstaOrdenado(resultado, ObtenerCriterio("tiempo").Comparador))
                throw new InvalidOperationException("Verificación fallida: la fusión no quedó ordenada por tiempo.");
            return new ResultadoFusion(resultado, mensajes, tIntercalacion.TotalMilliseconds, reloj.Elapsed.TotalMilliseconds);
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

    /// <summary>Escribe registros (segundos &lt;&lt; 32 | índice global) y los ordena en disco si no lo están.</summary>
    private static string PrepararCorrida(Entrada[] datos, int desplazamiento, string archivo, AlgoritmoInfo alg, string nombre)
    {
        long[] regs = new long[datos.Length];
        bool ordenado = true;
        for (int i = 0; i < datos.Length; i++)
        {
            regs[i] = ((long)datos[i].Segundos << 32) | (uint)(desplazamiento + i);
            if (i > 0 && regs[i] < regs[i - 1])
                ordenado = false;
        }
        OrdenamientoExterno.EscribirArchivo(archivo, regs);

        if (ordenado)
            return $"{nombre}: {datos.Length:N0} entradas ya ordenadas por tiempo.";

        var reloj = Stopwatch.StartNew();
        int pasadas = alg.Id switch
        {
            Algoritmo.Intercalacion => OrdenamientoExterno.IntercalacionDosBloques(archivo, FormatoRegistro.Entero64),
            Algoritmo.MezclaDirecta => OrdenamientoExterno.MezclaDirecta(archivo, FormatoRegistro.Entero64),
            _ => OrdenamientoExterno.MezclaNatural(archivo, FormatoRegistro.Entero64)
        };
        return $"{nombre}: no estaba ordenada; {alg.Nombre} la ordenó en {reloj.Elapsed.TotalMilliseconds:F3} ms ({pasadas} pasadas).";
    }

    // ------------------------------------------------------------------
    // Utilidades
    // ------------------------------------------------------------------
    public static Criterio<Entrada> ObtenerCriterio(string nombre)
    {
        var criterios = RepositorioEntradas.Criterios();
        if (!criterios.TryGetValue(nombre, out var c))
            throw new ErrorDeUso($"Criterio desconocido '{nombre}'. Opciones: {string.Join(", ", criterios.Keys)}");
        return c;
    }

    /// <summary>Indica si el algoritmo puede ordenar por ese criterio (Radix y externos necesitan clave entera).</summary>
    public static bool Admite(AlgoritmoInfo alg, string criterio) =>
        !alg.RequiereClaveEntera || ObtenerCriterio(criterio).Clave is not null;

    private static InformeOrden OrdenarYVerificar(Entrada[] datos, AlgoritmoInfo alg, Criterio<Entrada> criterio, bool descendente)
    {
        if (alg.RequiereClaveEntera && criterio.Clave is null)
            throw new ErrorDeUso($"{alg.Nombre} requiere un criterio numérico entero y '{criterio.Nombre}' no lo es. " +
                                 "Elija Burbuja, Quicksort o ShellSort.");

        InformeOrden informe = Ordenador.Ordenar(datos, alg.Id, criterio.Comparador, criterio.Clave, descendente);
        if (!Ordenador.EstaOrdenado(datos, criterio.Comparador, descendente))
            throw new InvalidOperationException("Verificación fallida: el resultado no quedó ordenado.");
        return informe;
    }
}
