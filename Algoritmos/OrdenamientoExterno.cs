namespace OrdenamientoBench.Algoritmos;

/// <summary>Ancho del registro en el archivo binario.</summary>
public enum FormatoRegistro
{
    /// <summary>Enteros de 4 bytes: exactamente lo que mide el repositorio original.</summary>
    Entero32 = 4,
    /// <summary>Registros de 8 bytes: las aplicaciones guardan (clave &lt;&lt; 32) | índice (orden estable por clave).</summary>
    Entero64 = 8
}

/// <summary>
/// Métodos de ordenamiento externos, portados con exactitud de OrdenamientoBench/Algoritmos/OrdenamientoExterno.cs.
/// Los registros viven en un archivo binario y solo se leen y escriben de forma secuencial.
/// Los archivos auxiliares (.f1, .f2, .n1, .n2, .a, .b) se crean junto al original y se borran al terminar.
/// </summary>
public static class OrdenamientoExterno
{
    private const int TamanoBuffer = 1 << 16; // 64 KB

    // ------------------------------------------------------------------
    // Utilidades de archivos
    // ------------------------------------------------------------------
    private static BinaryReader AbrirLectura(string ruta) =>
        new BinaryReader(new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read, TamanoBuffer));

    private static BinaryWriter AbrirEscritura(string ruta) =>
        new BinaryWriter(new FileStream(ruta, FileMode.Create, FileAccess.Write, FileShare.None, TamanoBuffer));

    private static long Leer(BinaryReader r, FormatoRegistro f) =>
        f == FormatoRegistro.Entero32 ? r.ReadInt32() : r.ReadInt64();

    private static void Escribir(BinaryWriter w, long v, FormatoRegistro f)
    {
        if (f == FormatoRegistro.Entero32)
            w.Write((int)v);
        else
            w.Write(v);
    }

    /// <summary>Cuenta registros validando que el archivo exista y que su tamaño sea múltiplo del ancho del registro.</summary>
    public static long ContarRegistros(string ruta, FormatoRegistro f = FormatoRegistro.Entero32)
    {
        ArgumentException.ThrowIfNullOrEmpty(ruta);
        if (!File.Exists(ruta))
            throw new FileNotFoundException($"No existe el archivo: {ruta}", ruta);

        int ancho = (int)f;
        long tam = new FileInfo(ruta).Length;
        if (tam % ancho != 0)
            throw new InvalidDataException(
                $"El archivo {ruta} mide {tam} bytes, que no es múltiplo de {ancho} (registro {f}).");
        return tam / ancho;
    }

    public static void EscribirArchivo(string ruta, int[] datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        using var w = AbrirEscritura(ruta);
        foreach (int x in datos)
            w.Write(x);
    }

    public static void EscribirArchivo(string ruta, long[] datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        using var w = AbrirEscritura(ruta);
        foreach (long x in datos)
            w.Write(x);
    }

    public static int[] LeerArchivo(string ruta)
    {
        long n = ContarRegistros(ruta, FormatoRegistro.Entero32);
        using var r = AbrirLectura(ruta);
        int[] datos = new int[checked((int)n)];
        for (int i = 0; i < datos.Length; i++)
            datos[i] = r.ReadInt32();
        return datos;
    }

    public static long[] LeerArchivoLargos(string ruta)
    {
        long n = ContarRegistros(ruta, FormatoRegistro.Entero64);
        using var r = AbrirLectura(ruta);
        long[] datos = new long[checked((int)n)];
        for (int i = 0; i < datos.Length; i++)
            datos[i] = r.ReadInt64();
        return datos;
    }

    private static void Borrar(string ruta)
    {
        try
        {
            if (File.Exists(ruta))
                File.Delete(ruta);
        }
        catch (IOException)
        {
            // Si el temporal no se puede borrar ahora, no afecta el resultado.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Lector secuencial con un registro de anticipación (Actual) y bandera de fin de archivo.</summary>
    private sealed class Lector : IDisposable
    {
        private readonly BinaryReader _lector;
        private readonly FormatoRegistro _formato;
        private readonly long _total;
        private long _leidos;

        public long Actual;
        public bool Fin;

        public Lector(string ruta, FormatoRegistro formato)
        {
            _formato = formato;
            _total = ContarRegistros(ruta, formato);
            _lector = AbrirLectura(ruta);
            Avanzar();
        }

        public void Avanzar()
        {
            if (_leidos >= _total)
            {
                Fin = true;
                return;
            }
            Actual = Leer(_lector, _formato);
            _leidos++;
        }

        public void Dispose() => _lector.Dispose();
    }

    // ==================================================================
    // 1) Intercalación: une dos archivos YA ORDENADOS en uno solo ordenado.
    //    Theta(n + m); memoria O(1); estable (en empates sale primero A).
    // ==================================================================
    public static void Intercalacion(string rutaA, string rutaB, string rutaSalida,
                                     FormatoRegistro f = FormatoRegistro.Entero32)
    {
        using var a = new Lector(rutaA, f);
        using var b = new Lector(rutaB, f);
        using var w = AbrirEscritura(rutaSalida);

        while (!a.Fin && !b.Fin)
        {
            if (a.Actual <= b.Actual)
            {
                Escribir(w, a.Actual, f);
                a.Avanzar();
            }
            else
            {
                Escribir(w, b.Actual, f);
                b.Avanzar();
            }
        }

        while (!a.Fin)
        {
            Escribir(w, a.Actual, f);
            a.Avanzar();
        }

        while (!b.Fin)
        {
            Escribir(w, b.Actual, f);
            b.Avanzar();
        }
    }

    /// <summary>
    /// Ordena un archivo con intercalación: lo divide en dos mitades, ordena cada mitad en memoria (Quicksort)
    /// hacia un archivo auxiliar y las intercala sobre el original. Solo media colección reside en memoria a la vez.
    /// Devuelve el número de pasadas de intercalación (0 o 1).
    /// </summary>
    public static int IntercalacionDosBloques(string ruta, FormatoRegistro f = FormatoRegistro.Entero32)
    {
        long n = ContarRegistros(ruta, f);
        if (n < 2)
            return 0;

        string archivoA = ruta + ".a";
        string archivoB = ruta + ".b";

        try
        {
            long mitad = n / 2;

            using (var r = AbrirLectura(ruta))
            {
                if (f == FormatoRegistro.Entero32)
                {
                    int[] bloque = LeerBloque32(r, mitad);
                    OrdenamientoInterno.Quicksort(bloque);
                    EscribirArchivo(archivoA, bloque);

                    bloque = LeerBloque32(r, n - mitad);
                    OrdenamientoInterno.Quicksort(bloque);
                    EscribirArchivo(archivoB, bloque);
                }
                else
                {
                    long[] bloque = LeerBloque64(r, mitad);
                    OrdenamientoInterno.Quicksort(bloque);
                    EscribirArchivo(archivoA, bloque);

                    bloque = LeerBloque64(r, n - mitad);
                    OrdenamientoInterno.Quicksort(bloque);
                    EscribirArchivo(archivoB, bloque);
                }
            }

            Intercalacion(archivoA, archivoB, ruta, f);
            return 1;
        }
        finally
        {
            Borrar(archivoA);
            Borrar(archivoB);
        }
    }

    private static int[] LeerBloque32(BinaryReader r, long cantidad)
    {
        int[] bloque = new int[checked((int)cantidad)];
        for (int i = 0; i < bloque.Length; i++)
            bloque[i] = r.ReadInt32();
        return bloque;
    }

    private static long[] LeerBloque64(BinaryReader r, long cantidad)
    {
        long[] bloque = new long[checked((int)cantidad)];
        for (int i = 0; i < bloque.Length; i++)
            bloque[i] = r.ReadInt64();
        return bloque;
    }

    // ==================================================================
    // 2) Mezcla directa (Straight Merge)
    //    Bloques de 1, 2, 4, 8... en dos archivos, mezclados por pares.
    //    Theta(n log n) en todos los casos; pasadas = ceil(log2 n).
    // ==================================================================
    public static int MezclaDirecta(string ruta, FormatoRegistro f = FormatoRegistro.Entero32)
    {
        long n = ContarRegistros(ruta, f);
        if (n < 2)
            return 0;

        string f1 = ruta + ".f1";
        string f2 = ruta + ".f2";
        int pasadas = 0;

        try
        {
            for (long tam = 1; tam < n; tam *= 2)
            {
                DistribuirBloques(ruta, f1, f2, tam, f, out long c1, out long c2);
                MezclarBloques(f1, f2, ruta, tam, c1, c2, f);
                pasadas++;
            }
        }
        finally
        {
            Borrar(f1);
            Borrar(f2);
        }

        return pasadas;
    }

    private static void DistribuirBloques(string origen, string f1, string f2, long tam, FormatoRegistro f,
                                          out long c1, out long c2)
    {
        c1 = 0;
        c2 = 0;
        long n = ContarRegistros(origen, f);

        using var r = AbrirLectura(origen);
        using var w1 = AbrirEscritura(f1);
        using var w2 = AbrirEscritura(f2);

        long leidos = 0;
        bool haciaPrimero = true;

        while (leidos < n)
        {
            long bloque = Math.Min(tam, n - leidos);
            BinaryWriter destino = haciaPrimero ? w1 : w2;

            for (long i = 0; i < bloque; i++)
                Escribir(destino, Leer(r, f), f);

            if (haciaPrimero)
                c1 += bloque;
            else
                c2 += bloque;

            leidos += bloque;
            haciaPrimero = !haciaPrimero;
        }
    }

    private static void MezclarBloques(string f1, string f2, string destino, long tam, long c1, long c2,
                                       FormatoRegistro f)
    {
        using var r1 = AbrirLectura(f1);
        using var r2 = AbrirLectura(f2);
        using var w = AbrirEscritura(destino);

        while (c1 > 0 || c2 > 0)
        {
            long n1 = Math.Min(tam, c1);
            long n2 = Math.Min(tam, c2);
            c1 -= n1;
            c2 -= n2;

            long x = 0;
            long y = 0;
            if (n1 > 0) x = Leer(r1, f);
            if (n2 > 0) y = Leer(r2, f);

            while (n1 > 0 && n2 > 0)
            {
                if (x <= y)
                {
                    Escribir(w, x, f);
                    if (--n1 > 0) x = Leer(r1, f);
                }
                else
                {
                    Escribir(w, y, f);
                    if (--n2 > 0) y = Leer(r2, f);
                }
            }

            while (n1 > 0)
            {
                Escribir(w, x, f);
                if (--n1 > 0) x = Leer(r1, f);
            }

            while (n2 > 0)
            {
                Escribir(w, y, f);
                if (--n2 > 0) y = Leer(r2, f);
            }
        }
    }

    // ==================================================================
    // 3) Mezcla natural (Natural Merge)
    //    Aprovecha las corridas (tramos ascendentes) existentes.
    //    Mejor caso Theta(n) (una corrida); promedio y peor Theta(n log n).
    //    Pasadas de mezcla <= ceil(log2 r), r = corridas iniciales.
    // ==================================================================
    public static int MezclaNatural(string ruta, FormatoRegistro f = FormatoRegistro.Entero32)
    {
        ContarRegistros(ruta, f); // validación
        string f1 = ruta + ".n1";
        string f2 = ruta + ".n2";
        int pasadas = 0;

        try
        {
            while (true)
            {
                long corridas = DistribuirCorridas(ruta, f1, f2, f);
                if (corridas <= 1)
                    break; // el original ya está ordenado

                MezclarCorridas(f1, f2, ruta, f);
                pasadas++;
            }
        }
        finally
        {
            Borrar(f1);
            Borrar(f2);
        }

        return pasadas;
    }

    /// <summary>Reparte las corridas del origen alternándolas entre f1 y f2. Devuelve cuántas corridas había.</summary>
    private static long DistribuirCorridas(string origen, string f1, string f2, FormatoRegistro f)
    {
        long corridas = 0;

        using var r = new Lector(origen, f);
        using var w1 = AbrirEscritura(f1);
        using var w2 = AbrirEscritura(f2);

        bool haciaPrimero = true;
        bool primero = true;
        long previo = 0;

        while (!r.Fin)
        {
            long x = r.Actual;

            if (primero)
            {
                corridas = 1;
                primero = false;
            }
            else if (x < previo)
            {
                corridas++;
                haciaPrimero = !haciaPrimero;
            }

            Escribir(haciaPrimero ? w1 : w2, x, f);
            previo = x;
            r.Avanzar();
        }

        return corridas;
    }

    private static void MezclarCorridas(string f1, string f2, string destino, FormatoRegistro f)
    {
        using var a = new Lector(f1, f);
        using var b = new Lector(f2, f);
        using var w = AbrirEscritura(destino);

        while (!a.Fin || !b.Fin)
            MezclarUnaCorrida(a, b, w, f);
    }

    /// <summary>Mezcla una corrida de A con una de B. Una corrida termina cuando el siguiente valor es menor.</summary>
    private static void MezclarUnaCorrida(Lector a, Lector b, BinaryWriter w, FormatoRegistro f)
    {
        bool enA = !a.Fin;
        bool enB = !b.Fin;

        while (enA || enB)
        {
            bool tomarA = (enA && enB) ? a.Actual <= b.Actual : enA;

            if (tomarA)
            {
                long v = a.Actual;
                Escribir(w, v, f);
                a.Avanzar();
                if (a.Fin || a.Actual < v)
                    enA = false;
            }
            else
            {
                long v = b.Actual;
                Escribir(w, v, f);
                b.Avanzar();
                if (b.Fin || b.Actual < v)
                    enB = false;
            }
        }
    }
}
