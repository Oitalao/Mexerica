using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Mexerica;

/// Janelinha de ajuste montada por código: escolhas, números e textos, com campos que aparecem conforme outra escolha.
sealed class Form : Window
{
    readonly StackPanel body = new();
    readonly P values = new();
    readonly List<(FrameworkElement row, string key, string[] vals)> conds = new();
    readonly List<Func<string?>> checks = new();
    /// Campos para a ajuda da linha de comando: chave, rótulo, tipo, padrão, valores aceitos e quando aparece.
    public readonly List<(string key, string label, string kind, string def, string vals, string? when)> Fields = new();
    static string? When((string key, string[] vals)? s) => s is { } w ? w.key + "=" + string.Join("|", w.vals) : null;

    /// A fatia que abriu a janela (posta por quem chama Ask): com ela a janela lembra os ajustes e pode guardá-los como fatia.
    public static (Mode mode, string label, string group)? Context;
    /// Uma janela destas foi respondida desde que quem chamou pôs false: os valores vieram de campos simples, que dá para repetir.
    public static bool Used;
    readonly (Mode mode, string label, string group)? context;
    readonly Dictionary<string, string>? memory;
    readonly string[] files;
    string MemoryKey => $"{context!.Value.mode}:{context.Value.group}:{context.Value.label}";

    /// O valor usado da última vez neste campo, se ainda for aceito; senão o padrão.
    string Recall(string key, string def, Func<string, bool>? valid = null) =>
        memory != null && Memory.Keeps(key) && memory.TryGetValue(key, out var v) && (valid == null || valid(v)) ? v : def;

