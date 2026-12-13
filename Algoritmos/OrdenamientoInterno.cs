namespace OrdenamientoBench.Algoritmos;

/// <summary>
/// Métodos de ordenamiento internos (arreglo completo en memoria principal), portados con exactitud
/// de OrdenamientoBench/Algoritmos/OrdenamientoInterno.cs.
/// Cada método existe en dos variantes con la MISMA lógica:
///  - int[]: versión primitiva, la que mide el banco de pruebas.
///  - T[] + IComparer&lt;T&gt; (o clave entera para Radix): la que usan las aplicaciones para ordenar registros.
/// Todos ordenan de menor a mayor y modifican el arreglo recibido.
/// </summary>
public static class OrdenamientoInterno
{
    // ==================================================================
    // Burbuja (Bubble Sort) con bandera de intercambio
    // Mejor caso O(n); promedio y peor O(n^2); espacio O(1); estable.
    // ==================================================================
    public static void Burbuja(int[] a)
    {
        ArgumentNullException.ThrowIfNull(a);
        int n = a.Length;
        bool huboIntercambio = true;

        for (int pasada = 0; pasada < n - 1 && huboIntercambio; pasada++)
        {
            huboIntercambio = false;
            for (int j = 0; j < n - 1 - pasada; j++)
            {
                if (a[j] > a[j + 1])
                {
                    (a[j], a[j + 1]) = (a[j + 1], a[j]);
                    huboIntercambio = true;
                }
            }
        }
    }

    public static void Burbuja<T>(T[] a, IComparer<T> cmp)
    {
        Validar(a, cmp);
        int n = a.Length;
        bool huboIntercambio = true;

        for (int pasada = 0; pasada < n - 1 && huboIntercambio; pasada++)
        {
            huboIntercambio = false;
            for (int j = 0; j < n - 1 - pasada; j++)
            {
                if (cmp.Compare(a[j], a[j + 1]) > 0)
                {
                    (a[j], a[j + 1]) = (a[j + 1], a[j]);
                    huboIntercambio = true;
                }
            }
        }
    }

