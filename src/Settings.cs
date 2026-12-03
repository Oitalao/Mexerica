using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mexerica;

/// Preferências gravadas em %LOCALAPPDATA%\Mexerica\config.json.
sealed class Config
{
    public uint OpenKey { get; set; } = 0x20;          // Espaço
    public uint ConvertKey { get; set; } = 0xA0;       // Shift
    public uint ToolsKey { get; set; } = 0xA2;         // Ctrl
    public uint ActionsKey { get; set; } = 0xA4;       // Alt
    public string Hotkey { get; set; } = "ctrl+shift+space"; // abre a roda para os arquivos selecionados
    public bool HoldToConvert { get; set; } = true;    // toque: segurar parado antes de arrastar
    public int ImageQuality { get; set; } = 90;
    public string VideoQuality { get; set; } = "alta"; // alta, media, leve
    public string AudioQuality { get; set; } = "alta"; // alta, media, leve
    public int PdfDpi { get; set; } = 300;
    public string OutputDir { get; set; } = "";        // vazio = ao lado do original
    public string OfficeEngine { get; set; } = "auto"; // documentos, planilhas e apresentações: auto (Microsoft Office, se houver), office, libreoffice
    public bool RevealWhenDone { get; set; } = false;
    public bool AskMergeName { get; set; } = true;     // ao juntar arquivos, perguntar o nome do resultado
    public bool Paused { get; set; }
    public bool UseGpu { get; set; } = true;           // vídeo pela placa (NVIDIA, Intel, AMD) quando houver
    public bool ShellMenu { get; set; } = true;        // submenu "Mexerica" no botão direito do Explorador
    public string WheelTheme { get; set; } = "escuro";  // escuro, claro, sistema
    public string Language { get; set; } = "pt-BR";   // padrão para todos: português do Brasil
    public int WheelOpacity { get; set; } = 93;         // % de opacidade das fatias
    public List<WatchFolder> WatchFolders { get; set; } = new();
    /// Pastas monitoradas cujo conteúdo antigo já foi processado (chave = pasta e opções).
    public List<string> WatchScanned { get; set; } = new();
    public bool AutoUpdate { get; set; } = true;
    public double SettingsWidth { get; set; }           // tamanho que a pessoa deixou a janela de configurações (0 = padrão)
    public double SettingsHeight { get; set; }
    public Dictionary<string, List<string>> WheelOrder { get; set; } = new();
    public Dictionary<string, List<string>> WheelHidden { get; set; } = new();
    public List<Preset> Presets { get; set; } = new();
    /// Fatias da pessoa na roda Ferramentas: uma ferramenta com os ajustes já escolhidos.
    public List<ToolPreset> ToolPresets { get; set; } = new();
    public bool RememberForms { get; set; } = true;     // as janelas de ajuste abrem com o que foi usado da última vez
    public Dictionary<string, Dictionary<string, string>> FormMemory { get; set; } = new();
    public LastOp? Last { get; set; }                   // última operação feita, para a fatia Repetir
    public bool WheelByUse { get; set; }                // as fatias mais usadas vêm primeiro
    public Dictionary<string, int> WheelUse { get; set; } = new();
    public bool DoneSound { get; set; } = true;         // som discreto ao terminar um trabalho demorado
    /// Pasta dos arquivos novos por tipo (Image, Video, Audio, Pdf, Doc); sem entrada, vale OutputDir.
    public Dictionary<string, string> OutputDirs { get; set; } = new();
    public bool ReplaceOriginal { get; set; }           // o arquivo novo fica no lugar do original, que vai para a Lixeira
    public bool RepeatSlice { get; set; } = true;       // fatia Repetir na roda Ações
    public bool CompressPreview { get; set; } = true;   // antes e depois na janela Comprimir (imagem)
    public string SkippedVersion { get; set; } = "";
    public string LastSeenVersion { get; set; } = "";
    public string UpdateNotes { get; set; } = "";
    public string UpdateNotesVersion { get; set; } = "";

    public int Crf => VideoQuality switch { "media" => 23, "leve" => 27, _ => 20 };
    public string Mp3Q => AudioQuality switch { "media" => "4", "leve" => "6", _ => "2" };
    public int AacK => AudioQuality switch { "media" => 160, "leve" => 112, _ => 192 };

