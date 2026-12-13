namespace OrdenamientoBench.Algoritmos;

/// <summary>Los siete métodos evaluados en OrdenamientoBench.</summary>
public enum Algoritmo
{
    Burbuja,
    Quicksort,
    ShellSort,
    Radix,
    Intercalacion,
    MezclaDirecta,
    MezclaNatural
}

/// <summary>Metadatos de un algoritmo del catálogo.</summary>
/// <param name="Id">Valor del enum.</param>
/// <param name="Clave">Identificador para la línea de comandos.</param>
/// <param name="Nombre">Nombre para mostrar.</param>
/// <param name="EsExterno">Trabaja sobre archivo (true) o arreglo en memoria (false).</param>
/// <param name="Estable">Estable al ordenar registros mediante <see cref="Ordenador"/>
/// (los externos lo son porque cada registro se codifica como clave + índice original).</param>
/// <param name="RequiereClaveEntera">Radix (clave no negativa) y externos (cualquier int).</param>
public sealed record AlgoritmoInfo(Algoritmo Id, string Clave, string Nombre, bool EsExterno, bool Estable,
                                   bool RequiereClaveEntera);

public static class Catalogo
{
    public static readonly IReadOnlyList<AlgoritmoInfo> Todos = new List<AlgoritmoInfo>
    {
        new(Algoritmo.Burbuja,       "burbuja",        "Burbuja",        false, true,  false),
        new(Algoritmo.Quicksort,     "quicksort",      "Quicksort",      false, false, false),
        new(Algoritmo.ShellSort,     "shell",          "ShellSort",      false, false, false),
        new(Algoritmo.Radix,         "radix",          "Radix",          false, true,  true),
        new(Algoritmo.Intercalacion, "intercalacion",  "Intercalación",  true,  true,  true),
        new(Algoritmo.MezclaDirecta, "mezcla-directa", "Mezcla directa", true,  true,  true),
        new(Algoritmo.MezclaNatural, "mezcla-natural", "Mezcla natural", true,  true,  true)
    };

    public static AlgoritmoInfo Info(Algoritmo a) => Todos[(int)a];

    public static string ListaClaves => string.Join(", ", Todos.Select(t => t.Clave));

    public static AlgoritmoInfo DesdeClave(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            throw new ArgumentException("Falta el nombre del algoritmo.");

        string t = texto.Trim().ToLowerInvariant();
        AlgoritmoInfo info = Todos.FirstOrDefault(x => x.Clave == t);
        return info ?? throw new ArgumentException($"Algoritmo desconocido: '{texto}'. Opciones: {ListaClaves}");
    }
}
