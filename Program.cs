using System.Globalization;
using AnalizadorRegistros.Interfaz;

namespace AnalizadorRegistros;

internal static class Program
{
    /// <summary>Punto de entrada de la aplicación Windows Forms.</summary>
    [STAThread]
    private static void Main()
    {
        // Números con punto decimal y coma de miles en toda la aplicación (igual que los CSV).
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        ApplicationConfiguration.Initialize();
        Application.Run(new FormPrincipal());
    }
}
