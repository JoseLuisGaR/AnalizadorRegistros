using System.Text;

namespace AnalizadorRegistros.Interfaz;

/// <summary>
/// TextWriter que envía cada línea completa a un TextBox desde cualquier hilo. Permite que el banco de pruebas
/// (que escribe en un TextWriter) informe su avance en el registro de operaciones de la ventana.
/// </summary>
public sealed class EscritorRegistro : TextWriter
{
    private readonly TextBox _destino;
    private readonly StringBuilder _pendiente = new();
    private readonly object _candado = new();

    public EscritorRegistro(TextBox destino)
    {
        _destino = destino;
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        lock (_candado)
        {
            if (value == '\n')
            {
                string linea = _pendiente.ToString().TrimEnd('\r');
                _pendiente.Clear();
                Agregar(linea + Environment.NewLine);
            }
            else
            {
                _pendiente.Append(value);
            }
        }
    }

    public override void Write(string value)
    {
        if (value is null)
            return;
        foreach (char c in value)
            Write(c);
    }

    public override void WriteLine(string value)
    {
        Write(value);
        Write('\n');
    }

    public override void WriteLine() => Write('\n');

    private void Agregar(string texto)
    {
        if (_destino.IsDisposed)
            return;
        if (_destino.InvokeRequired)
            _destino.BeginInvoke(() => _destino.AppendText(texto));
        else
            _destino.AppendText(texto);
    }
}
