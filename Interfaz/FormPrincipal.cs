using System.Diagnostics;
using System.Globalization;
using AnalizadorRegistros.Dominio;
using AnalizadorRegistros.Servicios;
using OrdenamientoBench.Algoritmos;
using OrdenamientoBench.Banco;
using OrdenamientoBench.Util;

namespace AnalizadorRegistros.Interfaz;

/// <summary>
/// Ventana principal de AnalizadorRegistros. Cada pestaña es una operación sobre la bitácora cargada:
/// generar o abrir, ordenar, filtrar, percentiles, fusionar, banco de pruebas y autoprueba. Las operaciones
/// largas se ejecutan en segundo plano (Task.Run) para que la ventana no se congele.
/// </summary>
public sealed class FormPrincipal : Form
{
    private static readonly Color Marino = Color.FromArgb(0x1F, 0x3A, 0x5F);
    private static readonly Color Naranja = Color.FromArgb(0xE0, 0x7B, 0x39);
    private static readonly Color Verde = Color.FromArgb(0x2E, 0x7D, 0x32);
    private static readonly Color Rojo = Color.FromArgb(0xC6, 0x28, 0x28);
    private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    // Estado
    private Entrada[] _bitacora;
    private string _origenBitacora = "";
    private Entrada[] _ultimoOrden;
    private Entrada[] _ultimoFiltro;
    private Entrada[] _ultimaFusion;
    private readonly List<Resultado> _resultados = new();
    private bool _benchActivo;
    private bool _ocupado;

