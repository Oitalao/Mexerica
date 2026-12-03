using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Mexerica;

/// Janela de configurações (aberta pelo ícone da bandeja): seções na barra lateral, uma página por seção.
/// Não tem "Salvar": cada mudança vale e é gravada na hora.
sealed class SettingsWindow : Window
{
    static Config C => Config.Now;

    /// Avisado quando o idioma muda (o ícone da bandeja e a roda precisam ser refeitos).
    internal static Action? LanguageChanged;

    static readonly (string id, string icon, string name)[] Sections =
    {
        ("geral", "", "Geral"),
        ("teclas", "", "Teclas"),
        ("qualidade", "", "Qualidade"),
        ("arquivos", "", "Arquivos novos"),
        ("pastas", "", "Pastas monitoradas"),
        ("roda", "", "Roda"),
        ("predefinicoes", "", "Predefinições"),
    };

    readonly ScrollViewer host = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    string section;

    // Página da roda: o que está escolhido fica ao trocar de seção e voltar.
    Mode wheelMode = Mode.Convert;
    string wheelSample = "x.jpg";
    internal WheelEditor? Editor { get; private set; }

    public SettingsWindow() : this("geral") { }

    internal SettingsWindow(string section)
    {
        this.section = Sections.Any(s => s.id == section) ? section : "geral";
        Title = "Mexerica: configurações";
        var work = SystemParameters.WorkArea;
        Width = Math.Clamp(C.SettingsWidth > 0 ? C.SettingsWidth : 980, 760, Math.Max(760, work.Width));
        Height = Math.Clamp(C.SettingsHeight > 0 ? C.SettingsHeight : 790, 480, Math.Max(480, work.Height));
        MinWidth = 760; MinHeight = 480;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Ui.Dark(this);
        host.SizeChanged += (_, _) => Fit();
        Build();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && !(Editor?.IsMouseCaptured ?? false)) { e.Handled = true; Close(); } };
        Closing += (_, _) =>
        {
            if (WindowState != WindowState.Normal || (Math.Abs(Width - C.SettingsWidth) < 1 && Math.Abs(Height - C.SettingsHeight) < 1)) return;
            C.SettingsWidth = Width; C.SettingsHeight = Height; C.Save();
        };
    }

    /// Muda uma preferência e grava na hora.
    static void Set(Action change) { change(); C.Save(); }

    void Build()
    {
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var nav = new StackPanel { Margin = new Thickness(12, 18, 12, 12) };
        var brand = new TextBlock { Text = "Mexerica", FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Ui.Orange, Margin = new Thickness(13, 0, 0, 14) };
        Tr.Raw(brand);
        nav.Children.Add(brand);
        foreach (var (id, icon, name) in Sections)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var glyph = Ui.Icon(icon, 17); glyph.Width = 24; glyph.Margin = new Thickness(0, 0, 10, 0);
            content.Children.Add(glyph);
            content.Children.Add(new TextBlock { Text = Tr.T(name), VerticalAlignment = VerticalAlignment.Center, FontSize = 13.5 });
            var item = new RadioButton { Style = (Style)Tema.Dictionary()["Nav"], GroupName = "secao", Content = content, IsChecked = id == section, Tag = id };
            item.Checked += (_, _) => { section = id; ShowPage(); };
            nav.Children.Add(item);
        }
        var side = new DockPanel { Background = Ui.Side, LastChildFill = true };
        var version = new TextBlock { Text = Tr.T($"Versão {Updater.CurrentText}"), Foreground = Ui.Dim, FontSize = 12, Margin = new Thickness(25, 0, 12, 16) };
        DockPanel.SetDock(version, Dock.Bottom);
        side.Children.Add(version);
        side.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        root.Children.Add(side);
        var edge = new Border { Width = 1, Background = Ui.Line, HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.6 };
        root.Children.Add(edge);

        // Ao refazer a janela (idioma novo, configurações importadas) a página sai da grade antiga antes de entrar na nova.
        if (host.Parent is Panel previous) previous.Children.Remove(host);
        Grid.SetColumn(host, 1);
        root.Children.Add(host);
        Content = root;
        ShowPage();
    }

    void ShowPage()
    {
        Editor = null;
        host.Content = section switch
        {
            "teclas" => Keys(),
            "qualidade" => Quality(),
            "arquivos" => Files(),
            "pastas" => Watch(),
            "roda" => Wheel(),
            "predefinicoes" => PresetsPage(),
            _ => General(),
        };
        host.ScrollToTop();
        Fit();
    }

    Viewbox? wheelBox;

    /// A página ocupa a largura da janela até um teto; a roda encolhe para caber inteira, com a caixa Escondidas, sem rolar.
    void Fit()
    {
        if (host.Content is not StackPanel page || host.ActualWidth <= 0) return;
        page.Width = Math.Max(320, Math.Min(page.Tag is double max ? max : 720, host.ActualWidth - 74));
        if (Editor != null && wheelBox != null) wheelBox.MaxHeight = Math.Max(340, host.ActualHeight - 232);
    }

    /// Página: título, uma frase e os grupos. A largura do texto e dos cartões tem teto; a janela pode crescer à vontade.
    static StackPanel Page(string title, string about, double maxWidth = 720)
    {
        var st = new StackPanel { Margin = new Thickness(30, 22, 30, 24), Tag = maxWidth, HorizontalAlignment = HorizontalAlignment.Left };
        st.Children.Add(new TextBlock { Text = Tr.T(title), FontSize = 22, FontWeight = FontWeights.SemiBold });
        st.Children.Add(new TextBlock { Text = Tr.T(about), Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 18) });
        return st;
    }

    // ---------- Geral ----------

    FrameworkElement General()
    {
        var p = Page("Geral", "Idioma, integração com o Windows e atualizações.");
        var language = Tr.Languages.FirstOrDefault(l => l.Code.Equals(C.Language, StringComparison.OrdinalIgnoreCase)).Code ?? "pt-BR";
        p.Children.Add(Ui.Card(
            Ui.Setting("Idioma da interface", Ui.Combo(Tr.Languages.Select(l => (l.Code, l.Name)), language, v =>
            {
                Set(() => C.Language = v);
                LanguageChanged?.Invoke();
                Dispatcher.BeginInvoke(Build); // refaz a janela já no idioma novo
            }))));

        p.Children.Add(Ui.Group("Windows"));
        p.Children.Add(Ui.Card(
            Ui.Setting("Mexerica no menu do botão direito", Ui.Switch(C.ShellMenu, v => { Set(() => C.ShellMenu = v); ShellMenu.Apply(); }),
                "Põe um submenu Mexerica no botão direito dos arquivos, no Explorador, com as conversões e ferramentas daquele tipo de arquivo. Desligado, a roda continua funcionando igual."),
            Ui.Setting("Usar a placa de vídeo para converter vídeos", Ui.Switch(C.UseGpu, v => Set(() => C.UseGpu = v)),
                "Com placa NVIDIA, Intel ou AMD, converter vídeo fica bem mais rápido. Se um vídeo sair com defeito ou a conversão falhar, desligue: o processador faz o trabalho, mais devagar.")));

        p.Children.Add(Ui.Group("Atualizações"));
        var now = Ui.Button("Procurar agora", false);
        now.Margin = new Thickness(0);
        now.Click += (_, _) => _ = Updater.Check(manual: true);
        p.Children.Add(Ui.Card(
            Ui.Setting("Procurar versões novas sozinho", Ui.Switch(C.AutoUpdate, v => Set(() => C.AutoUpdate = v)),
                "De tempos em tempos o Mexerica olha se saiu versão nova. Quando sai, aparece um aviso perto do relógio; nada é instalado sem você mandar."),
            Ui.Setting("Esta cópia", now, note: $"Versão {Updater.CurrentText}")));

        p.Children.Add(Ui.Group("Suas configurações"));
        var export = Ui.Button("Exportar…", false);
        export.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { Title = Tr.T("Exportar as configurações do Mexerica"), FileName = "mexerica-configuracoes.json", Filter = "JSON|*.json", DefaultExt = ".json" };
            if (d.ShowDialog(this) != true) return;
            try
            {
                System.IO.File.WriteAllText(d.FileName, System.Text.Json.JsonSerializer.Serialize(C, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                App.Toast.Show("Configurações exportadas", System.IO.Path.GetFileName(d.FileName), d.FileName);
            }
            catch (Exception ex) { Tr.Box(this, ex.Message, "Mexerica", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        var import = Ui.Button("Importar…", false);
        import.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = Tr.T("Importar as configurações do Mexerica"), Filter = "JSON|*.json" };
            if (d.ShowDialog(this) != true) return;
            try { Import(System.IO.File.ReadAllText(d.FileName)); }
            catch (Exception) { Tr.Box(this, "Esse arquivo não é uma configuração do Mexerica.", "Mexerica", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            LanguageChanged?.Invoke();
            Dispatcher.BeginInvoke(Build);
            App.Toast.Show("Configurações importadas", "Já estão valendo.");
        };
        var restore = Ui.Button("Restaurar cópia…", false);
        restore.Click += (_, _) =>
        {
            if (Config.Copies().Length == 0) { Tr.Box(this, "Ainda não há cópia guardada. A primeira é feita na próxima mudança de configuração.", "Mexerica", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var d = new Microsoft.Win32.OpenFileDialog { Title = Tr.T("Restaurar uma cópia das configurações"), Filter = "JSON|*.json", InitialDirectory = Config.CopiesDir };
            if (d.ShowDialog(this) != true) return;
            try { Import(System.IO.File.ReadAllText(d.FileName)); }
            catch (Exception) { Tr.Box(this, "Esse arquivo não é uma configuração do Mexerica.", "Mexerica", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            LanguageChanged?.Invoke();
            Dispatcher.BeginInvoke(Build);
            App.Toast.Show("Configurações restauradas", "Já estão valendo.");
        };
        var transfer = new StackPanel { Orientation = Orientation.Horizontal };
        transfer.Children.Add(export); transfer.Children.Add(import);
        p.Children.Add(Ui.Card(Ui.Setting("Levar para outro computador", transfer,
            "Exportar grava num arquivo tudo o que está nestas páginas: teclas, qualidade, a arrumação das rodas, predefinições, fatias guardadas e pastas monitoradas. Importar, aqui ou em outro computador, troca as configurações pelas do arquivo. Pasta monitorada que não existir no outro computador fica esperando até existir."),
            Ui.Setting("Cópias automáticas", restore,
                "O Mexerica guarda sozinho como as configurações estavam antes da primeira mudança de cada dia, e mantém as três cópias mais novas. Restaurar troca as configurações de agora pelas da cópia escolhida (o nome do arquivo traz a data).")));
        return p;
    }

    /// Troca as configurações pelas de um arquivo exportado. O que é só desta cópia (tamanho da janela, avisos de versão, pausa) fica.
    internal static void Import(string json)
    {
        using (var doc = System.Text.Json.JsonDocument.Parse(json))
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object || !doc.RootElement.TryGetProperty("OpenKey", out _)) throw new FormatException();
        var incoming = Config.Parse(json);
        var here = Config.Now;
        incoming.SettingsWidth = here.SettingsWidth; incoming.SettingsHeight = here.SettingsHeight; incoming.Paused = here.Paused;
        incoming.SkippedVersion = here.SkippedVersion; incoming.LastSeenVersion = here.LastSeenVersion;
        incoming.UpdateNotes = here.UpdateNotes; incoming.UpdateNotesVersion = here.UpdateNotesVersion;
        incoming.Save();
        Watchers.Apply();
        ShellMenu.Apply();
    }

    // ---------- Teclas ----------

    FrameworkElement Keys()
    {
        var p = Page("Teclas", "A roda abre enquanto você arrasta um arquivo: sem soltar o mouse, aperte a tecla de abrir. Com a roda aberta, as outras teclas trocam de roda.");
        FrameworkElement Modifier(string label, Func<uint> get, Action<uint> set, string help) =>
            Ui.Setting(label, Ui.Combo(Config.Modifiers.Select(k => (k.vk.ToString(), k.name)), get().ToString(), v =>
            {
                uint chosen = uint.Parse(v), before = get();
                if (chosen == before) return;
                // As três rodas precisam de teclas diferentes: quem já usava a tecla escolhida fica com a que sobrou.
                Set(() =>
                {
                    if (C.ConvertKey == chosen) C.ConvertKey = before;
                    else if (C.ToolsKey == chosen) C.ToolsKey = before;
                    else if (C.ActionsKey == chosen) C.ActionsKey = before;
                    set(chosen);
                });
                Dispatcher.BeginInvoke(ShowPage);
            }), help);
        p.Children.Add(Ui.Group("Durante o arrasto"));
        p.Children.Add(Ui.Card(
            Ui.Setting("Abrir a roda", Ui.Combo(Config.OpenKeys.Select(k => (k.vk.ToString(), k.name)), C.OpenKey.ToString(), v => Set(() => C.OpenKey = uint.Parse(v))),
                "Com o arquivo preso no mouse, esta tecla abre a roda, em Converter. Apertar de novo passa para Ferramentas, depois Ações."),
            Modifier("Trocar para Converter", () => C.ConvertKey, v => C.ConvertKey = v, "Com a roda já aberta, esta tecla mostra a roda Converter. Sem a roda aberta, ela não faz nada. Se você escolher uma tecla que outra roda usa, as duas trocam de tecla."),
            Modifier("Trocar para Ferramentas", () => C.ToolsKey, v => C.ToolsKey = v, "Com a roda já aberta, esta tecla mostra a roda Ferramentas (comprimir, cortar, juntar…). Sem a roda aberta, ela não faz nada. Se você escolher uma tecla que outra roda usa, as duas trocam de tecla."),
            Modifier("Trocar para Ações", () => C.ActionsKey, v => C.ActionsKey = v, "Com a roda já aberta, esta tecla mostra a roda Ações (copiar, mover, renomear…). Sem a roda aberta, ela não faz nada. Se você escolher uma tecla que outra roda usa, as duas trocam de tecla.")));
        p.Children.Add(Ui.Group("Sem arrastar"));
        p.Children.Add(Ui.Card(
            Ui.Setting("Roda pelo teclado", Ui.Combo(Config.Hotkeys.Select(h => (h.id, h.name)), C.Hotkey, v => Set(() => C.Hotkey = v)),
                "Selecione arquivos no Explorador e aperte este atalho: a roda abre para eles. As setas escolhem a fatia e Enter faz."),
            Ui.Setting("Tela de toque: segurar antes de arrastar", Ui.Switch(C.HoldToConvert, v => Set(() => C.HoldToConvert = v)),
                "Em tela de toque não há tecla para apertar durante o arrasto. Ligado, segurar o arquivo parado por um instante antes de arrastar abre a roda Converter.")));
        return p;
    }

    // ---------- Qualidade ----------

    FrameworkElement Quality()
    {
        var p = Page("Qualidade", "Quanto mais qualidade, maior o arquivo. Vale para as conversões; Comprimir tem os seus próprios ajustes.");
        p.Children.Add(Ui.Card(
            Ui.Setting("Imagens", Ui.Combo(new[] { ("100", "Máxima"), ("95", "Muito alta"), ("90", "Alta"), ("80", "Média"), ("70", "Leve") }, C.ImageQuality.ToString(), v => Set(() => C.ImageQuality = int.Parse(v))),
                "Vale para JPG, WebP, AVIF e HEIC, que perdem um pouco de detalhe para ficar menores.\n\nMáxima (100): quase sem perda, arquivo bem grande.\nMuito alta (95) e Alta (90): difícil de notar diferença do original.\nMédia (80): boa para enviar e publicar, arquivo bem menor.\nLeve (70): o menor arquivo; a perda aparece em fotos ampliadas.",
                "JPG, WebP, AVIF e HEIC"),
            Ui.Setting("Vídeo", Ui.Combo(new[] { ("alta", "Alta"), ("media", "Média"), ("leve", "Arquivo menor") }, C.VideoQuality, v => Set(() => C.VideoQuality = v)),
                "Alta: imagem praticamente igual à do original, arquivo maior.\nMédia: perda pouco visível, arquivo bem menor.\nArquivo menor: o menor arquivo; a perda aparece em cenas escuras ou com muito movimento."),
            Ui.Setting("Áudio", Ui.Combo(new[] { ("alta", "Alta"), ("media", "Média"), ("leve", "Arquivo menor") }, C.AudioQuality, v => Set(() => C.AudioQuality = v)),
                "Vale para MP3, M4A, OGG e Opus.\n\nAlta: para música (M4A em 192 kbps).\nMédia: serve para quase tudo (160 kbps).\nArquivo menor: para voz, como gravação de reunião ou aula (112 kbps).\n\nWAV e FLAC não perdem qualidade e ignoram esta opção."),
            Ui.Setting("PDF para imagem", Ui.Combo(new[] { ("300", "300 DPI"), ("200", "200 DPI"), ("150", "150 DPI"), ("600", "600 DPI") }, C.PdfDpi.ToString(), v => Set(() => C.PdfDpi = int.Parse(v))),
                "DPI é a quantidade de pontos por polegada quando cada página do PDF vira JPG ou PNG.\n\n150: para ler na tela, arquivo pequeno.\n200: meio-termo.\n300: para imprimir (o padrão).\n600: para ampliar ou ler letra miúda; arquivo bem grande.")));

        p.Children.Add(Ui.Group("Word, Excel e PowerPoint"));
        p.Children.Add(Ui.Card(
            Ui.Setting("Quem converte os documentos", Ui.Combo(new[] { ("auto", "Automático"), ("office", "Só o Microsoft Office"), ("libreoffice", "Só o LibreOffice") }, C.OfficeEngine, v => Set(() => C.OfficeEngine = v)),
                "Automático: usa o Microsoft Office quando ele está instalado, porque o resultado fica igual ao que você vê no Word, no Excel e no PowerPoint; sem ele, usa o LibreOffice.\n\nEscolha um dos dois só se o resultado de um deles sair diferente do esperado.")));
        return p;
    }

    // ---------- Arquivos novos ----------

    FrameworkElement Files()
    {
        var p = Page("Arquivos novos", "Onde fica o que o Mexerica cria e o que acontece quando ele termina.");
        var where = new TextBlock { Foreground = Ui.Dim, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        Tr.Raw(where);
        var beside = Ui.Button("Ao lado do original", false);
        void ShowWhere()
        {
            where.Text = C.OutputDir.Length == 0 ? Tr.T("Ao lado do original") : C.OutputDir;
            beside.Visibility = C.OutputDir.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        ShowWhere();
        var pick = Ui.Button("Escolher pasta…", false);
        pick.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = Tr.T("Pasta para os arquivos novos") };
            if (d.ShowDialog(this) == true) { Set(() => C.OutputDir = d.FolderName); ShowWhere(); }
        };
        beside.Click += (_, _) => { Set(() => C.OutputDir = ""); ShowWhere(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(beside); buttons.Children.Add(pick);
        var whereRow = (Grid)Ui.Setting("Onde salvar", buttons,
            "Sem pasta escolhida, cada arquivo novo fica na mesma pasta do original, com o mesmo nome e a extensão nova. Com pasta escolhida, tudo vai para ela. Nenhum original é apagado nem substituído.");
        ((StackPanel)whereRow.Children[0]).Children.Add(where);
        p.Children.Add(Ui.Card(
            whereRow,
            Ui.Setting("Mostrar o arquivo novo na pasta ao terminar", Ui.Switch(C.RevealWhenDone, v => Set(() => C.RevealWhenDone = v)),
                "Ao terminar, abre a pasta no Explorador com o arquivo novo já selecionado. Desligado, só aparece o aviso perto do relógio, que também leva ao arquivo."),
            Ui.Setting("Perguntar o nome ao juntar arquivos", Ui.Switch(C.AskMergeName, v => Set(() => C.AskMergeName = v)),
                "Ao juntar vários arquivos num só, abre uma janela para pôr na ordem e dar o nome. Desligado, junta na ordem em que os arquivos vieram e usa o nome do primeiro."),
            Ui.Setting("Pôr o arquivo novo no lugar do original", Ui.Switch(C.ReplaceOriginal, v => Set(() => C.ReplaceOriginal = v)),
                "Ligado, o original vai para a Lixeira e o arquivo novo fica com o nome dele. Vale só quando o novo é o mesmo arquivo de outro jeito e fica na mesma pasta: converter imagem em imagem, vídeo em vídeo ou áudio em áudio, e Comprimir, Tamanho, Girar, Recortar, Fundo, Normalizar, Canais, OCR e PDF/A. Vídeo que vira MP3, Word que vira PDF, Cortar, Dividir e Extrair continuam deixando os dois, e também o que está em pendrive ou pasta de rede, que não têm Lixeira. Para voltar atrás, restaure o original da Lixeira.")));

        p.Children.Add(Ui.Group("Pasta própria por tipo de arquivo novo"));
        FrameworkElement TypeRow(string key, string label)
        {
            var path = new TextBlock { Foreground = Ui.Dim, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
            Tr.Raw(path);
            var same = Ui.Button("Igual às outras", false);
            void Show()
            {
                bool own = C.OutputDirs.TryGetValue(key, out var dir) && dir.Length > 0;
                path.Text = own ? dir! : Tr.T("Igual às outras");
                same.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
            }
            var choose = Ui.Button("Escolher pasta…", false);
            choose.Click += (_, _) =>
            {
                var d = new Microsoft.Win32.OpenFolderDialog { Title = Tr.T("Pasta para os arquivos novos") };
                if (d.ShowDialog(this) == true) { Set(() => C.OutputDirs[key] = d.FolderName); Show(); }
            };
            same.Click += (_, _) => { Set(() => C.OutputDirs.Remove(key)); Show(); };
            Show();
            var both = new StackPanel { Orientation = Orientation.Horizontal };
            both.Children.Add(same); both.Children.Add(choose);
            var row = (Grid)Ui.Setting(label, both);
            ((StackPanel)row.Children[0]).Children.Add(path);
            return row;
        }
        p.Children.Add(new TextBlock
        {
            Text = Tr.T("Para mandar um tipo de arquivo novo sempre para a mesma pasta, seja qual for o original. Ex.: todo PDF criado vai para uma pasta só de PDFs. Sem pasta própria, o tipo segue “Onde salvar”, acima."),
            Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, 10),
        });
        p.Children.Add(Ui.Card(TypeRow("Image", "Imagens"), TypeRow("Video", "Vídeos"), TypeRow("Audio", "Áudios"), TypeRow("Pdf", "PDF"), TypeRow("Doc", "Documentos, planilhas e textos")));

        p.Children.Add(Ui.Group("Janelas de ajuste e aviso"));
        var listen = Ui.Button("Ouvir", false);
        listen.Click += (_, _) => Chime.Play(evenIfOff: true);
        listen.Margin = new Thickness(0, 0, 12, 0);
        var sound = new StackPanel { Orientation = Orientation.Horizontal };
        sound.Children.Add(listen);
        var soundSwitch = Ui.Switch(C.DoneSound, v => Set(() => C.DoneSound = v));
        soundSwitch.VerticalAlignment = VerticalAlignment.Center;
        sound.Children.Add(soundSwitch);
        p.Children.Add(Ui.Card(
            Ui.Setting("Lembrar os ajustes de cada janela", Ui.Switch(C.RememberForms, v => Set(() => { C.RememberForms = v; if (!v) C.FormMemory.Clear(); })),
                "As janelas de ajuste (Comprimir, Carimbar, Tamanho…) abrem com o que você usou da última vez naquele tipo de arquivo. Nome de arquivo, ordem e senha nunca são guardados. Desligado, abrem sempre no padrão e o que estava guardado é apagado."),
            Ui.Setting("Antes e depois no Comprimir de imagens", Ui.Switch(C.CompressPreview, v => Set(() => C.CompressPreview = v)),
                "Ao comprimir uma imagem, a janela mostra o mesmo trecho dela antes e depois, em tamanho real, para você ver a perda antes de fazer. Desligado, a janela mostra só o tamanho previsto."),
            Ui.Setting("Som discreto ao terminar trabalho demorado", sound,
                $"Duas notas curtas e baixas quando termina um trabalho que levou mais de {Chime.AfterSeconds} segundos (um vídeo, um OCR), para você saber sem ficar olhando. Trabalho rápido termina em silêncio. O volume segue o do Windows.")));
        return p;
    }

    // ---------- Pastas monitoradas ----------

    /// O que a pasta faz, em uma ou duas frases.
    internal static string Describe(WatchFolder w)
    {
        string mb(double v) => v.ToString("0.##");
        var convert = Tr.T($"Converte para {w.Target.ToUpperInvariant()}.");
        var compress = w.TargetMb > 0 ? Tr.T($"Comprime o que passar de {mb(w.MinMb)} MB, para ficar com até {mb(w.TargetMb)} MB.") : Tr.T($"Comprime o que passar de {mb(w.MinMb)} MB.");
        var text = w.Action switch { "comprimir" => compress, "ambos" => convert + " " + compress, _ => convert };
        return w.Subfolders ? text + " " + Tr.T("Inclui as subpastas.") : text;
    }

    FrameworkElement Watch()
    {
        var p = Page("Pastas monitoradas", "Tudo o que chegar numa pasta monitorada é convertido ou comprimido sozinho, sem você abrir a roda. Ex.: o que cair em Downloads vira PDF.");
        void Save(Action change)
        {
            Set(change);
            Watchers.Apply();
            Dispatcher.BeginInvoke(ShowPage);
        }
        if (C.WatchFolders.Count == 0)
        {
            var empty = new TextBlock { Text = Tr.T("Nenhuma pasta ainda. Adicione a primeira e escolha o que fazer com o que chegar nela."), Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 16, 16, 16) };
            p.Children.Add(Ui.Card(empty));
        }
        foreach (var w in C.WatchFolders.ToList())
        {
            var folder = w;
            var name = Path.GetFileName(w.Folder.TrimEnd('\\'));
            var title = new TextBlock { Text = name.Length > 0 ? name : w.Folder, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            var path = new TextBlock { Text = w.Folder, Foreground = Ui.Dim, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) };
            Tr.Raw(title); Tr.Raw(path);
            var what = new TextBlock { Text = Describe(w), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            Tr.Raw(what);
            var text = new StackPanel { ToolTip = w.Folder, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(title); text.Children.Add(path); text.Children.Add(what);
            if (!w.Exists)
                text.Children.Add(new TextBlock { Text = Tr.T("Pasta não encontrada (unidade desconectada?). Volta a funcionar sozinha quando ela aparecer."), Foreground = Ui.Orange, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });

            var on = Ui.Switch(w.Enabled, v => Save(() => folder.Enabled = v));
            on.ToolTip = "Ligada";
            var edit = Ui.Button("Editar…", false);
            edit.Click += (_, _) =>
            {
                var r = WatchEdit.Ask(this, folder, false);
                if (r != null) Save(() => { int at = C.WatchFolders.IndexOf(folder); if (at >= 0) C.WatchFolders[at] = r; else C.WatchFolders.Add(r); });
            };
            var remove = Ui.Button("Remover", false);
            remove.Click += (_, _) => Save(() => C.WatchFolders.Remove(folder));
            var side = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            side.Children.Add(edit); side.Children.Add(remove);
            on.Margin = new Thickness(14, 0, 0, 0);
            side.Children.Add(on);

            var row = new DockPanel { Margin = new Thickness(16, 13, 14, 13) };
            var glyph = Ui.Icon("", 20); glyph.Foreground = w.Enabled && w.Exists ? Ui.Orange : Ui.Dim; glyph.Margin = new Thickness(0, 2, 14, 0); glyph.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(glyph, Dock.Left); DockPanel.SetDock(side, Dock.Right);
            row.Children.Add(glyph); row.Children.Add(side); row.Children.Add(text);
            if (!w.Enabled) text.Opacity = 0.6;
            p.Children.Add(Ui.Card(row));
        }
        var add = Ui.Button("Adicionar pasta…", true);
        add.IsDefault = false;
        add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(0, 2, 0, 0);
        add.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = Tr.T("Pasta para monitorar") };
            if (d.ShowDialog(this) != true) return;
            if (C.WatchFolders.Any(x => string.Equals(x.Folder.TrimEnd('\\'), d.FolderName.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
            { Tr.Box(this, "Essa pasta já está na lista.", "Mexerica", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            var r = WatchEdit.Ask(this, new WatchFolder { Folder = d.FolderName }, true);
            if (r != null) Save(() => C.WatchFolders.Add(r));
        };
        p.Children.Add(add);
        return p;
    }

    // ---------- Roda ----------

    string WheelKey => WheelCustom.Key(wheelMode, WheelCustom.Group(wheelSample));

    FrameworkElement Wheel()
    {
        var p = Page("Roda", "Arraste as fatias para o lugar que quiser. Para tirar uma da roda, arraste para Escondidas; para voltar, arraste de lá para a roda. Vale na hora.", 700);
        var editor = Editor = new WheelEditor();

        var kind = Ui.Combo(WheelCustom.Samples.Select(s => (s.sample, s.name)), wheelSample, v => { wheelSample = v; FillWheel(); });
        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        void FillTabs()
        {
            tabs.Children.Clear();
            foreach (var m in new[] { Mode.Convert, Mode.Tools, Mode.Actions })
            {
                var color = new SolidColorBrush(WheelWindow.accent[m]);
                bool on = m == wheelMode;
                var mode = m;
                var tab = new Button
                {
                    Content = Tr.T(WheelWindow.names[m]), Template = Ui.FlatButton(), Padding = new Thickness(16, 6, 16, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand,
                    Background = on ? color : Ui.Panel, BorderBrush = on ? color : Ui.Line, Foreground = on ? Ui.Ink : Ui.Fg, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
                };
                tab.Click += (_, _) => { if (wheelMode == mode) return; wheelMode = mode; FillTabs(); FillWheel(); };
                tabs.Children.Add(tab);
            }
            // As ações são as mesmas para qualquer arquivo: não há tipo para escolher.
            kind.Visibility = wheelMode == Mode.Actions ? Visibility.Hidden : Visibility.Visible;
        }
        FillTabs();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false };
        DockPanel.SetDock(kind, Dock.Right);
        top.Children.Add(tabs);
        top.Children.Add(kind);
        p.Children.Add(top);

        editor.Changed += () => Set(() =>
        {
            C.WheelOrder[WheelKey] = editor.Shown.Concat(editor.Hidden).ToList();
            if (editor.Hidden.Count > 0) C.WheelHidden[WheelKey] = editor.Hidden.ToList(); else C.WheelHidden.Remove(WheelKey);
        });
        // A roda tem o tamanho da de verdade; em janela estreita, encolhe para caber.
        p.Children.Add(wheelBox = new Viewbox { Child = editor, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = editor.Width });
        p.Children.Add(new TextBlock
        {
            Text = Tr.T("A fatia do formato do próprio arquivo não aparece na hora (um JPG não mostra JPG). O botão direito também esconde e mostra."),
            Foreground = Ui.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 8, 0, 0),
        });
        var reset = Ui.Button("Voltar ao padrão desta roda", false);
        reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 12, 0, 18);
        reset.Click += (_, _) => { Set(() => { C.WheelOrder.Remove(WheelKey); C.WheelHidden.Remove(WheelKey); }); FillWheel(); };
        p.Children.Add(reset);

        p.Children.Add(Ui.Group("Aparência"));
        p.Children.Add(Ui.Card(
            Ui.Setting("Tema", Ui.Combo(new[] { ("escuro", "Escuro"), ("claro", "Claro"), ("sistema", "Igual ao Windows") }, C.WheelTheme, v => { Set(() => C.WheelTheme = v); editor.Refresh(); })),
            Ui.Setting("Mais usadas primeiro", Ui.Switch(C.WheelByUse, v => Set(() => C.WheelByUse = v)),
                "Ligado, as fatias que você mais usa passam sozinhas para o começo da roda de cada tipo de arquivo. A arrumação feita acima continua valendo para as demais. A roda desta página mostra a sua arrumação, sem contar o uso."),
            Ui.Setting("Fatia Repetir na roda Ações", Ui.Switch(C.RepeatSlice, v => Set(() => C.RepeatSlice = v)),
                "Ligado, a roda Ações ganha a fatia Repetir, que refaz nos arquivos de agora a última conversão ou ferramenta, com os mesmos ajustes e sem abrir janela. Desligado, a fatia não aparece."),
            Ui.Setting("Opacidade", Ui.Combo(new[] { ("100", "Sólida"), ("93", "Quase sólida"), ("80", "Um pouco transparente"), ("65", "Transparente") }, C.WheelOpacity.ToString(), v => { Set(() => C.WheelOpacity = int.Parse(v)); editor.Refresh(); }),
                "Quanto dá para ver do que está atrás da roda. Sólida esconde tudo; Transparente deixa ver bem a janela ou a área de trabalho por trás das fatias.")));
        FillWheel();
        return p;
    }

    void FillWheel()
    {
        if (Editor == null) return;
        var ops = WheelCustom.Natural(wheelMode, wheelSample);
        var labels = ops.Select(o => o.Label).ToList();
        if (C.WheelOrder.TryGetValue(WheelKey, out var order) && order.Count > 0) labels = WheelCustom.Sort(labels, l => l, order, C);
        C.WheelHidden.TryGetValue(WheelKey, out var hidden);
        hidden ??= new();
        Editor.Load(wheelMode, labels.Where(l => !hidden.Contains(l)).ToList(), labels.Where(hidden.Contains).ToList(), ops.ToDictionary(o => o.Label, o => o.Sub));
    }

    // ---------- Predefinições ----------

    FrameworkElement PresetsPage()
    {
        var p = Page("Predefinições", "Uma predefinição é uma fatia a mais na roda Converter, com formato, qualidade e tamanho já escolhidos. Ex.: “Site” = JPG, qualidade 80, no máximo 1600 px, sem dados de GPS.");
        void Save(Action change) { Set(change); Dispatcher.BeginInvoke(ShowPage); }
        if (C.Presets.Count == 0)
            p.Children.Add(Ui.Card(new TextBlock { Text = Tr.T("Nenhuma ainda."), Foreground = Ui.Dim, Margin = new Thickness(16, 16, 16, 16) }));
        else
            p.Children.Add(Ui.Card(C.Presets.ToList().Select(preset =>
            {
                var edit = Ui.Button("Editar…", false);
                edit.Click += (_, _) => { var n = PresetWindow.Ask(this, preset); if (n != null) Save(() => { int at = C.Presets.IndexOf(preset); if (at >= 0) C.Presets[at] = n; else C.Presets.Add(n); }); };
                var remove = Ui.Button("Remover", false);
                remove.Click += (_, _) => Save(() => C.Presets.Remove(preset));
                var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                buttons.Children.Add(edit); buttons.Children.Add(remove);
                return Ui.Setting(preset.Name, buttons, note: PresetWindow.Describe(preset));
            }).ToArray()));
        var add = Ui.Button("Nova predefinição…", true);
        add.IsDefault = false;
        add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(0, 2, 0, 0);
        add.Click += (_, _) => { var n = PresetWindow.Ask(this, null); if (n != null) Save(() => C.Presets.Add(n)); };
        p.Children.Add(add);

        // Fatias guardadas a partir das janelas das ferramentas.
        p.Children.Add(Ui.Group("Fatias de ferramenta"));
        p.Children.Add(new TextBlock
        {
            Text = Tr.T("Uma ferramenta com os ajustes já escolhidos, como “Comprimir PDF até 4 MB”. Para criar: abra a ferramenta pela roda, ajuste e clique em “Guardar como fatia…”. A fatia aparece na roda Ferramentas daquele tipo de arquivo e faz o trabalho sem abrir janela."),
            Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, 10),
        });
        if (C.ToolPresets.Count == 0)
            p.Children.Add(Ui.Card(new TextBlock { Text = Tr.T("Nenhuma ainda."), Foreground = Ui.Dim, Margin = new Thickness(16, 16, 16, 16) }));
        else
            p.Children.Add(Ui.Card(C.ToolPresets.ToList().Select(slice =>
            {
                var remove = Ui.Button("Remover", false);
                remove.Click += (_, _) => Save(() => C.ToolPresets.Remove(slice));
                var kind = WheelCustom.Samples.FirstOrDefault(s => WheelCustom.Group(s.sample) == slice.Group).name ?? slice.Group;
                return Ui.Setting(slice.Name, remove, note: $"{Tr.T(slice.Tool)} ({Tr.T(kind)})");
            }).ToArray()));
        return p;
    }
}