    // Estas listas ficam ANTES de Now: os campos estáticos nascem na ordem do arquivo, e ler a configuração (Parse) já as usa.
    public static readonly (uint vk, string name)[] OpenKeys =
    {
        (0x20, "Espaço"), (0x09, "Tab"), (0xC0, "Aspas (')"), (0x14, "Caps Lock"), (0x51, "Q"), (0x45, "E"),
    };
    /// Teclas que trocam de roda com ela aberta. Os números evitam apertar Shift várias vezes (cinco seguidas ligam as Teclas de Aderência do Windows).
    public static readonly (uint vk, string name)[] Modifiers = { (0xA0, "Shift"), (0xA2, "Ctrl"), (0xA4, "Alt"), (0x31, "1"), (0x32, "2"), (0x33, "3") };
    public static readonly (string id, string name)[] Hotkeys =
    {
        ("ctrl+shift+space", "Ctrl + Shift + Espaço"), ("ctrl+alt+space", "Ctrl + Alt + Espaço"),
        ("ctrl+shift+m", "Ctrl + Shift + M"), ("win+shift+m", "Win + Shift + M"), ("", "Desligado"),
    };

    static readonly string file = Path.Combine(Paths.Data, "config.json");
    static readonly object saveGate = new();
    public static Config Now { get; private set; } = Load();

    /// O arquivo existe, não deu para ler e não deu para guardar cópia: enquanto for assim, nada é gravado por cima dele.
    static bool keepOld;

