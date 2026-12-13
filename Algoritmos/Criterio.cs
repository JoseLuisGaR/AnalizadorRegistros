namespace OrdenamientoBench.Algoritmos;

/// <summary>
/// Criterio de ordenamiento de un registro: comparador (para Burbuja/Quicksort/ShellSort) y, cuando el campo
/// es numérico entero, la clave entera (para Radix y los externos). Clave = null significa "solo comparación".
/// </summary>
public sealed record Criterio<T>(string Nombre, IComparer<T> Comparador, Func<T, int> Clave);

public static class OrdenMultiple
{
    /// <summary>
    /// Ordena por varios criterios (el primero es el principal).
    ///  - Algoritmo estable: una pasada por criterio, del último al primero (método LSD); la estabilidad
    ///    garantiza que cada pasada conserve el orden de las anteriores entre registros empatados.
    ///  - Algoritmo no estable (Quicksort, ShellSort): una sola pasada con un comparador compuesto
    ///    lexicográfico, porque encadenar pasadas no estables NO preserva los criterios secundarios.
    /// </summary>
    public static IReadOnlyList<InformeOrden> Ordenar<T>(T[] datos, Algoritmo algoritmo,
                                                         IReadOnlyList<(Criterio<T> Criterio, bool Descendente)> criterios)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentNullException.ThrowIfNull(criterios);
        if (criterios.Count == 0)
            throw new ArgumentException("Se requiere al menos un criterio de orden.");

        AlgoritmoInfo info = Catalogo.Info(algoritmo);
        var informes = new List<InformeOrden>();

        if (criterios.Count == 1 || info.Estable)
        {
            for (int i = criterios.Count - 1; i >= 0; i--)
            {
                var (c, desc) = criterios[i];
                informes.Add(Ordenador.Ordenar(datos, algoritmo, c.Comparador, c.Clave, desc));
            }
            return informes;
        }

        informes.Add(Ordenador.Ordenar(datos, algoritmo, Compuesto(criterios), null, false));
        return informes;
    }

    /// <summary>Comparador compuesto (para verificar el resultado de <see cref="Ordenar{T}"/>).</summary>
    public static IComparer<T> Compuesto<T>(IReadOnlyList<(Criterio<T> Criterio, bool Descendente)> criterios)
    {
        var lista = criterios.ToArray();
        return Comparer<T>.Create((x, y) =>
        {
            foreach (var (c, desc) in lista)
            {
                int r = c.Comparador.Compare(x, y);
                if (r != 0)
                    return desc ? -Math.Sign(r) : r;
            }
            return 0;
        });
    }
}
