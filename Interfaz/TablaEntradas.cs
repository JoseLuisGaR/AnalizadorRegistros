using System.Globalization;
using AnalizadorRegistros.Dominio;

namespace AnalizadorRegistros.Interfaz;

/// <summary>
/// DataGridView en modo virtual para mostrar arreglos de entradas de cualquier tamaño (100,000 o más filas)
/// sin copiarlas: las celdas se piden al arreglo solo cuando se dibujan.
/// </summary>
public sealed class TablaEntradas : DataGridView
{
    private Entrada[] _datos = Array.Empty<Entrada>();

    public TablaEntradas()
    {
        VirtualMode = true;
        ReadOnly = true;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        RowHeadersVisible = false;
        SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        BackgroundColor = Color.White;
        BorderStyle = BorderStyle.None;
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        ColumnHeadersDefaultCellStyle.Font = new Font(Font, FontStyle.Bold);
        EnableHeadersVisualStyles = true;

        Agregar("#", 70, DataGridViewContentAlignment.MiddleRight);
        Agregar("Marca", 150, DataGridViewContentAlignment.MiddleLeft);
        Agregar("Nivel", 60, DataGridViewContentAlignment.MiddleLeft);
        Agregar("Servicio", 120, DataGridViewContentAlignment.MiddleLeft);
        Agregar("Código", 65, DataGridViewContentAlignment.MiddleRight);
        Agregar("Latencia (ms)", 100, DataGridViewContentAlignment.MiddleRight);
        DataGridViewTextBoxColumn mensaje = Agregar("Mensaje", 200, DataGridViewContentAlignment.MiddleLeft);
        mensaje.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
    }

    /// <summary>Arreglo que se muestra actualmente.</summary>
    public Entrada[] Datos => _datos;

    public void Mostrar(Entrada[] datos)
    {
        _datos = datos ?? Array.Empty<Entrada>();
        RowCount = 0;
        RowCount = _datos.Length;
        Invalidate();
    }

    protected override void OnCellValueNeeded(DataGridViewCellValueEventArgs e)
    {
        base.OnCellValueNeeded(e);
        if (e.RowIndex < 0 || e.RowIndex >= _datos.Length)
            return;

        Entrada x = _datos[e.RowIndex];
        CultureInfo ci = CultureInfo.InvariantCulture;
        e.Value = e.ColumnIndex switch
        {
            0 => (e.RowIndex + 1).ToString("N0", ci),
            1 => x.Marca.ToString("yyyy-MM-dd HH:mm:ss", ci),
            2 => x.Nivel.ToString(),
            3 => x.Servicio,
            4 => x.Codigo.ToString(ci),
            5 => x.LatenciaMs.ToString("N0", ci),
            _ => x.Mensaje
        };
    }

    protected override void OnCellFormatting(DataGridViewCellFormattingEventArgs e)
    {
        base.OnCellFormatting(e);
        if (e.ColumnIndex == 2 && e.RowIndex >= 0 && e.RowIndex < _datos.Length)
        {
            e.CellStyle.ForeColor = _datos[e.RowIndex].Nivel switch
            {
                Nivel.ERROR => Color.FromArgb(0xC6, 0x28, 0x28),
                Nivel.WARN => Color.FromArgb(0xB3, 0x5F, 0x00),
                Nivel.DEBUG => Color.Gray,
                _ => e.CellStyle.ForeColor
            };
        }
    }

    private DataGridViewTextBoxColumn Agregar(string titulo, int ancho, DataGridViewContentAlignment alineacion)
    {
        var c = new DataGridViewTextBoxColumn
        {
            HeaderText = titulo,
            Width = ancho,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        c.DefaultCellStyle.Alignment = alineacion;
        Columns.Add(c);
        return c;
    }
}
