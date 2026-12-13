namespace OrdenamientoBench.Util;

/// <summary>Error de uso (dato o parámetro inválido): se informa al usuario sin traza de pila.</summary>
public sealed class ErrorDeUso : Exception
{
    public ErrorDeUso(string mensaje) : base(mensaje)
    {
    }
}
