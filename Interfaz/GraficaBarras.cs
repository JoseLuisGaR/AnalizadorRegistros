using System.Drawing.Drawing2D;
using System.Globalization;

namespace AnalizadorRegistros.Interfaz;

/// <summary>Una barra de la gráfica: nombre, valor en ms y si el algoritmo es externo.</summary>
public sealed record Barra(string Nombre, double Valor, bool Externo);

/// <summary>
/// Gráfica de barras horizontales con eje logarítmico, dibujada con GDI+. La escala logarítmica es necesaria
/// porque los tiempos van de décimas de milisegundo (Burbuja con datos ordenados) a decenas de segundos.
/// </summary>
public sealed class GraficaBarras : Control
{
    public static readonly Color ColorInterno = Color.FromArgb(0x1F, 0x3A, 0x5F);
    public static readonly Color ColorExterno = Color.FromArgb(0xE0, 0x7B, 0x39);

    private IReadOnlyList<Barra> _barras = Array.Empty<Barra>();
    private string _titulo = "";

    public GraficaBarras()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        BackColor = Color.White;
    }

    public void Mostrar(string titulo, IReadOnlyList<Barra> barras)
    {
        _titulo = titulo ?? "";
        _barras = barras ?? Array.Empty<Barra>();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var fuente = new Font(Font.FontFamily, 9f);
        using var fuenteTitulo = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
        using var tinta = new SolidBrush(Color.FromArgb(0x33, 0x33, 0x33));
        using var tenue = new SolidBrush(Color.Gray);
        var ci = CultureInfo.InvariantCulture;

        float k = DeviceDpi / 96f; // escala para pantallas con más de 96 ppp
        g.DrawString(_titulo, fuenteTitulo, tinta, 8 * k, 6 * k);
        var validas = _barras.Where(b => b.Valor > 0 && !double.IsNaN(b.Valor)).ToList();
        if (validas.Count == 0)
        {
            g.DrawString("Ejecute el banco de pruebas para ver la gráfica.", fuente, tenue, 8 * k, 32 * k);
            return;
        }

        int izquierda = (int)(112 * k), arriba = (int)(34 * k), derecha = (int)(92 * k), abajo = (int)(44 * k);
        int ancho = Math.Max(10, Width - izquierda - derecha);
        int alto = Math.Max(10, Height - arriba - abajo);

        double minLog = Math.Floor(Math.Log10(validas.Min(b => b.Valor)));
        double maxLog = Math.Ceiling(Math.Log10(validas.Max(b => b.Valor)));
        if (maxLog - minLog < 1)
            maxLog = minLog + 1;
        float X(double v) => izquierda + (float)((Math.Log10(v) - minLog) / (maxLog - minLog) * ancho);

        // Líneas de cada potencia de 10.
        using var rejilla = new Pen(Color.FromArgb(0xE3, 0xE3, 0xE3));
        for (double d = minLog; d <= maxLog; d++)
        {
            float x = X(Math.Pow(10, d));
            g.DrawLine(rejilla, x, arriba, x, arriba + alto);
            string etiqueta = Math.Pow(10, d).ToString(d < 0 ? "0.###" : "#,##0", ci);
            SizeF t = g.MeasureString(etiqueta, fuente);
            g.DrawString(etiqueta, fuente, tenue, x - t.Width / 2, arriba + alto + 2);
        }
        g.DrawString("Tiempo promedio (ms, escala logarítmica)", fuente, tenue, izquierda, arriba + alto + 20 * k);

        float paso = (float)alto / _barras.Count;
        float grueso = Math.Min(26 * k, paso * 0.66f);
        for (int i = 0; i < _barras.Count; i++)
        {
            Barra b = _barras[i];
            float y = arriba + i * paso + (paso - grueso) / 2;
            SizeF tn = g.MeasureString(b.Nombre, fuente);
            g.DrawString(b.Nombre, fuente, tinta, izquierda - tn.Width - 6 * k, y + (grueso - tn.Height) / 2);
            if (b.Valor <= 0 || double.IsNaN(b.Valor))
                continue;

            float x1 = X(b.Valor);
            using var relleno = new SolidBrush(b.Externo ? ColorExterno : ColorInterno);
            g.FillRectangle(relleno, izquierda, y, Math.Max(2, x1 - izquierda), grueso);
            string valor = b.Valor < 1 ? b.Valor.ToString("0.000", ci) : b.Valor < 100 ? b.Valor.ToString("0.00", ci) : b.Valor.ToString("#,##0.0", ci);
            g.DrawString(valor + " ms", fuente, tinta, x1 + 4 * k, y + (grueso - tn.Height) / 2);
        }

        // Leyenda.
        float ly = 8 * k;
        float lx = Width - 190 * k;
        using (var bi = new SolidBrush(ColorInterno))
            g.FillRectangle(bi, lx, ly + 3 * k, 11 * k, 11 * k);
        g.DrawString("Interno", fuente, tinta, lx + 14 * k, ly);
        using (var be = new SolidBrush(ColorExterno))
            g.FillRectangle(be, lx + 80 * k, ly + 3 * k, 11 * k, 11 * k);
        g.DrawString("Externo", fuente, tinta, lx + 94 * k, ly);
    }
}