    static Config Load()
    {
        // Arquivo preso por um instante (antivírus, sincronização): tenta de novo antes de desistir.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (!File.Exists(file)) return new();
                return Parse(File.ReadAllText(file));
            }
            catch (IOException) when (attempt < 3) { System.Threading.Thread.Sleep(150); }
            catch (Exception ex)
            {
                Log.Write("config: " + ex.Message);
                // Configuração que não deu para ler não se perde: fica uma cópia ao lado antes de os padrões serem gravados por cima.
                keepOld = !Backup();
                // Arquivo estragado: vale a cópia automática mais nova que der para ler.
                foreach (var copy in Copies())
                    try { var c = Parse(File.ReadAllText(copy)); Log.Write("config: recuperada de " + Path.GetFileName(copy)); return c; } catch { }
                break;
            }
        }
        return new();
    }

    /// Pasta das cópias automáticas: uma por dia em que algo mudou, as três mais novas.
    public static string CopiesDir => Path.Combine(Paths.Data, "copias");
    public static string[] Copies()
    {
        try { return Directory.Exists(CopiesDir) ? Directory.GetFiles(CopiesDir, "config-*.json").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToArray() : Array.Empty<string>(); }
        catch { return Array.Empty<string>(); }
    }

    static string copiedDay = "";

    /// Antes da primeira gravação do dia, guarda como estava (só se der para ler: cópia de arquivo estragado não serve).
    static void DailyCopy()
    {
        var day = DateTime.Now.ToString("yyyy-MM-dd");
        if (day == copiedDay) return;
        try
        {
            var copy = Path.Combine(CopiesDir, $"config-{day}.json");
            if (!File.Exists(copy) && File.Exists(file))
            {
                var text = File.ReadAllText(file);
                Parse(text);
                Directory.CreateDirectory(CopiesDir);
                File.WriteAllText(copy, text);
                foreach (var old in Copies().Skip(3)) File.Delete(old);
            }
            copiedDay = day;
        }
        catch (Exception ex) { Log.Write("config, cópia do dia: " + ex.Message); }
    }

    static bool Backup()
    {
        try { File.Copy(file, Path.Combine(Paths.Data, "config-ilegivel.json"), true); return true; }
        catch { return false; }
    }

    /// Lê uma configuração gravada (a do programa ou uma exportada) e conserta o que vier faltando ou fora do esperado.
    public static Config Parse(string json)
    {
        {
            {
                if (OpenKeys == null || Modifiers == null) throw new InvalidOperationException("listas de teclas ainda não criadas");
                var c = JsonSerializer.Deserialize<Config>(json) ?? new();
                c.OutputDir ??= ""; c.Language ??= "pt-BR"; c.Hotkey ??= "ctrl+shift+space";
                c.VideoQuality ??= "alta"; c.AudioQuality ??= "alta"; c.WheelTheme ??= "escuro";
                if (c.OfficeEngine is not ("auto" or "office" or "libreoffice")) c.OfficeEngine = "auto";
                c.SkippedVersion ??= ""; c.LastSeenVersion ??= ""; c.UpdateNotes ??= ""; c.UpdateNotesVersion ??= "";
                c.WatchFolders = (c.WatchFolders ?? new()).Where(w => w != null && !string.IsNullOrWhiteSpace(w.Folder)).ToList();
                c.WatchScanned = (c.WatchScanned ?? new()).Where(s => s != null).ToList();
                c.Presets = (c.Presets ?? new()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Name)
                    && p.Group is "Image" or "Video" or "Audio" && !string.IsNullOrWhiteSpace(p.Format)).ToList();
                foreach (var p in c.Presets) p.Suffix ??= "";
                c.WheelOrder = (c.WheelOrder ?? new()).Where(p => p.Value != null).ToDictionary(p => p.Key, p => p.Value.Where(s => s != null).ToList());
                c.WheelHidden = (c.WheelHidden ?? new()).Where(p => p.Value != null).ToDictionary(p => p.Key, p => p.Value.Where(s => s != null).ToList());
                c.ImageQuality = Math.Clamp(c.ImageQuality, 1, 100); c.PdfDpi = Math.Clamp(c.PdfDpi, 72, 1200);
                c.WheelOpacity = Math.Clamp(c.WheelOpacity, 0, 100);
                c.ToolPresets = (c.ToolPresets ?? new()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Name) && !string.IsNullOrWhiteSpace(p.Tool) && p.Group != null).ToList();
                foreach (var p in c.ToolPresets) p.Params = Memory.Clean(p.Params, true);
                c.FormMemory = (c.FormMemory ?? new()).Where(p => p.Value != null).ToDictionary(p => p.Key, p => Memory.Clean(p.Value));
                c.WheelUse ??= new();
                c.OutputDirs = (c.OutputDirs ?? new()).Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value);
                if (c.Last != null && (string.IsNullOrWhiteSpace(c.Last.Label) || !Enum.TryParse<Mode>(c.Last.Mode, out _))) c.Last = null;
                if (c.Last != null) { c.Last.Params = Memory.Clean(c.Last.Params, true); c.Last.Group ??= ""; }
                var keys = new[] { c.OpenKey, c.ConvertKey, c.ToolsKey, c.ActionsKey };
                if (keys.Distinct().Count() < 4 || !OpenKeys.Any(k => k.vk == c.OpenKey) || keys.Skip(1).Any(v => !Modifiers.Any(k => k.vk == v)))
                { c.OpenKey = 0x20; c.ConvertKey = 0xA0; c.ToolsKey = 0xA2; c.ActionsKey = 0xA4; }
                return c;
            }
        }
    }

    public void Save()
    {
        lock (saveGate)
        {
            try
            {
                Directory.CreateDirectory(Paths.Data);
                if (keepOld && File.Exists(file) && !Backup()) { Log.Write("config: o arquivo antigo continua preso; a mudança vale só até fechar"); Now = this; return; }
                keepOld = false;
                DailyCopy();
                var tmp = file + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(tmp, file, true);
            }
            catch (Exception ex) { Log.Write("config: " + ex.Message); }
            Now = this;
        }
    }

    public Config Clone() => JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(this))!;

    /// Só nesta execução, sem gravar (linha de comando: -o, --qualidade).
    public static void Override(Config c) => Now = c;

    public static string KeyName(uint vk) =>
        Tr.T(OpenKeys.Concat(Modifiers).FirstOrDefault(k => k.vk == vk).name ?? $"tecla {vk}");
}