    // Generales
    private readonly TabControl _pestanas = new() { Dock = DockStyle.Fill };
    private readonly TextBox _registro = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
        BackColor = Color.FromArgb(0x1E, 0x1E, 0x1E), ForeColor = Color.FromArgb(0xE8, 0xE8, 0xE8),
        Font = new Font("Consolas", 9.5f), BorderStyle = BorderStyle.None
    };
    private readonly SplitContainer _division = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, FixedPanel = FixedPanel.Panel2 };
    private readonly ToolStripStatusLabel _estado = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft, Text = "Listo." };
    private readonly ToolStripProgressBar _progreso = new() { Width = 220, Visible = false };
    private readonly Label _cabeceraBitacora = new()
    {
        Dock = DockStyle.Right, AutoSize = false, Width = 380, TextAlign = ContentAlignment.MiddleRight,
        ForeColor = Color.White, Padding = new Padding(0, 0, 14, 0), Text = "Sin bitácora cargada"
    };
    private EscritorRegistro _escritor;

    // Bitácora
    private readonly NumericUpDown _nEntradas = Numero(1, 2_000_000, 100_000, 100, 1_000);
    private readonly NumericUpDown _semilla = Numero(int.MinValue, int.MaxValue, 1, 100, separador: false);
    private readonly NumericUpDown _desorden = new() { Minimum = 0, Maximum = 1, Value = 0.02m, DecimalPlaces = 3, Increment = 0.01m, Width = 70 };
    private readonly DateTimePicker _inicio = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:mm", Width = 140, Value = new DateTime(2026, 11, 1) };
    private readonly Label _infoBitacora = Informe();
    private readonly TablaEntradas _tablaBitacora = new();

    // Ordenar
    private readonly ComboBox _criterioOrd = ComboCriterios("tiempo");
    private readonly ComboBox _algOrd = ComboAlgoritmos("mezcla-natural");
    private readonly CheckBox _descOrd = new() { Text = "Descendente", AutoSize = true, Margin = new Padding(10, 6, 3, 3) };
    private readonly Label _infoOrd = Informe();
    private readonly TablaEntradas _tablaOrd = new();

    // Filtrar
    private readonly CheckBox[] _nivelesFil = CasillasNiveles(Nivel.ERROR);
    private readonly CheckedListBox _serviciosFil = new() { CheckOnClick = true, Width = 170, Height = 96, IntegralHeight = false };
    private readonly NumericUpDown _codigoMin = Numero(0, 599, 0, 70);
    private readonly NumericUpDown _latenciaMin = Numero(0, 600_000, 500, 90, 100);
    private readonly DateTimePicker _desde = Fecha();
    private readonly DateTimePicker _hasta = Fecha();
    private readonly ComboBox _criterioFil = ComboCriterios("latencia");
    private readonly ComboBox _algFil = ComboAlgoritmos("radix");
    private readonly CheckBox _descFil = new() { Text = "Descendente", Checked = true, AutoSize = true, Margin = new Padding(10, 6, 3, 3) };
    private readonly Label _infoFil = Informe();
    private readonly TablaEntradas _tablaFil = new();

    // Percentiles
    private readonly CheckBox _porServicio = new() { Text = "Por servicio", Checked = true, AutoSize = true, Margin = new Padding(8, 6, 12, 3) };
    private readonly CheckBox[] _nivelesPer = CasillasNiveles(Nivel.DEBUG, Nivel.INFO, Nivel.WARN, Nivel.ERROR);
    private readonly ComboBox _algPer = ComboAlgoritmos("radix");
    private readonly Label _infoPer = Informe();
    private readonly DataGridView _tablaPer = TablaSimple();

    // Fusionar
    private readonly TextBox _archivoA = new() { Width = 330 };
    private readonly TextBox _archivoB = new() { Width = 330 };
    private readonly ComboBox _algPrevio = ComboAlgoritmos("mezcla-natural", soloExternos: true);
    private readonly Label _infoFus = Informe();
    private readonly TablaEntradas _tablaFus = new();

    // Banco de pruebas
    private readonly TextBox _tamanos = new() { Text = "10000, 50000, 100000", Width = 170 };
    private readonly NumericUpDown _reps = Numero(1, 1000, 3, 55);
    private readonly NumericUpDown _repsBurbuja = Numero(1, 1000, 1, 55);
    private readonly NumericUpDown _semillaBench = Numero(int.MinValue, int.MaxValue, 20251103, 100, separador: false);
    private readonly CheckedListBox _algoritmosBench = new() { CheckOnClick = true, Width = 150, Height = 96, IntegralHeight = false, MultiColumn = false };
    private readonly Label _infoBench = Informe();
    private readonly DataGridView _tablaBench = TablaSimple();
    private readonly ComboBox _condGraf = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly ComboBox _nGraf = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
    private readonly GraficaBarras _grafica = new() { Dock = DockStyle.Fill };

    // Autoprueba
    private readonly Label _infoPrueba = Informe();
    private readonly TextBox _salidaPrueba = new()
    {
        Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        Font = new Font("Consolas", 10f), BackColor = Color.White
    };

    public FormPrincipal()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "AnalizadorRegistros — ordenamiento de bitácoras";
        Font = new Font("Segoe UI", 9f);
        Size = new Size(1240, 820);
        MinimumSize = new Size(1000, 660);
        StartPosition = FormStartPosition.CenterScreen;

        _escritor = new EscritorRegistro(_registro);

        _pestanas.TabPages.Add(CrearPestanaBitacora());
        _pestanas.TabPages.Add(CrearPestanaOrdenar());
        _pestanas.TabPages.Add(CrearPestanaFiltrar());
        _pestanas.TabPages.Add(CrearPestanaPercentiles());
        _pestanas.TabPages.Add(CrearPestanaFusionar());
        _pestanas.TabPages.Add(CrearPestanaBanco());
        _pestanas.TabPages.Add(CrearPestanaAutoprueba());

        var tituloRegistro = new Label
        {
            Text = "Registro de operaciones", Dock = DockStyle.Top, Height = 22, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold), ForeColor = Marino, Padding = new Padding(4, 0, 0, 0)
        };
        _division.Panel1.Controls.Add(_pestanas);
        _division.Panel2.Controls.Add(_registro);
        _division.Panel2.Controls.Add(tituloRegistro);

        var barraEstado = new StatusStrip();
        barraEstado.Items.Add(_estado);
        barraEstado.Items.Add(_progreso);

        Controls.Add(_division);
        Controls.Add(CrearCabecera());
        Controls.Add(barraEstado);
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _division.SplitterDistance = Math.Max(200, _division.Height - LogicalToDeviceUnits(170));
        Registrar("AnalizadorRegistros listo. Genere una bitácora o abra un CSV en la pestaña «Bitácora».");
        foreach (string aviso in BancoDePruebas.Advertencias())
            Registrar("Aviso: " + aviso);
    }

    // ==================================================================
    // Construcción de la interfaz
    // ==================================================================
    private Control CrearCabecera()
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Marino };
        var titulo = new Label
        {
            Text = "AnalizadorRegistros", AutoSize = true, ForeColor = Color.White,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold), Location = new Point(14, 6)
        };
        var subtitulo = new Label
        {
            Text = "Filtrado y análisis de bitácoras con 7 algoritmos de ordenamiento · Estructura de Datos, Tarea 5.2",
            AutoSize = true, ForeColor = Color.FromArgb(0xC8, 0xD6, 0xE5), Location = new Point(16, 36)
        };
        panel.Controls.Add(_cabeceraBitacora);
        panel.Controls.Add(titulo);
        panel.Controls.Add(subtitulo);
        return panel;
    }

    private TabPage CrearPestanaBitacora()
    {
        var generar = Boton("Generar bitácora", async (_, _) => await GenerarAsync(), principal: true);
        var abrir = Boton("Abrir CSV…", async (_, _) => await AbrirAsync());
        var guardar = Boton("Guardar CSV…", (_, _) => Guardar(_bitacora, "bitacora.csv"));

        var fila = Fila(
            Etiqueta("Entradas:"), _nEntradas, Etiqueta("Semilla:"), _semilla, Etiqueta("Desorden:"), _desorden,
            Etiqueta("Inicio:"), _inicio, generar, Separador(), abrir, guardar);
        return Pestana("Bitácora", fila, _infoBitacora, _tablaBitacora);
    }

    private TabPage CrearPestanaOrdenar()
    {
        var ordenar = Boton("Ordenar", async (_, _) => await OrdenarAsync(), principal: true);
        var guardar = Boton("Guardar resultado…", (_, _) => Guardar(_ultimoOrden, "bitacora_ordenada.csv"));
        var fila = Fila(Etiqueta("Ordenar por:"), _criterioOrd, Etiqueta("Algoritmo:"), _algOrd, _descOrd, ordenar, guardar);
        var nota = Nota("Se ordena una copia de la bitácora. Radix y los externos (Intercalación, Mezcla directa, Mezcla natural) " +
                        "admiten todos los criterios excepto «servicio».");
        return Pestana("Ordenar", fila, nota, _infoOrd, _tablaOrd);
    }

    private TabPage CrearPestanaFiltrar()
    {
        var filtrar = Boton("Filtrar y ordenar", async (_, _) => await FiltrarAsync(), principal: true);
        var guardar = Boton("Guardar resultado…", (_, _) => Guardar(_ultimoFiltro, "bitacora_filtrada.csv"));

        var niveles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(3, 0, 12, 0), WrapContents = false };
        niveles.Controls.AddRange(_nivelesFil);
        var rangos = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, RowCount = 2, Margin = new Padding(6, 0, 3, 0) };
        rangos.Controls.Add(Etiqueta("Código mínimo:"), 0, 0);
        rangos.Controls.Add(_codigoMin, 1, 0);
        rangos.Controls.Add(Etiqueta("Latencia mínima (ms):"), 2, 0);
        rangos.Controls.Add(_latenciaMin, 3, 0);
        rangos.Controls.Add(Etiqueta("Desde:"), 0, 1);
        rangos.Controls.Add(_desde, 1, 1);
        rangos.Controls.Add(Etiqueta("Hasta:"), 2, 1);
        rangos.Controls.Add(_hasta, 3, 1);
        var fila1 = Fila(Etiqueta("Niveles:"), niveles, Etiqueta("Servicios:"), _serviciosFil, rangos);
        var fila2 = Fila(
            Etiqueta("Ordenar por:"), _criterioFil, Etiqueta("Algoritmo:"), _algFil, _descFil, filtrar, guardar);
        return Pestana("Filtrar", fila1, fila2, _infoFil, _tablaFil);
    }

    private TabPage CrearPestanaPercentiles()
    {
        var calcular = Boton("Calcular percentiles", async (_, _) => await PercentilesAsync(), principal: true);
        var controles = new List<Control> { _porServicio, Etiqueta("Niveles:") };
        controles.AddRange(_nivelesPer);
        controles.AddRange(new Control[] { Etiqueta("Algoritmo:"), _algPer, calcular });
        var fila = Fila(controles.ToArray());
        var nota = Nota("Método del rango más cercano: P(p) = x[⌈p·n/100⌉] sobre las latencias ordenadas. Latencias en ms.");

        AgregarColumna(_tablaPer, "Servicio", 160, false);
        foreach (string c in new[] { "n", "p50", "p90", "p95", "p99", "Máximo", "Orden (ms)" })
            AgregarColumna(_tablaPer, c, 100, true);
        return Pestana("Percentiles", fila, nota, _infoPer, _tablaPer);
    }

    private TabPage CrearPestanaFusionar()
    {
        var examinarA = Boton("Examinar…", (_, _) => Examinar(_archivoA));
        var examinarB = Boton("Examinar…", (_, _) => Examinar(_archivoB));
        var fusionar = Boton("Fusionar", async (_, _) => await FusionarAsync(), principal: true);
        var guardar = Boton("Guardar resultado…", (_, _) => Guardar(_ultimaFusion, "bitacora_fusionada.csv"));
        var fila1 = Fila(Etiqueta("Bitácora A:"), _archivoA, examinarA, Etiqueta("Bitácora B:"), _archivoB, examinarB);
        var fila2 = Fila(Etiqueta("Si alguna no está ordenada, ordenarla con:"), _algPrevio, fusionar, guardar);
        var nota = Nota("Une dos bitácoras por tiempo con la intercalación externa Θ(n+m) sobre archivos temporales.");
        return Pestana("Fusionar", fila1, fila2, nota, _infoFus, _tablaFus);
    }

    private TabPage CrearPestanaBanco()
    {
        foreach (AlgoritmoInfo a in Catalogo.Todos)
            _algoritmosBench.Items.Add(a, true);
        _algoritmosBench.DisplayMember = nameof(AlgoritmoInfo.Nombre);

        var ejecutar = Boton("Ejecutar banco de pruebas", async (_, _) => await BancoAsync(), principal: true);
        var exportar = Boton("Exportar CSV…", (_, _) => ExportarBanco());
        exportar.Margin = ejecutar.Margin;
        var botones = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        botones.Controls.Add(ejecutar);
        botones.Controls.Add(exportar);
        var fila = Fila(
            Etiqueta("Tamaños (n):"), _tamanos, Etiqueta("Repeticiones:"), _reps, Etiqueta("Rep. Burbuja:"), _repsBurbuja,
            Etiqueta("Semilla:"), _semillaBench, Etiqueta("Algoritmos:"), _algoritmosBench, botones);
        var nota = Nota("Enteros aleatorios en [0, 999 999] con semilla fija · condiciones aleatorio, ordenado e inverso · " +
                        "calentamiento del JIT · se cronometra solo el algoritmo · cada salida se compara con Array.Sort.");

        foreach (var (t, w, num) in new[]
                 {
                     ("Algoritmo", 100, false), ("Tipo", 55, false), ("n", 62, true), ("Condición", 70, false),
                     ("Promedio (ms)", 92, true), ("Mínimo (ms)", 82, true), ("Reps", 38, true), ("Pasadas", 56, true),
                     ("Correcto", 60, false), ("Modelo", 95, false)
                 })
            AgregarColumna(_tablaBench, t, w, num);

        _condGraf.Items.AddRange(Enum.GetValues<Condicion>().Cast<object>().ToArray());
        _condGraf.SelectedIndex = 0;
        _condGraf.SelectedIndexChanged += (_, _) => ActualizarGrafica();
        _nGraf.SelectedIndexChanged += (_, _) => ActualizarGrafica();
        _nGraf.FormatString = "N0";
        _nGraf.FormattingEnabled = true;

        var filaGraf = Fila(Etiqueta("Gráfica — condición:"), _condGraf, Etiqueta("n:"), _nGraf);
        var panelGraf = new Panel { Dock = DockStyle.Fill };
        panelGraf.Controls.Add(_grafica);
        panelGraf.Controls.Add(filaGraf);

        // Tabla a la izquierda y gráfica a la derecha, mitad y mitad.
        var division = new TableLayoutPanel { ColumnCount = 2, RowCount = 1 };
        division.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        division.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        division.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _tablaBench.Dock = DockStyle.Fill;
        panelGraf.Margin = new Padding(8, 0, 0, 0);
        division.Controls.Add(_tablaBench, 0, 0);
        division.Controls.Add(panelGraf, 1, 0);
        return Pestana("Banco de pruebas", fila, nota, _infoBench, division);
    }

    private TabPage CrearPestanaAutoprueba()
    {
        var ejecutar = Boton("Ejecutar autoprueba", async (_, _) => await AutopruebaAsync(), principal: true);
        var fila = Fila(ejecutar);
        var nota = Nota("Casos límite, duplicados, negativos, tamaños impares y potencias de 2, valores de 10 dígitos, " +
                        "estabilidad, orden descendente y validaciones de entrada.");
        return Pestana("Autoprueba", fila, nota, _infoPrueba, _salidaPrueba);
    }

    // ==================================================================
    // Operaciones
    // ==================================================================
    private async Task GenerarAsync()
    {
        int n = (int)_nEntradas.Value;
        int semilla = (int)_semilla.Value;
        double desorden = (double)_desorden.Value;
        DateTime inicio = _inicio.Value;

        await Trabajar("Generando bitácora…", async () =>
        {
            var reloj = Stopwatch.StartNew();
            var (datos, corridas) = await Task.Run(() =>
            {
                Entrada[] d = Analizador.Generar(n, semilla, desorden, inicio);
                return (d, Analizador.Corridas(d, "tiempo"));
            });
            EstablecerBitacora(datos, $"generada, semilla {semilla}");
            Registrar($"Se generaron {n:N0} entradas con {corridas:N0} corridas ordenadas por tiempo " +
                      $"(desorden {desorden:0.###}) en {reloj.Elapsed.TotalMilliseconds:N0} ms.");
        });
    }

    private async Task AbrirAsync()
    {
        using var dialogo = new OpenFileDialog { Filter = "Bitácora CSV (*.csv)|*.csv|Todos los archivos (*.*)|*.*", Title = "Abrir bitácora" };
        string ejemplos = Path.Combine(AppContext.BaseDirectory, "datos");
        if (Directory.Exists(ejemplos))
            dialogo.InitialDirectory = ejemplos;
        if (dialogo.ShowDialog(this) != DialogResult.OK)
            return;

        string ruta = dialogo.FileName;
        await Trabajar("Leyendo CSV…", async () =>
        {
            var (datos, corridas) = await Task.Run(() =>
            {
                Entrada[] d = Analizador.Cargar(ruta);
                return (d, Analizador.Corridas(d, "tiempo"));
            });
            EstablecerBitacora(datos, Path.GetFileName(ruta));
            Registrar($"Se leyeron {datos.Length:N0} entradas de {ruta} ({corridas:N0} corridas ordenadas por tiempo).");
        });
    }

    private async Task OrdenarAsync()
    {
        if (!HayBitacora())
            return;
        string criterio = (string)_criterioOrd.SelectedItem;
        var alg = (AlgoritmoInfo)_algOrd.SelectedItem;
        bool desc = _descOrd.Checked;
        if (!Compatible(alg, criterio) || !ConfirmarLento(alg, _bitacora.Length))
            return;

        await Trabajar($"Ordenando con {alg.Nombre}…", async () =>
        {
            Entrada[] origen = _bitacora;
            ResultadoOrden r = await Task.Run(() => Analizador.Ordenar(origen, criterio, alg, desc));
            _ultimoOrden = r.Datos;
            _tablaOrd.Mostrar(r.Datos);
            double media = r.CorridasAntes == 0 ? 0 : (double)r.Datos.Length / r.CorridasAntes;
            string texto = $"{r.Informe}. La bitácora tenía {r.CorridasAntes:N0} corridas ascendentes por «{r.Criterio}» " +
                           $"(longitud media {media:F1}). Resultado verificado.";
            MostrarInforme(_infoOrd, texto, Verde);
            Registrar($"Ordenar por {r.Criterio}{(desc ? " (desc)" : "")}: {texto}");
        });
    }

    private async Task FiltrarAsync()
    {
        if (!HayBitacora())
            return;

        var niveles = _nivelesFil.Where(c => c.Checked).Select(c => (Nivel)c.Tag).ToHashSet();
        if (niveles.Count == 0)
        {
            Aviso("Elija al menos un nivel.");
            return;
        }
        var servicios = _serviciosFil.CheckedItems.Cast<string>().ToHashSet(StringComparer.Ordinal);
        if (servicios.Count == 0)
        {
            Aviso("Elija al menos un servicio.");
            return;
        }
        var filtro = new FiltroBitacora(
            niveles.Count == 4 ? null : niveles,
            servicios.Count == _serviciosFil.Items.Count ? null : servicios,
            _desde.Checked ? _desde.Value : DateTime.MinValue,
            _hasta.Checked ? _hasta.Value : DateTime.MaxValue,
            (int)_codigoMin.Value, (int)_latenciaMin.Value);
        string criterio = (string)_criterioFil.SelectedItem;
        var alg = (AlgoritmoInfo)_algFil.SelectedItem;
        bool desc = _descFil.Checked;
        if (!Compatible(alg, criterio))
            return;

        await Trabajar("Filtrando…", async () =>
        {
            Entrada[] todas = _bitacora;
            Entrada[] filtradas = await Task.Run(() => Analizador.Filtrar(todas, filtro));
            if (filtradas.Length == 0)
            {
                _ultimoFiltro = null;
                _tablaFil.Mostrar(null);
                MostrarInforme(_infoFil, $"Ninguna de las {todas.Length:N0} entradas cumple el filtro.", Rojo);
                Registrar("Filtrar: ninguna entrada cumple el filtro.");
                return;
            }
            if (!ConfirmarLento(alg, filtradas.Length))
                return;

            ResultadoOrden r = await Task.Run(() => Analizador.Ordenar(filtradas, criterio, alg, desc));
            _ultimoFiltro = r.Datos;
            _tablaFil.Mostrar(r.Datos);
            string texto = $"{filtradas.Length:N0} de {todas.Length:N0} entradas cumplen el filtro. {r.Informe}.";
            MostrarInforme(_infoFil, texto, Verde);
            Registrar($"Filtrar ({DescribirFiltro(filtro)}), ordenado por {criterio}{(desc ? " desc" : "")}: {texto}");
        });
    }

    private async Task PercentilesAsync()
    {
        if (!HayBitacora())
            return;
        var niveles = _nivelesPer.Where(c => c.Checked).Select(c => (Nivel)c.Tag).ToHashSet();
        if (niveles.Count == 0)
        {
            Aviso("Elija al menos un nivel.");
            return;
        }
        bool porServicio = _porServicio.Checked;
        var alg = (AlgoritmoInfo)_algPer.SelectedItem;
        if (!ConfirmarLento(alg, _bitacora.Length))
            return;

        await Trabajar("Calculando percentiles…", async () =>
        {
            Entrada[] todas = _bitacora;
            List<FilaPercentil> filas = await Task.Run(() =>
                Analizador.Percentiles(todas, niveles.Count == 4 ? null : niveles, porServicio, alg));

            _tablaPer.Rows.Clear();
            foreach (FilaPercentil f in filas)
            {
                _tablaPer.Rows.Add(f.Servicio, f.N.ToString("N0", Ci), f.P50.ToString("N0", Ci), f.P90.ToString("N0", Ci),
                    f.P95.ToString("N0", Ci), f.P99.ToString("N0", Ci), f.Maximo.ToString("N0", Ci), f.OrdenMs.ToString("F3", Ci));
            }
            string texto = $"Percentiles de latencia de {filas.Sum(f => f.N):N0} entradas en {filas.Count} grupo(s); " +
                           $"latencias ordenadas con {alg.Nombre} en {filas.Sum(f => f.OrdenMs):F3} ms en total.";
            MostrarInforme(_infoPer, texto, Verde);
            Registrar("Percentiles: " + texto);
            foreach (FilaPercentil f in filas)
                Registrar($"   {f.Servicio,-14} n={f.N,7:N0}  p50={f.P50,5:N0}  p90={f.P90,5:N0}  p95={f.P95,5:N0}  p99={f.P99,6:N0}  máx={f.Maximo,7:N0}");
        });
    }

    private async Task FusionarAsync()
    {
        string a = _archivoA.Text.Trim(), b = _archivoB.Text.Trim();
        if (a.Length == 0 || b.Length == 0)
        {
            Aviso("Elija las dos bitácoras que se van a fusionar.");
            return;
        }
        var previo = (AlgoritmoInfo)_algPrevio.SelectedItem;

        await Trabajar("Fusionando…", async () =>
        {
            ResultadoFusion r = await Task.Run(() =>
                Analizador.Fusionar(Analizador.Cargar(a), Path.GetFileName(a), Analizador.Cargar(b), Path.GetFileName(b), previo));
            _ultimaFusion = r.Datos;
            _tablaFus.Mostrar(r.Datos);
            foreach (string m in r.Mensajes)
                Registrar("Fusionar: " + m);
            string texto = $"Intercalación de {r.Datos.Length:N0} entradas en {r.IntercalacionMs:F3} ms " +
                           $"(total con preparación {r.TotalMs:F3} ms). Resultado verificado por tiempo.";
            MostrarInforme(_infoFus, texto, Verde);
            Registrar("Fusionar: " + texto);
        });
    }

    private async Task BancoAsync()
    {
        List<int> tamanos;
        try
        {
            tamanos = _tamanos.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => Validacion.Entero(t.Replace("_", ""), "Tamaños", 2, 50_000_000))
                .Distinct().ToList();
        }
        catch (ErrorDeUso ex)
        {
            Aviso(ex.Message);
            return;
        }
        var algs = _algoritmosBench.CheckedItems.Cast<AlgoritmoInfo>().ToList();
        if (tamanos.Count == 0 || algs.Count == 0)
        {
            Aviso("Indique al menos un tamaño y un algoritmo.");
            return;
        }
        if (algs.Any(x => x.Id == Algoritmo.Burbuja) && tamanos.Max() > 200_000 &&
            MessageBox.Show(this, "Burbuja con más de 200,000 datos puede tardar muchos minutos. ¿Continuar?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        int reps = (int)_reps.Value, repsBurbuja = (int)_repsBurbuja.Value, semilla = (int)_semillaBench.Value;
        int total = algs.Count * tamanos.Count * 3;

        _resultados.Clear();
        _tablaBench.Rows.Clear();
        _nGraf.Items.Clear();
        _nGraf.Items.AddRange(tamanos.Cast<object>().ToArray());
        _nGraf.SelectedIndex = _nGraf.Items.Count - 1;
        _grafica.Mostrar("", null);
        MostrarInforme(_infoBench, $"Midiendo {total} combinaciones…", Marino);

        await Trabajar("Ejecutando banco de pruebas…", async () =>
        {
            _progreso.Style = ProgressBarStyle.Continuous;
            _progreso.Maximum = total;
            _progreso.Value = 0;
            _escritor.WriteLine("");
            _escritor.WriteLine("=== Banco de pruebas ===");
            _escritor.WriteLine(BancoDePruebas.Entorno(semilla, reps, repsBurbuja));
            foreach (string aviso in BancoDePruebas.Advertencias())
                _escritor.WriteLine("Aviso: " + aviso);

            _benchActivo = true;
            var avance = new Progress<Resultado>(r =>
            {
                if (!_benchActivo)
                    return;
                _resultados.Add(r);
                AgregarFilaBanco(r);
                _progreso.Value = Math.Min(_progreso.Maximum, _resultados.Count);
                _estado.Text = $"Banco de pruebas: {_resultados.Count} de {total} mediciones…";
                ActualizarGrafica();
            });

            List<Resultado> rs;
            try
            {
                rs = await Task.Run(() => BancoDePruebas.Ejecutar(algs, tamanos, reps, repsBurbuja, semilla, null, _escritor, avance));
            }
            finally
            {
                _benchActivo = false;
            }

            _resultados.Clear();
            _resultados.AddRange(rs);
            _tablaBench.Rows.Clear();
            foreach (Resultado r in rs)
                AgregarFilaBanco(r);
            BancoDePruebas.ImprimirTablas(rs, tamanos, _escritor);
            ActualizarGrafica();

            int malos = rs.Count(r => !r.Correcto);
            if (malos == 0)
                MostrarInforme(_infoBench, $"{rs.Count} mediciones terminadas; todas produjeron la misma salida que Array.Sort.", Verde);
            else
                MostrarInforme(_infoBench, $"ATENCIÓN: {malos} de {rs.Count} mediciones con resultado incorrecto.", Rojo);
        });
    }

    private async Task AutopruebaAsync()
    {
        await Trabajar("Ejecutando autoprueba…", async () =>
        {
            var salida = new StringWriter();
            int codigo = await Task.Run(() => Autoprueba.Ejecutar(salida));
            string texto = salida.ToString().TrimEnd().Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            _salidaPrueba.Text = texto;
            string resumen = texto.Split('\n').Last().Trim();
            Registrar(texto);
            MostrarInforme(_infoPrueba, resumen, codigo == 0 ? Verde : Rojo);
        });
    }

    // ==================================================================
    // Banco de pruebas: tabla y gráfica
    // ==================================================================
    private void AgregarFilaBanco(Resultado r)
    {
        int i = _tablaBench.Rows.Add(r.Algoritmo.Nombre, r.Algoritmo.EsExterno ? "Externo" : "Interno", r.N.ToString("N0", Ci),
            r.Condicion.ToString(), FormatoMs(r.PromedioMs), FormatoMs(r.MinimoMs), r.Repeticiones,
            r.Algoritmo.EsExterno ? r.Pasadas.ToString(Ci) : "—", r.Correcto ? "Sí" : "NO",
            BancoDePruebas.ModeloTeorico(r.Algoritmo.Id, r.Condicion));
        if (!r.Correcto)
            _tablaBench.Rows[i].DefaultCellStyle.ForeColor = Rojo;
        _tablaBench.FirstDisplayedScrollingRowIndex = i;
    }

    private void ActualizarGrafica()
    {
        if (_condGraf.SelectedItem is not Condicion cond || _nGraf.SelectedItem is not int n)
        {
            _grafica.Mostrar("", null);
            return;
        }
        var barras = _resultados.Where(r => r.Condicion == cond && r.N == n)
            .OrderBy(r => r.Algoritmo.Id)
            .Select(r => new Barra(r.Algoritmo.Nombre, r.PromedioMs, r.Algoritmo.EsExterno))
            .ToList();
        _grafica.Mostrar($"Condición {cond}, n = {n.ToString("N0", Ci)}", barras);
    }

    private void ExportarBanco()
    {
        if (_resultados.Count == 0 || _benchActivo)
        {
            Aviso("Primero ejecute el banco de pruebas.");
            return;
        }
        using var dialogo = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "resultados_benchmark.csv" };
        if (dialogo.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            BancoDePruebas.ExportarCsv(_resultados, dialogo.FileName);
            Registrar($"Resultados del banco de pruebas exportados a {dialogo.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error("Error de archivo", ex.Message);
        }
    }

    // ==================================================================
    // Utilidades de estado
    // ==================================================================
    private async Task Trabajar(string estado, Func<Task> accion)
    {
        if (_ocupado)
            return;
        _ocupado = true;
        _pestanas.Enabled = false;
        UseWaitCursor = true;
        _estado.Text = estado;
        _progreso.Style = ProgressBarStyle.Marquee;
        _progreso.Visible = true;
        try
        {
            await accion();
            _estado.Text = "Listo.";
        }
        catch (Exception ex) when (ex is ErrorDeUso or ArgumentException)
        {
            _estado.Text = "Dato inválido.";
            Registrar("Error: " + ex.Message);
            Error("Dato inválido", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _estado.Text = "Error de archivo.";
            Registrar("Error de archivo: " + ex.Message);
            Error("Error de archivo", ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            _estado.Text = "Error interno.";
            Registrar("Error interno: " + ex.Message);
            Error("Error interno", ex.Message);
        }
        finally
        {
            _progreso.Visible = false;
            UseWaitCursor = false;
            _pestanas.Enabled = true;
            _ocupado = false;
        }
    }

    private void EstablecerBitacora(Entrada[] datos, string origen)
    {
        _bitacora = datos;
        _origenBitacora = origen;
        _tablaBitacora.Mostrar(datos);
        long corridas = Analizador.Corridas(datos, "tiempo");
        string texto = $"{datos.Length:N0} entradas ({origen}) · {corridas:N0} corridas ordenadas por tiempo " +
                       $"(longitud media {(corridas == 0 ? 0 : (double)datos.Length / corridas):F1}).";
        MostrarInforme(_infoBitacora, texto, Marino);
        _cabeceraBitacora.Text = $"Bitácora: {datos.Length:N0} entradas · {_origenBitacora}";

        _serviciosFil.Items.Clear();
        foreach (string s in datos.Select(e => e.Servicio).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal))
            _serviciosFil.Items.Add(s, true);

        DateTime min = datos.Length == 0 ? DateTime.Today : datos.Min(e => e.Marca);
        DateTime max = datos.Length == 0 ? DateTime.Today : datos.Max(e => e.Marca);
        _desde.Value = min;
        _hasta.Value = max;
        _desde.Checked = false;
        _hasta.Checked = false;

        _ultimoOrden = _ultimoFiltro = null;
        _tablaOrd.Mostrar(null);
        _tablaFil.Mostrar(null);
        _tablaPer.Rows.Clear();
        _infoOrd.Text = _infoFil.Text = _infoPer.Text = "";
    }

    private bool HayBitacora()
    {
        if (_bitacora is { Length: > 0 })
            return true;
        Aviso("Primero genere una bitácora o abra un CSV en la pestaña «Bitácora».");
        return false;
    }

    private bool Compatible(AlgoritmoInfo alg, string criterio)
    {
        if (Analizador.Admite(alg, criterio))
            return true;
        Aviso($"{alg.Nombre} necesita un criterio numérico entero y «{criterio}» no lo es. Elija Burbuja, Quicksort o ShellSort.");
        return false;
    }

    private bool ConfirmarLento(AlgoritmoInfo alg, int n)
    {
        if (alg.Id != Algoritmo.Burbuja || n <= 20_000)
            return true;
        return MessageBox.Show(this,
            $"Burbuja es O(n²): con {n:N0} registros puede tardar desde varios segundos hasta más de un minuto. ¿Continuar?",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    private void Guardar(Entrada[] datos, string nombre)
    {
        if (datos is null || datos.Length == 0)
        {
            Aviso("No hay resultado para guardar.");
            return;
        }
        using var dialogo = new SaveFileDialog { Filter = "Bitácora CSV (*.csv)|*.csv", FileName = nombre };
        if (dialogo.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            Analizador.Guardar(dialogo.FileName, datos);
            Registrar($"Se guardaron {datos.Length:N0} entradas en {dialogo.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error("Error de archivo", ex.Message);
        }
    }

    private void Examinar(TextBox destino)
    {
        using var dialogo = new OpenFileDialog { Filter = "Bitácora CSV (*.csv)|*.csv|Todos los archivos (*.*)|*.*" };
        if (dialogo.ShowDialog(this) == DialogResult.OK)
            destino.Text = dialogo.FileName;
    }

    private static string DescribirFiltro(FiltroBitacora f)
    {
        var partes = new List<string>();
        if (f.Niveles is not null)
            partes.Add("nivel " + string.Join("/", f.Niveles.OrderBy(n => n)));
        if (f.Servicios is not null)
            partes.Add("servicio " + string.Join("/", f.Servicios.OrderBy(s => s, StringComparer.Ordinal)));
        if (f.CodigoMin > 0)
            partes.Add($"código ≥ {f.CodigoMin}");
        if (f.LatenciaMin > 0)
            partes.Add($"latencia ≥ {f.LatenciaMin:N0} ms");
        if (f.Desde != DateTime.MinValue)
            partes.Add($"desde {f.Desde:yyyy-MM-dd HH:mm}");
        if (f.Hasta != DateTime.MaxValue)
            partes.Add($"hasta {f.Hasta:yyyy-MM-dd HH:mm}");
        return partes.Count == 0 ? "sin condiciones" : string.Join(", ", partes);
    }

    private static string FormatoMs(double ms) =>
        ms < 1 ? ms.ToString("0.000", Ci) : ms < 100 ? ms.ToString("0.00", Ci) : ms.ToString("#,##0.0", Ci);

    private void Registrar(string mensaje) =>
        _registro.AppendText($"[{DateTime.Now:HH:mm:ss}] {mensaje}{Environment.NewLine}");

    private static void MostrarInforme(Label etiqueta, string texto, Color color)
    {
        etiqueta.Text = texto;
        etiqueta.ForeColor = color;
    }

    private void Aviso(string mensaje) =>
        MessageBox.Show(this, mensaje, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);

    private void Error(string titulo, string mensaje) =>
        MessageBox.Show(this, mensaje, titulo, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ==================================================================
    // Fábricas de controles
    // ==================================================================
    private static TabPage Pestana(string titulo, params Control[] deArribaAAbajo)
    {
        var pagina = new TabPage(titulo) { Padding = new Padding(6), BackColor = Color.White, UseVisualStyleBackColor = false };
        // El último control llena el espacio; los demás se apilan arriba en el orden dado.
        Control relleno = deArribaAAbajo[^1];
        relleno.Dock = DockStyle.Fill;
        pagina.Controls.Add(relleno);
        for (int i = deArribaAAbajo.Length - 2; i >= 0; i--)
        {
            deArribaAAbajo[i].Dock = DockStyle.Top;
            pagina.Controls.Add(deArribaAAbajo[i]);
        }
        return pagina;
    }

    private static FlowLayoutPanel Fila(params Control[] controles)
    {
        var fila = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            Padding = new Padding(0, 2, 0, 4)
        };
        fila.Controls.AddRange(controles);
        return fila;
    }

    private static Label Etiqueta(string texto) =>
        new() { Text = texto, AutoSize = true, Margin = new Padding(8, 7, 2, 3) };

    private static Label Separador() =>
        new() { AutoSize = false, Width = 1, Height = 24, BackColor = Color.Silver, Margin = new Padding(10, 3, 10, 3) };

    private static Label Informe() =>
        new() { AutoSize = false, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Padding = new Padding(2, 0, 0, 0) };

    private static Label Nota(string texto) =>
        new() { Text = texto, AutoSize = false, Height = 22, ForeColor = Color.DimGray, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(2, 0, 0, 0) };

    private static Button Boton(string texto, EventHandler alPulsar, bool principal = false)
    {
        var b = new Button { Text = texto, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 28), Margin = new Padding(8, 2, 3, 3), Padding = new Padding(6, 0, 6, 0) };
        if (principal)
        {
            b.BackColor = Naranja;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        }
        b.Click += alPulsar;
        return b;
    }

    private static NumericUpDown Numero(decimal min, decimal max, decimal valor, int ancho, decimal incremento = 1, bool separador = true) =>
        new() { Minimum = min, Maximum = max, Value = valor, Width = ancho, ThousandsSeparator = separador, Increment = incremento, TextAlign = HorizontalAlignment.Right };

    private static DateTimePicker Fecha() =>
        new() { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd HH:mm:ss", Width = 165, ShowCheckBox = true, Checked = false };

    private static ComboBox ComboCriterios(string inicial)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        c.Items.AddRange(Analizador.NombresCriterio.Cast<object>().ToArray());
        c.SelectedItem = inicial;
        return c;
    }

    private static ComboBox ComboAlgoritmos(string claveInicial, bool soloExternos = false)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140, DisplayMember = nameof(AlgoritmoInfo.Nombre) };
        foreach (AlgoritmoInfo a in Catalogo.Todos.Where(a => !soloExternos || a.EsExterno))
            c.Items.Add(a);
        c.SelectedItem = Catalogo.DesdeClave(claveInicial);
        return c;
    }

    private static CheckBox[] CasillasNiveles(params Nivel[] marcados) =>
        Enum.GetValues<Nivel>().Select(n => new CheckBox
        {
            Text = n.ToString(), Tag = n, Checked = marcados.Contains(n), AutoSize = true, Margin = new Padding(3, 5, 3, 0)
        }).ToArray();

    private static DataGridView TablaSimple()
    {
        var t = new DataGridView
        {
            ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = true
        };
        t.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        return t;
    }

    private static void AgregarColumna(DataGridView t, string titulo, int ancho, bool numerica)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = titulo, Width = ancho, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (numerica)
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        t.Columns.Add(c);
    }
}