    // ==================================================================
    // Quicksort: partición de Hoare con pivote central.
    // Mejor y promedio O(n log n); peor O(n^2); espacio O(log n); no estable.
    // Recurre sobre la parte más pequeña e itera sobre la otra: profundidad <= log2(n).
    // ==================================================================
    public static void Quicksort(int[] a)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (a.Length > 1)
            QuicksortRec(a, 0, a.Length - 1);
    }

    private static void QuicksortRec(int[] a, int izq, int der)
    {
        while (izq < der)
        {
            int p = Particionar(a, izq, der);

            // Subarreglos: [izq..p] y [p+1..der]
            if (p - izq + 1 < der - p)
            {
                QuicksortRec(a, izq, p);
                izq = p + 1;
            }
            else
            {
                QuicksortRec(a, p + 1, der);
                der = p;
            }
        }
    }

    private static int Particionar(int[] a, int izq, int der)
    {
        int pivote = a[izq + (der - izq) / 2];
        int i = izq - 1;
        int j = der + 1;

        while (true)
        {
            do { i++; } while (a[i] < pivote);
            do { j--; } while (a[j] > pivote);

            if (i >= j)
                return j;

            (a[i], a[j]) = (a[j], a[i]);
        }
    }

    /// <summary>Variante de 64 bits (la usa la intercalación externa con registros clave+índice).</summary>
    public static void Quicksort(long[] a)
    {
        ArgumentNullException.ThrowIfNull(a);
        if (a.Length > 1)
            QuicksortRec(a, 0, a.Length - 1);
    }

    private static void QuicksortRec(long[] a, int izq, int der)
    {
        while (izq < der)
        {
            int p = Particionar(a, izq, der);
            if (p - izq + 1 < der - p)
            {
                QuicksortRec(a, izq, p);
                izq = p + 1;
            }
            else
            {
                QuicksortRec(a, p + 1, der);
                der = p;
            }
        }
    }

    private static int Particionar(long[] a, int izq, int der)
    {
        long pivote = a[izq + (der - izq) / 2];
        int i = izq - 1;
        int j = der + 1;

        while (true)
        {
            do { i++; } while (a[i] < pivote);
            do { j--; } while (a[j] > pivote);

            if (i >= j)
                return j;

            (a[i], a[j]) = (a[j], a[i]);
        }
    }

    /// <summary>
    /// Quicksort genérico. Requiere un comparador consistente (orden total): con uno inconsistente,
    /// la partición de Hoare pierde sus centinelas implícitos.
    /// </summary>
    public static void Quicksort<T>(T[] a, IComparer<T> cmp)
    {
        Validar(a, cmp);
        if (a.Length > 1)
            QuicksortRec(a, cmp, 0, a.Length - 1);
    }

    private static void QuicksortRec<T>(T[] a, IComparer<T> cmp, int izq, int der)
    {
        while (izq < der)
        {
            int p = Particionar(a, cmp, izq, der);
            if (p - izq + 1 < der - p)
            {
                QuicksortRec(a, cmp, izq, p);
                izq = p + 1;
            }
            else
            {
                QuicksortRec(a, cmp, p + 1, der);
                der = p;
            }
        }
    }

    private static int Particionar<T>(T[] a, IComparer<T> cmp, int izq, int der)
    {
        T pivote = a[izq + (der - izq) / 2];
        int i = izq - 1;
        int j = der + 1;

        while (true)
        {
            do { i++; } while (cmp.Compare(a[i], pivote) < 0);
            do { j--; } while (cmp.Compare(a[j], pivote) > 0);

            if (i >= j)
                return j;

            (a[i], a[j]) = (a[j], a[i]);
        }
    }

    // ==================================================================
    // ShellSort con la secuencia de Knuth (1, 4, 13, 40, 121, ...)
    // Peor caso O(n^(3/2)) con esta secuencia; datos ordenados Theta(n log n); espacio O(1); no estable.
    // ==================================================================
    public static void ShellSort(int[] a)
    {
        ArgumentNullException.ThrowIfNull(a);
        int n = a.Length;
        int salto = 1;
        while (salto < n / 3)
            salto = 3 * salto + 1;

        for (; salto >= 1; salto /= 3)
        {
            // Inserción directa con separación 'salto'
            for (int i = salto; i < n; i++)
            {
                int temp = a[i];
                int j = i;
                while (j >= salto && a[j - salto] > temp)
                {
                    a[j] = a[j - salto];
                    j -= salto;
                }
                a[j] = temp;
            }
        }
    }

    public static void ShellSort<T>(T[] a, IComparer<T> cmp)
    {
        Validar(a, cmp);
        int n = a.Length;
        int salto = 1;
        while (salto < n / 3)
            salto = 3 * salto + 1;

        for (; salto >= 1; salto /= 3)
        {
            for (int i = salto; i < n; i++)
            {
                T temp = a[i];
                int j = i;
                while (j >= salto && cmp.Compare(a[j - salto], temp) > 0)
                {
                    a[j] = a[j - salto];
                    j -= salto;
                }
                a[j] = temp;
            }
        }
    }

    // ==================================================================
    // Radix Sort LSD en base 10 (enteros no negativos)
    // Theta(d * (n + k)) en todos los casos, k = 10; espacio O(n + k); estable.
    // ==================================================================
    public static void RadixSort(int[] a)
    {
        ArgumentNullException.ThrowIfNull(a);
        int n = a.Length;
        if (n == 1 && a[0] < 0)
            throw new ArgumentException($"Radix Sort solo admite enteros no negativos (valor {a[0]}).");
        if (n < 2)
            return;

        int max = a[0];
        for (int i = 0; i < n; i++)
        {
            if (a[i] < 0)
                throw new ArgumentException($"Radix Sort solo admite enteros no negativos (posición {i}, valor {a[i]}).");
            if (a[i] > max)
                max = a[i];
        }

        int[] salida = new int[n];
        int[] cuenta = new int[10];

        for (long exp = 1; max / exp > 0; exp *= 10)
        {
            Array.Clear(cuenta, 0, cuenta.Length);

            for (int i = 0; i < n; i++)
                cuenta[(int)((a[i] / exp) % 10)]++;

            for (int d = 1; d < 10; d++)
                cuenta[d] += cuenta[d - 1];

            // Recorrido de derecha a izquierda para conservar la estabilidad
            for (int i = n - 1; i >= 0; i--)
            {
                int digito = (int)((a[i] / exp) % 10);
                salida[--cuenta[digito]] = a[i];
            }

            Array.Copy(salida, a, n);
        }
    }

    /// <summary>
    /// Radix LSD base 10 sobre registros, por una clave entera no negativa. Las claves se extraen una
    /// sola vez y se permutan junto con los registros (estable).
    /// </summary>
    public static void RadixSort<T>(T[] a, Func<T, int> clave)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(clave);
        int n = a.Length;
        int[] k = new int[n];
        int max = 0;
        for (int i = 0; i < n; i++)
        {
            if (a[i] is null)
                throw new ArgumentException($"El registro en la posición {i} es null.");
            k[i] = clave(a[i]);
            if (k[i] < 0)
                throw new ArgumentException($"Radix Sort solo admite claves no negativas (posición {i}, clave {k[i]}).");
            if (k[i] > max)
                max = k[i];
        }
        if (n < 2)
            return;

        T[] salida = new T[n];
        int[] salidaK = new int[n];
        int[] cuenta = new int[10];

        for (long exp = 1; max / exp > 0; exp *= 10)
        {
            Array.Clear(cuenta, 0, cuenta.Length);
            for (int i = 0; i < n; i++)
                cuenta[(int)((k[i] / exp) % 10)]++;
            for (int d = 1; d < 10; d++)
                cuenta[d] += cuenta[d - 1];
            for (int i = n - 1; i >= 0; i--)
            {
                int pos = --cuenta[(int)((k[i] / exp) % 10)];
                salida[pos] = a[i];
                salidaK[pos] = k[i];
            }
            Array.Copy(salida, a, n);
            Array.Copy(salidaK, k, n);
        }
    }

    private static void Validar<T>(T[] a, IComparer<T> cmp)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(cmp);
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] is null)
                throw new ArgumentException($"El registro en la posición {i} es null.");
        }
    }
}