/// Peças de interface no tema escuro da roda.
static class Ui
{
    public static readonly Brush Bg = Frozen(new SolidColorBrush(Color.FromRgb(30, 30, 35)));
    public static readonly Brush Panel = Frozen(new SolidColorBrush(Color.FromRgb(44, 44, 50)));
    public static readonly Brush Line = Frozen(new SolidColorBrush(Color.FromRgb(70, 70, 78)));
    public static readonly Brush Fg = Brushes.White;
    public static readonly Brush Dim = Frozen(new SolidColorBrush(Color.FromArgb(175, 255, 255, 255)));
    public static readonly Brush Orange = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x1F)));
    public static readonly Brush Hover = Frozen(new SolidColorBrush(Color.FromRgb(58, 58, 66)));
    /// Fundo dos cartões (grupos de opções) e da barra lateral.
    public static readonly Brush CardBg = Frozen(new SolidColorBrush(Color.FromRgb(37, 37, 42)));
    public static readonly Brush Side = Frozen(new SolidColorBrush(Color.FromRgb(24, 24, 28)));
    /// Fundo atrás da roda de personalizar: faz as vezes da área de trabalho.
    public static readonly Brush Stage = Frozen(new SolidColorBrush(Color.FromRgb(58, 62, 74)));
    /// Texto e marcas sobre o laranja.
    public static readonly Brush Ink = Frozen(new SolidColorBrush(Color.FromRgb(20, 20, 24)));
    /// Ícones do próprio Windows (11: Segoe Fluent Icons; 10: Segoe MDL2 Assets).
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public static void Dark(Window w)
    {
        w.Background = Bg; w.Foreground = Fg; Tr.Window(w); w.FontSize = 13;
        w.SourceInitialized += (_, _) => Native.DarkTitle(new System.Windows.Interop.WindowInteropHelper(w).Handle);
        w.Resources.MergedDictionaries.Add(Tema.Dictionary());
    }

    /// Ícone do Windows pelo código do símbolo.
    public static TextBlock Icon(string glyph, double size = 16)
    {
        var t = new TextBlock { Text = glyph, FontFamily = Icons, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        Tr.Raw(t);
        return t;
    }

    /// "?" pequeno ao lado de uma opção que não é óbvia: a explicação aparece ao passar o mouse ou focar.
    public static FrameworkElement Help(string text)
    {
        var mark = new TextBlock { Text = "?", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Dim, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Tr.Raw(mark);
        var tip = new TextBlock { Text = Tr.T(text), TextWrapping = TextWrapping.Wrap, MaxWidth = 320 };
        Tr.Raw(tip);
        var b = new Border
        {
            Width = 17, Height = 17, CornerRadius = new CornerRadius(8.5), BorderBrush = Line, BorderThickness = new Thickness(1), Background = Brushes.Transparent,
            Child = mark, Margin = new Thickness(7, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Help,
            Focusable = true, FocusVisualStyle = null, ToolTip = new ToolTip { Content = tip },
        };
        Tr.Raw(b);
        ToolTipService.SetInitialShowDelay(b, 120);
        ToolTipService.SetShowDuration(b, 60000);
        void Lit(bool on) { b.BorderBrush = on ? Orange : Line; mark.Foreground = on ? Fg : Dim; }
        b.MouseEnter += (_, _) => Lit(true);
        b.MouseLeave += (_, _) => Lit(b.IsKeyboardFocused);
        b.GotKeyboardFocus += (_, _) => Lit(true);
        b.LostKeyboardFocus += (_, _) => Lit(b.IsMouseOver);
        return b;
    }

    /// Chave liga/desliga.
    public static CheckBox Switch(bool value, Action<bool> set)
    {
        var cb = new CheckBox { IsChecked = value, Style = (Style)Tema.Dictionary()["Switch"], VerticalAlignment = VerticalAlignment.Center };
        cb.Checked += (_, _) => set(true); cb.Unchecked += (_, _) => set(false);
        return cb;
    }

    /// Grupo de opções: caixa com uma linha por opção, separadas por um fio.
    public static Border Card(params FrameworkElement[] rows)
    {
        var st = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) st.Children.Add(new Border { Height = 1, Background = Line, Opacity = 0.55 });
            st.Children.Add(rows[i]);
        }
        return new Border { Background = CardBg, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = st, Margin = new Thickness(0, 0, 0, 14) };
    }

    /// Linha de opção dentro de um cartão: nome (com "?" e, se quiser, uma frase embaixo) à esquerda e o controle à direita.
    public static FrameworkElement Setting(string label, UIElement control, string? help = null, string? note = null)
    {
        var g = new Grid { Margin = new Thickness(16, 9, 14, 9), MinHeight = 32 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new DockPanel { LastChildFill = false, HorizontalAlignment = HorizontalAlignment.Left };
        if (help != null) { var h = Help(help); DockPanel.SetDock(h, Dock.Right); name.Children.Add(h); }
        name.Children.Add(new TextBlock { Text = Tr.T(label), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 14, 0) };
        left.Children.Add(name);
        if (note != null) left.Children.Add(new TextBlock { Text = Tr.T(note), Foreground = Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        g.Children.Add(left);
        if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    /// Título de um grupo de cartões, dentro de uma página.
    public static TextBlock Group(string t) => new() { Text = Tr.T(t), FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 6, 0, 8) };

    /// Conteúdo com rolagem e os botões sempre visíveis embaixo.
    public static FrameworkElement Scrolling(FrameworkElement body, params Button[] buttons)
    {
        var dock = new DockPanel { LastChildFill = true };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(22, 10, 22, 14) };
        foreach (var b in buttons) bar.Children.Add(b);
        var foot = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = bar };
        DockPanel.SetDock(foot, Dock.Bottom);
        dock.Children.Add(foot);
        dock.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 10, 0, 0) });
        return dock;
    }

    public static TextBlock H(string t) => new() { Text = Tr.T(t), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Orange, Margin = new Thickness(0, 14, 0, 6) };

    public static FrameworkElement Row(string label, UIElement control, string? help = null)
    {
        var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var t = new TextBlock { Text = Tr.T(label), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var name = new DockPanel { Margin = new Thickness(0, 0, 12, 0), LastChildFill = false, HorizontalAlignment = HorizontalAlignment.Left };
        if (help != null) { var h = Help(help); DockPanel.SetDock(h, Dock.Right); name.Children.Add(h); }
        name.Children.Add(t);
        g.Children.Add(name);
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        return g;
    }

    /// Rótulo em cima, controle embaixo (painéis estreitos).
    public static FrameworkElement Stack(string label, FrameworkElement control)
    {
        var st = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
        st.Children.Add(new TextBlock { Text = Tr.T(label), Margin = new Thickness(0, 0, 0, 4) });
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        st.Children.Add(control);
        return st;
    }

    /// Botão de alternar sem o azul padrão: fundo e borda vêm das propriedades.
    public static ControlTemplate FlatToggle()
    {
        var t = new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        border.AppendChild(cp);
        t.VisualTree = border;
        return t;
    }

    /// Botão plano com leve destaque ao passar o mouse e ao apertar.
    public static ControlTemplate FlatButton()
    {
        var t = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border), "b");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(cp);
        t.VisualTree = border;
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85, "b"));
        var press = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
        press.Setters.Add(new Setter(UIElement.OpacityProperty, 0.7, "b"));
        var off = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        off.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4, "b"));
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, Orange, "b"));
        t.Triggers.Add(hover); t.Triggers.Add(press); t.Triggers.Add(off); t.Triggers.Add(focus);
        return t;
    }

    public static ComboBox Combo(IEnumerable<(string value, string label)> items, string current, Action<string> set)
    {
        var cb = new ComboBox();
        foreach (var (v, l) in items) cb.Items.Add(new ComboBoxItem { Content = Tr.T(l), Tag = v });
        cb.SelectedItem = cb.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == current) ?? cb.Items[0];
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem i) set((string)i.Tag); };
        return cb;
    }

    public static CheckBox Check(string label, bool value, Action<bool> set)
    {
        var cb = new CheckBox
        {
            Content = new TextBlock { Text = Tr.T(label), TextWrapping = TextWrapping.Wrap, Foreground = Fg },
            IsChecked = value, Margin = new Thickness(0, 6, 0, 4), Foreground = Fg,
        };
        cb.Checked += (_, _) => set(true); cb.Unchecked += (_, _) => set(false);
        return cb;
    }

    public static Button Button(string text, bool primary)
    {
        var b = new Button
        {
            Content = Tr.T(text), Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8, 0, 0, 0), MinWidth = 84,
            Foreground = primary ? Ink : Fg, Background = primary ? Orange : Panel, BorderBrush = primary ? Orange : Line,
            Cursor = System.Windows.Input.Cursors.Hand,
        };
        b.Template = FlatButton();
        if (primary) b.IsDefault = true; else if (text == "Cancelar") b.IsCancel = true;
        return b;
    }

    public static TextBox Text(string value, double width = 170) =>
        new() { Text = value, Width = width, Padding = new Thickness(7, 3, 7, 3) };
}
