using OrdenamientoBench.Algoritmos;

namespace OrdenamientoBench.Banco;

/// <summary>
/// Pruebas de corrección de los siete algoritmos (pestaña "Autoprueba"): casos límite, duplicados, negativos,
/// tamaños impares y potencias de 2, valores de 10 dígitos, estabilidad y validaciones de entrada.
/// </summary>
public static class Autoprueba
{
    public static int Ejecutar(TextWriter salida)
    {
        int ok = 0, fallas = 0, marca = 0;

        // Informa cuántas verificaciones correctas hubo desde la sección anterior.
        void Seccion(string nombre)
        {
            salida.WriteLine($"  {nombre,-48} {ok - marca,3} correctas");
            marca = ok;
        }

        void Verificar(bool condicion, string descripcion)
        {
            if (condicion)
            {
                ok++;
            }
            else
            {
                fallas++;
                salida.WriteLine("FALLA: " + descripcion);
            }
        }

        string dir = Path.Combine(Path.GetTempPath(), "autoprueba_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string f = Path.Combine(dir, "x.bin");

        try
        {
            // ---- int[] internos ----
            foreach (Algoritmo a in new[] { Algoritmo.Burbuja, Algoritmo.Quicksort, Algoritmo.ShellSort, Algoritmo.Radix })
            {
                int k = 0;
                foreach (int[] caso in Casos(conNegativos: a != Algoritmo.Radix))
                {
                    int[] esperado = (int[])caso.Clone();
                    Array.Sort(esperado);
                    int[] x = (int[])caso.Clone();
                    BancoDePruebas.EjecutarInterno(a, x);
                    Verificar(x.AsSpan().SequenceEqual(esperado), $"{a} int[] caso {k++}");
                }
                Seccion($"{Catalogo.Info(a).Nombre}: arreglos de enteros");
            }

            // ---- externos sobre archivo de enteros de 4 bytes (incluye negativos) ----
            foreach (Algoritmo a in new[] { Algoritmo.Intercalacion, Algoritmo.MezclaDirecta, Algoritmo.MezclaNatural })
            {
                int k = 0;
                foreach (int[] caso in Casos(conNegativos: true))
                {
                    int[] esperado = (int[])caso.Clone();
                    Array.Sort(esperado);
                    OrdenamientoExterno.EscribirArchivo(f, caso);
                    int pasadas = BancoDePruebas.EjecutarExterno(a, f);
                    Verificar(OrdenamientoExterno.LeerArchivo(f).AsSpan().SequenceEqual(esperado), $"{a} archivo caso {k}");

                    if (a == Algoritmo.MezclaDirecta && caso.Length >= 2)
                    {
                        int lg = (int)Math.Ceiling(Math.Log2(caso.Length));
                        Verificar(pasadas == lg, $"Mezcla directa caso {k}: {pasadas} pasadas, se esperaban ceil(log2 n) = {lg}");
                    }
                    k++;
                }
                Seccion($"{Catalogo.Info(a).Nombre}: archivo en disco");
            }

            int[] ordenado = Enumerable.Range(0, 1000).ToArray();
            OrdenamientoExterno.EscribirArchivo(f, ordenado);
            Verificar(OrdenamientoExterno.MezclaNatural(f) == 0, "Mezcla natural con datos ordenados: 0 pasadas de mezcla");
            Seccion("Mezcla natural: datos ya ordenados, 0 pasadas");

            // ---- intercalación de dos archivos ordenados ----
            string a1 = Path.Combine(dir, "a1.bin"), b1 = Path.Combine(dir, "b1.bin"), s1 = Path.Combine(dir, "s1.bin");
            OrdenamientoExterno.EscribirArchivo(a1, new[] { 1, 4, 4, 9 });
            OrdenamientoExterno.EscribirArchivo(b1, new[] { 0, 4, 10 });
            OrdenamientoExterno.Intercalacion(a1, b1, s1);
            Verificar(OrdenamientoExterno.LeerArchivo(s1).AsSpan().SequenceEqual(new[] { 0, 1, 4, 4, 4, 9, 10 }),
                "Intercalación de dos archivos ordenados");
            Seccion("Intercalación de dos archivos ordenados");

            // ---- registros vía Ordenador: orden y estabilidad, asc y desc ----
            var rnd = new Random(11);
            var cmp = Comparer<(int Clave, int Pos)>.Create((x, y) => x.Clave.CompareTo(y.Clave));
            foreach (AlgoritmoInfo info in Catalogo.Todos)
            {
                foreach (bool desc in new[] { false, true })
                {
                    var regs = new (int Clave, int Pos)[2001];
                    for (int i = 0; i < regs.Length; i++)
                        regs[i] = (rnd.Next(40), i);

                    Ordenador.Ordenar(regs, info.Id, cmp, r => r.Clave, desc);
                    Verificar(Ordenador.EstaOrdenado(regs, cmp, desc), $"{info.Nombre} registros, desc={desc}");

                    if (info.Estable)
                    {
                        bool estable = true;
                        for (int i = 1; i < regs.Length; i++)
                        {
                            if (regs[i].Clave == regs[i - 1].Clave && regs[i].Pos < regs[i - 1].Pos)
                                estable = false;
                        }
                        Verificar(estable, $"{info.Nombre} debe ser estable, desc={desc}");
                    }
                }
                Seccion($"{info.Nombre}: registros asc/desc{(info.Estable ? " y estabilidad" : "")}");
            }

            // ---- validaciones ----
            Verificar(Lanza(() => OrdenamientoInterno.RadixSort(new[] { 3, -1, 2 })), "Radix rechaza negativos");
            Verificar(Lanza(() => OrdenamientoInterno.Burbuja((int[])null)), "Burbuja rechaza null");
            Verificar(Lanza(() => Ordenador.Ordenar(new[] { "b", "a" }, Algoritmo.Radix, StringComparer.Ordinal, null)),
                "Radix sin clave entera se rechaza");
            File.WriteAllBytes(f, new byte[] { 1, 2, 3, 4, 5 });
            Verificar(Lanza(() => OrdenamientoExterno.MezclaDirecta(f)), "Archivo de tamaño inválido se rechaza");
            Verificar(Lanza(() => OrdenamientoExterno.MezclaNatural(Path.Combine(dir, "noexiste.bin"))),
                "Archivo inexistente se rechaza");
            Seccion("Validaciones de entrada");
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
        }

        salida.WriteLine($"Autoprueba: {ok} verificaciones correctas, {fallas} fallas.");
        return fallas == 0 ? 0 : 1;
    }

    private static bool Lanza(Action accion)
    {
        try
        {
            accion();
            return false;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static IEnumerable<int[]> Casos(bool conNegativos)
    {
        var r = new Random(7);
        int[] Aleatorios(int n, int min, int max)
        {
            int[] v = new int[n];
            for (int i = 0; i < n; i++)
                v[i] = r.Next(min, max);
            return v;
        }

        yield return Array.Empty<int>();
        yield return new[] { 5 };
        yield return new[] { 2, 1 };
        yield return new[] { 1, 2 };
        yield return new[] { 3, 3, 3, 3, 3 };
        yield return new[] { 0, 999_999, 0, 999_999, 1 };
        yield return Aleatorios(1023, 0, 50);                  // muchos duplicados, tamaño impar
        yield return Aleatorios(1024, 0, 1_000_000);           // potencia de 2
        yield return Aleatorios(1025, 0, int.MaxValue);        // 10 dígitos
        yield return new[] { int.MaxValue, 0, int.MaxValue - 1 };
        yield return new[] { 9, 8, 7, 6, 5, 4, 3, 2, 1, 0 };
        int[] ordenado = Aleatorios(777, 0, 1000);
        Array.Sort(ordenado);
        yield return ordenado;
        yield return new[] { 1, 2, 3, 1, 2, 3, 1, 2, 3 };       // corridas naturales
        yield return conNegativos ? Aleatorios(999, -500_000, 500_000) : Aleatorios(999, 0, 10);
    }
}