    public Form(string title, string[] files, string? note = null)
    {
        this.files = files;
        context = Context;
        // Na linha de comando, nos testes e nas capturas valem sempre os padrões.
        if (context != null && Headless == null && TestAnswer == null && Capture == null && Config.Now.RememberForms)
            Config.Now.FormMemory.TryGetValue(MemoryKey, out memory);
        Title = "Mexerica: " + Tr.T(title);
        Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual; Topmost = true; ShowInTaskbar = true;
        Ui.Dark(this);
        var st = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };
        st.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ui.Orange });
        st.Children.Add(new TextBlock
        {
            Text = files.Length == 1 ? Path.GetFileName(files[0].TrimEnd('\\')) : $"{files.Length} arquivos",
            Foreground = Ui.Dim, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 14),
        });
        if (note != null) st.Children.Add(new TextBlock { Text = note, Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        st.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, MaxHeight = Math.Max(220, CursorScreenHeight() - 230) });
        var ok = Ui.Button("Fazer", true);
        var cancel = Ui.Button("Cancelar", false);
        ok.Click += (_, _) =>
        {
            foreach (var c in checks) { var err = c(); if (err != null) { Tr.Box(this, err, "Mexerica", MessageBoxButton.OK, MessageBoxImage.Warning); return; } }
            DialogResult = true;
        };
        cancel.Click += (_, _) => DialogResult = false;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(cancel); bar.Children.Add(ok);
        var bottom = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 16, 0, 0) };
        DockPanel.SetDock(bar, Dock.Right);
        bottom.Children.Add(bar);
        if (context is { mode: Mode.Tools } && Headless == null && TestAnswer == null)
        {
            var keep = Ui.Button("Guardar como fatia…", false);
            keep.Margin = new Thickness(0, 0, 8, 0);
            keep.ToolTip = Tr.T("Cria uma fatia na roda Ferramentas que faz isto com estes ajustes, sem abrir esta janela.");
            keep.Click += (_, _) => KeepAsSlice();
            DockPanel.SetDock(keep, Dock.Left);
            bottom.Children.Add(keep);
            // Senha não se guarda: janela que pede senha não vira fatia.
            Loaded += (_, _) => { if (Memory.Secret(values.Keys)) keep.Visibility = Visibility.Collapsed; };
        }
        st.Children.Add(bottom);
        Content = st;
        Loaded += (_, _) => PlaceNearCursor(this);
    }

    void KeepAsSlice()
    {
        foreach (var c in checks) { var err = c(); if (err != null) { Tr.Box(this, err, "Mexerica", MessageBoxButton.OK, MessageBoxImage.Warning); return; } }
        var (mode, label, group) = context!.Value;
        var taken = Catalog.For(mode, files).Select(o => o.Label).ToList();
        Context = null;
        try
        {
            var ask = new Form("Guardar como fatia", new[] { label }, "A fatia aparece na roda Ferramentas deste tipo de arquivo e faz isto com os ajustes desta janela, sem perguntar. Para tirar: Configurações → Predefinições.") { Owner = this };
            ask.Text("fatia", "Nome na roda", "", validate: v =>
                v.Trim().Length == 0 ? "Dê um nome à fatia." :
                v.Trim().Length > 14 ? "Use até 14 letras, para caber na fatia." :
                taken.Any(t => string.Equals(t, v.Trim(), StringComparison.OrdinalIgnoreCase)) ? "Já existe uma fatia com esse nome. Use outro." : null, width: 200);
            var answer = ask.Run();
            if (answer == null) return;
            var config = Config.Now;
            config.ToolPresets.Add(new ToolPreset { Name = answer.S("fatia").Trim(), Group = group, Tool = label, Params = Memory.Clean(values, true) });
            config.Save();
            App.Toast.Show("Fatia guardada", $"“{answer.S("fatia").Trim()}” já está na roda Ferramentas.");
        }
        finally { Context = context; }
    }

    /// Altura útil do monitor onde o mouse está (é nele que a janela abre), em unidades do WPF.
    static double CursorScreenHeight()
    {
        try
        {
            Native.GetCursorPos(out var p);
            return System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)).WorkingArea.Height / Native.ScaleAt(p);
        }
        catch { return SystemParameters.WorkArea.Height; }
    }

    public static void PlaceNearCursor(Window w)
    {
        Native.GetCursorPos(out var p);
        var k = Native.ScaleAt(p);
        // Área útil do monitor onde o mouse está (no principal, é a mesma de SystemParameters.WorkArea).
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)).WorkingArea;
        var wa = new Rect(screen.Left / k, screen.Top / k, screen.Width / k, screen.Height / k);
        double x = p.X / k - w.ActualWidth / 2, y = p.Y / k - w.ActualHeight / 3;
        w.Left = Math.Max(wa.Left + 8, Math.Min(x, wa.Right - w.ActualWidth - 8));
        w.Top = Math.Max(wa.Top + 8, Math.Min(y, wa.Bottom - w.ActualHeight - 8));
        w.Activate();
    }

    void Add(FrameworkElement row, (string key, string[] vals)? showIf)
    {
        body.Children.Add(row);
        if (showIf is { } s) conds.Add((row, s.key, s.vals));
        Refresh();
    }

    void Refresh()
    {
        foreach (var (row, key, vals) in conds)
            row.Visibility = vals.Contains(values.S(key)) ? Visibility.Visible : Visibility.Collapsed;
    }

    bool Visible(string key) => !conds.Any(c => c.row.Tag as string == key && c.row.Visibility != Visibility.Visible);

    public Form Choice(string key, string label, (string value, string label)[] options, string def, (string key, string[] vals)? showIf = null)
    {
        def = Recall(key, def, v => options.Any(o => o.value == v));
        values[key] = def;
        Fields.Add((key, label, "escolha", def, string.Join(" | ", options.Select(o => $"{o.value} ({o.label})")), When(showIf)));
        var cb = Ui.Combo(options, def, v => { values[key] = v; Refresh(); });
        var row = Ui.Row(label, cb); row.Tag = key;
        Add(row, showIf);
        checks.Add(() => row.Visibility != Visibility.Visible || options.Any(o => o.value == values.S(key))
            ? null : $"{label}: escolha uma das opções da lista.");
        return this;
    }

    /// Escolha entre poucas opções, cada uma num cartão com uma frase que explica o que acontece.
    public Form Options(string key, string label, (string value, string label, string note)[] options, string def)
    {
        def = Recall(key, def, v => options.Any(o => o.value == v));
        values[key] = def;
        Fields.Add((key, label, "escolha", def, string.Join(" | ", options.Select(o => $"{o.value} ({o.label})")), null));
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = options.Length, Margin = new Thickness(-4, 2, -4, 10) };
        foreach (var o in options)
        {
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = Tr.T(o.label), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock { Text = Tr.T(o.note), Foreground = Ui.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            var choice = new RadioButton { Style = (Style)Tema.Dictionary()["Option"], GroupName = key, Content = text, IsChecked = o.value == def, Margin = new Thickness(4, 0, 4, 0) };
            var value = o.value;
            choice.Checked += (_, _) => { values[key] = value; Refresh(); };
            grid.Children.Add(choice);
        }
        body.Children.Add(grid);
        checks.Add(() => options.Any(o => o.value == values.S(key)) ? null : $"{label}: escolha uma das opções.");
        return this;
    }

    public Form Number(string key, string label, double def, double min, double max, string suffix = "", (string key, string[] vals)? showIf = null, bool decimals = false)
    {
        def = double.Parse(Recall(key, def.ToString(CultureInfo.InvariantCulture), v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max), CultureInfo.InvariantCulture);
        values[key] = def.ToString(CultureInfo.InvariantCulture);
        var range = $"{min.ToString(CultureInfo.InvariantCulture)} a {max.ToString(CultureInfo.InvariantCulture)}";
        Fields.Add((key, label, "número", values[key], range + (suffix.Length > 0 ? " " + suffix : ""), When(showIf)));
        var tb = Ui.Text(def.ToString(decimals ? "0.##" : "0", CultureInfo.GetCultureInfo("pt-BR")), 90);
        tb.TextChanged += (_, _) => values[key] = tb.Text.Trim().Replace(',', '.');
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(tb);
        if (suffix.Length > 0) sp.Children.Add(new TextBlock { Text = suffix, Foreground = Ui.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        var row = Ui.Row(label, sp); row.Tag = key;
        Add(row, showIf);
        checks.Add(() =>
        {
            if (row.Visibility != Visibility.Visible) return null;
            if (!double.TryParse(values.S(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || !double.IsFinite(d) || d < min || d > max)
                return $"{label}: use um número entre {min.ToString(CultureInfo.GetCultureInfo("pt-BR"))} e {max.ToString(CultureInfo.GetCultureInfo("pt-BR"))}.";
            return null;
        });
        return this;
    }

    public Form Text(string key, string label, string def, (string key, string[] vals)? showIf = null, Func<string, string?>? validate = null, double width = 200)
    {
        def = Recall(key, def);
        values[key] = def;
        Fields.Add((key, label, "texto", def, "", When(showIf)));
        var tb = Ui.Text(def, width);
        tb.TextChanged += (_, _) => values[key] = tb.Text;
        var row = Ui.Row(label, tb); row.Tag = key;
        Add(row, showIf);
        if (validate != null) checks.Add(() => row.Visibility == Visibility.Visible ? validate(values.S(key)) : null);
        return this;
    }

    public Form Color(string key, string label, string def, (string key, string[] vals)? showIf = null)
    {
        def = Recall(key, def, v => { try { _ = (System.Windows.Media.Color)ColorConverter.ConvertFromString(v); return true; } catch { return false; } });
        values[key] = def;
        Fields.Add((key, label, "cor", def, "#RRGGBB", When(showIf)));
        var sw = new Border { Width = 26, Height = 22, CornerRadius = new CornerRadius(4), BorderBrush = Ui.Line, BorderThickness = new Thickness(1), Margin = new Thickness(6, 0, 0, 0) };
        void Paint() { try { sw.Background = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(values.S(key))); } catch { } }
        var tb = Ui.Text(def, 90);
        tb.TextChanged += (_, _) => { values[key] = tb.Text.Trim(); Paint(); };
        var pick = Ui.Button("…", false); pick.MinWidth = 30; pick.Padding = new Thickness(6, 2, 6, 2);
        pick.Click += (_, _) =>
        {
            using var d = new System.Windows.Forms.ColorDialog { FullOpen = true };
            try { var c = (System.Windows.Media.Color)ColorConverter.ConvertFromString(values.S(key)); d.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B); } catch { }
            if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) tb.Text = $"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}";
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(tb); sp.Children.Add(sw); sp.Children.Add(pick);
        Paint();
        var row = Ui.Row(label, sp); row.Tag = key;
        Add(row, showIf);
        checks.Add(() =>
        {
            if (row.Visibility != Visibility.Visible) return null;
            try { _ = (System.Windows.Media.Color)ColorConverter.ConvertFromString(values.S(key)); return null; }
            catch { return $"{label}: use uma cor válida, como #FFFFFF."; }
        });
        return this;
    }

    public Form Check(string key, string label, bool def)
    {
        def = Recall(key, def ? "1" : "0", v => v is "1" or "0") == "1";
        values[key] = def ? "1" : "0";
        Fields.Add((key, label, "sim/não", values[key], "1 | 0", null));
        body.Children.Add(Ui.Check(label, def, v => values[key] = v ? "1" : "0"));
        return this;
    }

    /// Lista dos arquivos para pôr em ordem (setas ou arrastar). Grava em key os índices originais na nova ordem ("2,0,1").
    public Form Order(string key, string[] files, string label = "Ordem", (string key, string[] vals)? showIf = null)
    {
        var order = Enumerable.Range(0, files.Length).ToList();
        void Save() => values[key] = string.Join(",", order);
        Save();
        Fields.Add((key, label, "ordem", values[key], "na linha de comando vale a ordem dos arquivos", When(showIf)));
        var list = new ListBox
        {
            Height = Math.Min(230, 31 * files.Length + 10), Background = Ui.Panel, Foreground = Ui.Fg, BorderBrush = Ui.Line,
            AllowDrop = true, Margin = new Thickness(0, 4, 0, 0),
        };
        void Fill(int sel)
        {
            list.Items.Clear();
            for (int i = 0; i < order.Count; i++)
            {
                var item = new ListBoxItem { Content = $"{i + 1}. {Path.GetFileName(files[order[i]].TrimEnd('\\'))}", Foreground = Ui.Fg, Tag = i };
                Tr.Raw(item);
                list.Items.Add(item);
            }
            list.SelectedIndex = sel;
        }
        void Move(int from, int to)
        {
            if (from < 0 || to < 0 || from >= order.Count || to >= order.Count || from == to) return;
            var v = order[from]; order.RemoveAt(from); order.Insert(to, v);
            Save(); Fill(to); Changed?.Invoke();
        }
        Fill(0);
        Point down = default; int dragFrom = -1;
        list.PreviewMouseLeftButtonDown += (_, e) => { down = e.GetPosition(list); dragFrom = list.SelectedIndex; };
        list.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || list.SelectedItem is not ListBoxItem it) return;
            var p = e.GetPosition(list);
            if (Math.Abs(p.Y - down.Y) < 6) return;
            dragFrom = list.SelectedIndex;
            DragDrop.DoDragDrop(list, it, DragDropEffects.Move);
        };
        list.Drop += (_, e) =>
        {
            var target = (e.OriginalSource as DependencyObject) is { } d ? ItemsControl.ContainerFromElement(list, d) as ListBoxItem : null;
            Move(dragFrom, target != null ? list.Items.IndexOf(target) : order.Count - 1);
        };
        var up = Ui.Button("↑", false); up.MinWidth = 34; up.Click += (_, _) => Move(list.SelectedIndex, list.SelectedIndex - 1);
        var dn = Ui.Button("↓", false); dn.MinWidth = 34; dn.Click += (_, _) => Move(list.SelectedIndex, list.SelectedIndex + 1);
        var btns = new StackPanel { Margin = new Thickness(6, 4, 0, 0) };
        btns.Children.Add(up); btns.Children.Add(dn);
        var grid = new DockPanel();
        DockPanel.SetDock(btns, Dock.Right);
        grid.Children.Add(btns); grid.Children.Add(list);
        var block = new StackPanel { Tag = key };
        block.Children.Add(new TextBlock { Text = Tr.T(label), Foreground = Ui.Fg, Margin = new Thickness(0, 6, 0, 0) });
        block.Children.Add(grid);
        block.Children.Add(new TextBlock { Text = Tr.T("Arraste ou use as setas para mudar a ordem."), Foreground = Ui.Dim, FontSize = 12, Margin = new Thickness(0, 2, 0, 4) });
        Add(block, showIf);
        return this;
    }

    /// Uma peça qualquer no meio dos campos (ex.: as duas imagens de antes e depois).
    public Form Add(FrameworkElement element) { body.Children.Add(element); return this; }

    /// Avisado quando a ordem muda (para atualizar uma prévia).
    public event Action? Changed;

    /// Texto de prévia que se atualiza sozinho enquanto a pessoa mexe nos campos.
    public Form Preview(Func<P, string> make)
    {
        var tb = new TextBlock { Foreground = Ui.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        Tr.Raw(tb);
        body.Children.Add(tb);
        void Upd() { try { tb.Text = make(values); } catch { tb.Text = ""; } }
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        t.Tick += (_, _) => Upd();
        Loaded += (_, _) => { Upd(); t.Start(); };
        Closed += (_, _) => t.Stop();
        return this;
    }

    /// Os arquivos na ordem escolhida em Order (ou como vieram, se não houve lista).
    public static string[] Ordered(string[] files, P p, string key = "ordem")
    {
        var idx = p.S(key).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => int.TryParse(s, out var i) ? i : -1).ToArray();
        if (idx.Length != files.Length || idx.Any(i => i < 0 || i >= files.Length) || idx.Distinct().Count() != idx.Length) return files;
        return idx.Select(i => files[i]).ToArray();
    }

    public Form Note(string text)
    {
        body.Children.Add(new TextBlock { Text = Tr.T(text), Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 2), FontSize = 12 });
        return this;
    }

    /// Só no modo de capturas de tela (MEXERICA_TESTE_UI): desenha a janela em arquivo em vez de abrir.
    public static Action<Window>? Capture;

    /// Linha de comando: Run não abre a janela; guarda o formulário aqui e devolve os valores padrão.
    /// As janelas próprias (editor, cortar trecho, organizar páginas…) devolvem null nesse modo.
    public static List<Form>? Headless;
    internal static Func<Form, P?>? TestAnswer;

    /// Linha de comando: aplica os valores dados por cima dos padrões e roda as mesmas conferências do botão Fazer.
    public string? Validate(P given)
    {
        foreach (var (k, v) in given) values[k] = v;
        Refresh();
        foreach (var c in checks) if (c() is { } err) return err;
        return null;
    }

    public P Values => values;

    public P? Run()
    {
        Used = true;
        if (TestAnswer != null) return TestAnswer(this);
        if (Headless != null) { Headless.Add(this); return values; }
        if (Capture != null) { Capture(this); return null; }
        if (ShowDialog() != true) return null;
        if (context != null && Config.Now.RememberForms)
        {
            Config.Now.FormMemory[MemoryKey] = Memory.Clean(values);
            Config.Now.Save();
        }
        return values;
    }
}
