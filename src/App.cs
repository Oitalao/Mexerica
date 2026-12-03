using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace Mexerica;

static class App
{
    public static Toast Toast = null!;
    static WheelWindow wheel = null!;
    static InputHooks hooks = null!;
    static WF.NotifyIcon tray = null!;
    static WF.ToolStripMenuItem pauseItem = null!;
    static WF.ToolStripMenuItem updateItem = null!;
    static string? offeredVersion;

    /// Há versão nova: aparece no topo do menu do ícone.
    public static void OfferUpdate(string version) { offeredVersion = version; updateItem.Text = Tr.T($"Atualizar para a versão {version}"); updateItem.Visible = true; }
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [STAThread]
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if (Environment.GetEnvironmentVariable("MEXERICA_TESTE_APP") is { Length: > 0 } regression)
        { Environment.ExitCode = AppRegression.Run(regression); return; }
        if (Environment.GetEnvironmentVariable("MEXERICA_TESTE_UI") is string language && language.Length > 0)
        { RenderUi(language); return; }
        // Abre só a janela de configurações numa seção (ex.: "qualidade" ou "qualidade:lista" para já abrir a primeira lista).
        if (Environment.GetEnvironmentVariable("MEXERICA_TESTE_JANELA") is { Length: > 0 } onlyWindow)
        {
            var parts = onlyWindow.Split(':');
            var single = new Application();
            var window = new SettingsWindow(parts[0]) { WindowStartupLocation = WindowStartupLocation.Manual, Left = 40, Top = 40, Topmost = true };
            if (parts.Length > 1)
                window.ContentRendered += (_, _) =>
                {
                    var combo = AppRegression.Logical(window).OfType<System.Windows.Controls.ComboBox>().FirstOrDefault();
                    if (combo != null) combo.IsDropDownOpen = true;
                };
            single.Run(window);
            return;
        }
        if (Environment.GetEnvironmentVariable("MEXERICA_TESTE_EDITOR") is string ed && ed.Length > 0)
        { VideoEditorTest.Run(ed.Split('|')); return; }
        if (args.Length >= 1 && args[0] == "--executar")
        {
            Catalog.Legacy = true;
            if (args.Length < 4) { Environment.ExitCode = 2; return; }
            try { Environment.ExitCode = SelfTest(args); }
            catch (Exception ex)
            {
                Environment.ExitCode = 1; Log.Write(ex.ToString());
                try { File.WriteAllText(args[3], "ERRO " + args[2] + ": " + Friendly(ex)); } catch { }
            }
            MsOffice.Shutdown();
            return;
        }
        if (args.Length >= 1 && Cli.Verbs.Contains(args[0].ToLowerInvariant())) { Environment.ExitCode = Cli.Run(args); MsOffice.Shutdown(); return; }
        if (args.Length >= 1 && args[0] == "--remover-menu") { ShellMenu.Remove(); return; }
        if (args.Length >= 1 && args[0] == "--sair") { QuitOther(); return; }
        // Do menu do botão direito: --menu-lista <modo> <opção> <arquivo com a lista> (todos os selecionados de uma vez)
        bool fromMenu = args.Length >= 4 && args[0] is "--menu" or "--menu-lista";
        var menuFiles = fromMenu ? MenuFiles(args) : Array.Empty<string>();
        using var mutex = new Mutex(true, @"Local\Mexerica.Instancia", out bool first);
        if (!first)
        {
            if (fromMenu) ShellMenu.Send(args[1], args[2], menuFiles);
            else SignalOther(args);
            return;
        }
        if (fromMenu && Enum.TryParse<Mode>(args[1], out var m0)) foreach (var f in menuFiles) MenuAdd(m0, args[2], f);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Log.Write("erro: " + e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("fatal: " + e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Write("tarefa: " + e.Exception); e.SetObserved(); };
        bool firstRun = args.Contains("--boas-vindas") || !File.Exists(Path.Combine(Paths.Data, "config.json"));
        app.Startup += (_, _) => Start(fromMenu || args.Contains("--silencioso"), firstRun && !fromMenu);
        app.Run();
        MsOffice.Shutdown();
    }

    static void RenderUi(string language)
    {
        Config.Now.Language = language;
        if (!Tr.T("Mexerica: configurações").Contains("Mexerica", StringComparison.Ordinal) ||
            Tr.T("PDF") != "PDF" || (Tr.Code != "pt-BR" && Tr.T("3 itens") == "3 itens"))
            throw new InvalidOperationException("Catálogo de idioma ou marcadores inválidos.");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var probe = new System.Windows.Controls.TextBlock { Text = "Salvar" };
        probe.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, probe));
        probe.Text = "Cancelar";
        if (probe.Text != Tr.T("Cancelar")) throw new InvalidOperationException("Tradução dinâmica inválida.");
        var folder = Path.Combine(Environment.GetEnvironmentVariable("MEXERICA_TESTE_DADOS") ?? AppContext.BaseDirectory, "capturas");
        Directory.CreateDirectory(folder);
        var settings = new SettingsWindow();
        Render(settings, Path.Combine(folder, $"configuracoes-{language}.png"));
        var sample = Path.Combine(folder, "amostra.jpg");
        using (var image = new ImageMagick.MagickImage(ImageMagick.MagickColors.SteelBlue, 800, 600)) image.Write(sample);
        var wheelPreview = new WheelWindow(Catalog.For, (_, _) => { });
        wheelPreview.Preview(sample);
        Render(wheelPreview, Path.Combine(folder, $"roda-{language}.png"));
        foreach (var id in new[] { "teclas", "qualidade", "arquivos", "roda", "predefinicoes" })
            Render(new SettingsWindow(id), Path.Combine(folder, $"configuracoes-{id}-{language}.png"));
        var dragging = new SettingsWindow("roda");
        var wheelEditor = dragging.Editor!;
        wheelEditor.Toggle(wheelEditor.Shown[^1]);
        wheelEditor.Press(wheelEditor.SliceCenter(0)); wheelEditor.MoveTo(wheelEditor.SliceCenter(0) + new Vector(10, 10), true);
        wheelEditor.MoveTo(wheelEditor.SliceCenter(4) + new Vector(6, 4), true);
        Render(dragging, Path.Combine(folder, $"configuracoes-roda-arrasto-{language}.png"));
        Config.Now.WheelOrder.Clear(); Config.Now.WheelHidden.Clear();
        Render(new PresetWindow(null), Path.Combine(folder, $"predefinicao-{language}.png"));
        Config.Now.WatchFolders = new()
        {
            new WatchFolder { Folder = folder, Target = "jpg", Subfolders = true },
            new WatchFolder { Folder = folder, Action = "comprimir", Enabled = false },
            new WatchFolder { Folder = Path.Combine(folder, "nao-existe"), Action = "ambos", TargetMb = 2 },
        };
        Render(new SettingsWindow("pastas"), Path.Combine(folder, $"pastas-{language}.png"));
        Render(new WatchEdit(Config.Now.WatchFolders[2], false), Path.Combine(folder, $"pasta-editar-{language}.png"));
        Config.Now.WatchFolders = new();
        Render(new HistoryWindow(), Path.Combine(folder, $"recentes-{language}.png"));
        Render(new WhatsNewWindow("1.1.0", "- Novidade de exemplo\n- Outra novidade"), Path.Combine(folder, $"novidades-{language}.png"));
        Render(new HelpWindow(), Path.Combine(folder, $"como-usar-{language}.png"));
        Render(new WelcomeWindow(), Path.Combine(folder, $"boas-vindas-{language}.png"));
        Window Make(Type type, params object[] values) => (Window)Activator.CreateInstance(type, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, values, null)!;
        var editor = Make(typeof(ImageEditor), sample, false);
        Render(editor, Path.Combine(folder, $"editor-imagem-{language}.png"));
        foreach (var tool in new[] { "Adjust", "Pen", "Arrow", "Box", "Text", "Redact" })
        {
            AppRegression.Call(typeof(ImageEditor), editor, "SetTool", Enum.Parse(typeof(ImageEditor).GetNestedType("Tool", System.Reflection.BindingFlags.NonPublic)!, tool));
            Render(editor, Path.Combine(folder, $"editor-{tool}-{language}.png"));
        }
        var pdf = Path.Combine(folder, "amostra.pdf");
        using (var document = new PdfSharp.Pdf.PdfDocument()) { for (int i = 0; i < 3; i++) document.AddPage(); document.Save(pdf); }
        var pages = Make(typeof(PdfPagesWindow), pdf);
        AppRegression.OnUi(async () => { await (Task)AppRegression.Call(typeof(PdfPagesWindow), pages, "Load", pdf)!; return true; });
        Render(pages, Path.Combine(folder, $"organizar-{language}.png"));
        var redact = Make(typeof(PdfRedactWindow), pdf);
        AppRegression.OnUi(async () =>
        {
            typeof(PdfRedactWindow).GetField("doc", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(redact, await Pdf.Open(pdf));
            typeof(PdfRedactWindow).GetField("count", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(redact, 3);
            await (Task)AppRegression.Call(typeof(PdfRedactWindow), redact, "Show", 1)!; return true;
        });
        Render(redact, Path.Combine(folder, $"tarjar-{language}.png"));
        Render(Make(typeof(MetaWindow), new[] { sample }, new List<(string, string, string)> { ("EXIF", "Artist", "Autor de teste"), ("GPS", "GPSLatitude", "0") }), Path.Combine(folder, $"metadados-{language}.png"));
        Render(new FloatWindow(new[] { sample }) { Width = 150 }, Path.Combine(folder, $"flutuar-{language}.png"));
        Form.Capture = w => Render(w, Path.Combine(folder, $"qr-{language}.png"));
        QrWindow.Show("amostra.jpg\tContato\t" + System.Text.Json.JsonSerializer.Serialize("BEGIN:VCARD\nFN:Contato de teste\nEND:VCARD"));
        var toast = new Toast(); Form.Capture = _ => { };
        toast.Done("Pronto", "amostra.jpg", sample, () => { });
        Render(toast, Path.Combine(folder, $"aviso-{language}.png"));
        Form.Capture = null;
        // Janelas de ajuste das ferramentas de PDF e de juntar/renomear.
        var docs = new[] { @"C:\Clientes\Peticao inicial.pdf", @"C:\Clientes\RG.jpg", @"C:\Clientes\Comprovante de residencia.pdf" };
        string shot = "";
        Form.Capture = w => Render(w, Path.Combine(folder, $"{shot}-{language}.png"));
        foreach (var (name, ask) in new (string, Func<string[], P?>)[]
        {
            ("juntar", Dialogs.MergeName), ("limite", Dialogs.SizeLimit), ("carimbar", Dialogs.Stamp),
            ("senha", Dialogs.PdfProtect), ("converter-juntar", fs => Dialogs.ConvertMerge(fs, "PDF")), ("renomear", Dialogs.Rename), ("dividir", fs => Dialogs.SplitPdf(fs.Take(1).ToArray())),
        })
        { shot = name; ask(docs); }
        var test = Path.Combine(folder, "pasta-teste-" + language);
        if (Directory.Exists(test)) Directory.Delete(test, true);
        Directory.CreateDirectory(test);
        var testDir = TestFolder.Create(test);
        // Janela de ferramenta aberta pela roda: com o botão de guardar como fatia.
        shot = "comprimir";
        Form.Context = (Mode.Tools, "Comprimir", "Image");
        Dialogs.Compress(new[] { Path.Combine(testDir, Tr.T("foto") + ".jpg") }, "imagem");
        Form.Context = null;
        Form.Capture = null;
        app.Shutdown();
    }

    static void Render(Window window, string file)
    {
        var visual = (FrameworkElement)window.Content;
        var width = window.Width;
        if (double.IsNaN(width)) width = 560;
        var maxHeight = Math.Min(double.IsNaN(window.Height) ? 2000 : window.Height, window.MaxHeight);
        visual.Measure(new System.Windows.Size(width, maxHeight));
        Tr.TranslateTree(visual);
        visual.Measure(new System.Windows.Size(width, maxHeight));
        var height = Math.Min(window.MaxHeight, double.IsNaN(window.Height) ? visual.DesiredSize.Height : window.Height);
        visual.Arrange(new Rect(0, 0, width, height));
        visual.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        if (window is WheelWindow) bitmap.Render(visual);
        else
        {
            var canvas = new DrawingVisual();
            using (var drawing = canvas.RenderOpen())
            {
                drawing.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
                drawing.DrawRectangle(new VisualBrush(visual) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
                    ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, width, height) }, null, new Rect(0, 0, width, height));
            }
            bitmap.Render(canvas);
        }
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file); png.Save(stream);
    }

    /// Abrir o Mexerica de novo (pelo menu Iniciar) mostra as configurações da instância que já está rodando.
    static void SignalOther(string[] args)
    {
        if (args.Contains("--silencioso")) return;
        try { using var ev = EventWaitHandle.OpenExisting(@"Local\Mexerica.Mostrar"); ev.Set(); } catch { }
    }

    /// Pedido do instalador (antes de atualizar ou remover): fecha a cópia que está na bandeja e espera ela sair.
    static void QuitOther()
    {
        try { using var ev = EventWaitHandle.OpenExisting(@"Local\Mexerica.Sair"); ev.Set(); } catch { return; }
        var me = System.Diagnostics.Process.GetCurrentProcess();
        foreach (var p in System.Diagnostics.Process.GetProcessesByName("Mexerica").Where(p => p.Id != me.Id))
        {
            try { if (!p.WaitForExit(10000)) p.Kill(true); } catch { }
        }
    }

    static void Quit()
    {
        tray.Visible = false;
        hooks.Dispose();
        Application.Current.Shutdown();
    }

    static void Start(bool quiet, bool welcome = false)
    {
        Toast = new Toast();
        wheel = new WheelWindow(Catalog.For, Run);
        new System.Windows.Interop.WindowInteropHelper(wheel).EnsureHandle();

        var ui = Application.Current.Dispatcher;
        // Instrução para as IAs de linha de comando: reescrita quando a versão muda (as janelas de ajuste exigem a thread da tela).
        ui.BeginInvoke(Skill.Install, DispatcherPriority.ApplicationIdle);
        hooks = new InputHooks { WheelOpen = () => wheel.Active, OnKey = OnKey, OnHotkey = OnHotkey, OnScroll = OnScroll };
        hooks.Escape += () => ui.BeginInvoke(wheel.Disarm);
        hooks.MouseUp += () => ui.BeginInvoke(() =>
        {
            if (!wheel.IsArmed || wheel.IsKeyboard) return;
            // O soltar do botão chega antes do Drop; espera um pouco para não cortar a operação.
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            t.Tick += (_, _) => { t.Stop(); if (!hooks.ButtonDown && !wheel.IsKeyboard) wheel.Disarm(); };
            t.Start();
        });
        hooks.MouseDown += p =>
        {
            // Pelo teclado, clicar fora da roda fecha.
            if (wheel.IsArmed && wheel.IsKeyboard)
                Application.Current.Dispatcher.BeginInvoke(() => { if (!wheel.Contains(p)) wheel.Disarm(); });
        };
        hooks.TouchHold += () => Application.Current.Dispatcher.BeginInvoke(() =>
        {
            if (Config.Now.HoldToConvert && !Config.Now.Paused && !wheel.IsArmed && hooks.ButtonDown) wheel.Arm(Mode.Convert);
        });

        var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Mexerica.Mostrar");
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => Application.Current.Dispatcher.BeginInvoke(OpenSettings), null, -1, false);
        var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Mexerica.Sair");
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => Application.Current.Dispatcher.BeginInvoke(Quit), null, -1, true);

        BuildTray();
        ShellMenu.Listen((m, label, file) => ui.BeginInvoke(() => MenuAdd(m, label, file)));
        ShellMenu.Apply();
        Hw.Warm();
        System.Threading.Tasks.Task.Run(Robust.CleanOldTemps);
        Watchers.Apply();
        Updater.Start();
        lock (menuQueue) menuReady = true;
        ui.BeginInvoke(MenuFlushLater);
        Application.Current.Dispatcher.BeginInvoke(Trim, DispatcherPriority.ApplicationIdle);
        if (welcome)
        {
            Config.Now.Save(); // daqui em diante não é mais a primeira vez
            new WelcomeWindow().Show();
        }
        else if (!quiet)
            Toast.Show("Mexerica ligado", $"Arraste um arquivo e, sem soltar, aperte {Config.KeyName(Config.Now.OpenKey)}.");
    }

    static Mode? ModeFor(uint vk)
    {
        var c = Config.Now;
        if (vk == c.ConvertKey) return Mode.Convert;
        if (vk == c.ToolsKey) return Mode.Tools;
        if (vk == c.ActionsKey) return Mode.Actions;
        return null;
    }

    // Roda dentro do gancho do teclado: só decide e agenda, nada pesado aqui.
    static bool OnKey(uint vk)
    {
        if (Config.Now.Paused) return false;
        var d = Application.Current.Dispatcher;
        // "Aberta" só depois que a roda recebeu arquivos (ou veio pelo teclado). Antes disso nenhuma tecla é engolida:
        // num arrasto que não é de arquivo (selecionar texto, Espaço+arrastar do Photoshop) tudo segue normal.
        bool open = wheel.Active;
        if (vk == Config.Now.OpenKey)
        {
            d.BeginInvoke(() => { if (wheel.Active) wheel.Cycle(); else if (!wheel.IsArmed && hooks.ButtonDown) wheel.Arm(Mode.Convert); });
            return open; // no arrasto de arquivo o Windows já ignora a tecla; fora dele ela tem que chegar ao programa
        }
        if (!open) return false;
        if (ModeFor(vk) is Mode m) { d.BeginInvoke(() => wheel.SetMode(m)); return true; }
        // Roda pelo teclado: digitar o começo do nome escolhe a fatia ("pd" vai para PDF).
        if (wheel.IsKeyboard && (vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A)) { char typed = (char)vk; d.BeginInvoke(() => wheel.Type(typed)); return true; }
        switch (vk)
        {
            case 0x25 or 0x26: d.BeginInvoke(() => wheel.Step(-1)); return true; // ← ↑
            case 0x27 or 0x28: d.BeginInvoke(() => wheel.Step(1)); return true;  // → ↓
            case 0x09: d.BeginInvoke(() => { if (wheel.Faces > 1) wheel.Flip(1); else wheel.Cycle(); }); return true; // Tab vira a roda (ou troca, se ela tem um lado só)
            case 0x0D:
                d.BeginInvoke(() =>
                {
                    bool drag = !wheel.IsKeyboard;
                    if (!wheel.HasFiles) return;
                    if (wheel.RunSelected() && drag) Native.Tap(0x1B); // termina o arrasto sem soltar em lugar nenhum
                });
                return true;
        }
        return wheel.IsKeyboard; // pela roda do teclado, as demais teclas não vazam para o Explorador
    }

    // Roda do mouse com a roda aberta: vira para o outro lado quando há mais de um.
    static bool OnScroll(int delta)
    {
        if (Config.Now.Paused || wheel.Faces < 2) return false;
        Application.Current.Dispatcher.BeginInvoke(() => wheel.Flip(delta > 0 ? -1 : 1));
        return true;
    }

    // Atalho da roda pelo teclado: só vale com o Explorador (ou a área de trabalho) em primeiro plano.
    static bool OnHotkey()
    {
        if (Config.Now.Paused || !Explorer.IsExplorer(Native.GetForegroundWindow())) return false;
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            var fs = Explorer.Selection();
            // Nada selecionado: vale o que foi copiado (um print de tela, uma imagem de um site, arquivos copiados).
            if (fs.Length == 0) fs = Copied();
            if (fs.Length == 0) { Toast.Show("Nada selecionado", "Selecione arquivos no Explorador, ou copie uma imagem, e use o atalho de novo."); return; }
            Native.GetCursorPos(out var p);
            // Se o cursor está longe da janela, abre no meio dela.
            var fg = Native.GetAncestor(Native.GetForegroundWindow(), 2);
            if (Native.GetWindowRect(fg, out var r) && !(p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom))
                p = new Native.POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
            wheel.ArmKeyboard(Mode.Convert, fs, p);
        });
        return true;
    }

    /// O que está na área de transferência, como arquivos: os arquivos copiados ou a imagem copiada, gravada num temporário
    /// sem perda (BMP, para a roda oferecer PNG, JPG, PDF…). O que sair dela vai para Downloads, como tudo o que nasce de temporário.
    internal static string[] Copied()
    {
        try
        {
            if (Clipboard.ContainsFileDropList())
                return Clipboard.GetFileDropList().Cast<string>().Where(f => File.Exists(f) || Directory.Exists(f)).ToArray();
            if (!Clipboard.ContainsImage()) return Array.Empty<string>();
            var image = Clipboard.GetImage();
            if (image == null) return Array.Empty<string>();
            return new[] { SaveCopied(image) };
        }
        catch (Exception ex) { Log.Write("área de transferência: " + ex.Message); return Array.Empty<string>(); }
    }

    static readonly List<(string dir, DateTime when)> copiedDirs = new();

    /// Grava a imagem copiada num temporário e avisa que o resultado dela vai para Downloads
    /// (sem o aviso, o arquivo novo nasceria dentro da pasta temporária, que o Mexerica apaga depois).
    internal static string SaveCopied(BitmapSource image)
    {
        // Cada tentativa deixa um BMP grande: os de mais de uma hora já serviram ou foram abandonados.
        foreach (var old in copiedDirs.Where(c => DateTime.Now - c.when > TimeSpan.FromHours(1)).ToList()) { Paths.TryDelete(old.dir); copiedDirs.Remove(old); }
        var dir = Paths.Temp();
        copiedDirs.Add((dir, DateTime.Now));
        var encoder = new BmpBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
        var file = Path.Combine(dir, Tr.T("Imagem copiada") + DateTime.Now.ToString(" yyyy-MM-dd HH.mm.ss") + ".bmp");
        using (var stream = File.Create(file)) encoder.Save(stream);
        Paths.RedirectSource(file, Path.Combine(Paths.Downloads(), Path.GetFileName(file)));
        return file;
    }

    /// Menu do ícone: abre a roda para o que foi copiado, em qualquer programa.
    static void OpenCopied()
    {
        if (Config.Now.Paused) { Toast.Show("Mexerica pausado", "Tire a pausa pelo ícone perto do relógio."); return; }
        var fs = Copied();
        if (fs.Length == 0) { Toast.Show("Nada copiado", "Copie uma imagem (um print de tela, por exemplo) ou arquivos e tente de novo."); return; }
        Native.GetCursorPos(out var p);
        var area = SystemParameters.WorkArea;
        var k = Native.ScaleAt(p);
        wheel.ArmKeyboard(Mode.Convert, fs, new Native.POINT { X = (int)((area.Left + area.Width / 2) * k), Y = (int)((area.Top + area.Height / 2) * k) });
    }

    // ---------- Pedidos do menu do botão direito ----------
    // O Windows abre um processo por arquivo selecionado; cada um entrega seu arquivo aqui.
    // Pedidos iguais que chegam juntos viram um trabalho só (assim 30 fotos = 30 conversões em paralelo, um aviso).
    static readonly Dictionary<(Mode, string), List<string>> menuQueue = new();
    static DispatcherTimer? menuTimer;
    static bool menuReady;

    static string[] MenuFiles(string[] args)
    {
        if (args[0] == "--menu") return new[] { args[3] };
        try
        {
            var list = File.ReadAllLines(args[3], Encoding.UTF8).Where(l => l.Length > 0).ToArray();
            File.Delete(args[3]);
            return list;
        }
        catch (Exception ex) { Log.Write("lista do menu: " + ex.Message); return Array.Empty<string>(); }
    }

    static void MenuAdd(Mode mode, string label, string file)
    {
        lock (menuQueue)
        {
            if (!menuQueue.TryGetValue((mode, label), out var l)) menuQueue[(mode, label)] = l = new List<string>();
            if (!l.Contains(file, StringComparer.OrdinalIgnoreCase)) l.Add(file);
            if (!menuReady) return; // ainda abrindo: Start chama MenuFlushLater
        }
        MenuFlushLater();
    }

    static void MenuFlushLater()
    {
        menuTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Normal, (_, _) => MenuFlush(), Application.Current.Dispatcher);
        menuTimer.Stop(); menuTimer.Start();
    }

    static void MenuFlush()
    {
        menuTimer?.Stop();
        List<((Mode mode, string label) key, string[] files)> batch;
        lock (menuQueue) { batch = menuQueue.Select(kv => (kv.Key, kv.Value.ToArray())).ToList(); menuQueue.Clear(); }
        foreach (var ((mode, label), files) in batch)
        {
            if (Config.Now.Paused) { Toast.Show("Mexerica pausado", "Tire a pausa pelo ícone perto do relógio."); return; }
            var fs = files.Where(f => File.Exists(f) || Directory.Exists(f)).ToArray();
            if (fs.Length == 0) continue;
            if (label == ShellMenu.Wheel)
            {
                Native.GetCursorPos(out var pt);
                wheel.ArmKeyboard(mode, fs, pt);
                continue;
            }
            var op = Catalog.For(mode, fs).FirstOrDefault(o => o.Label == label);
            if (op == null)
            {
                Toast.Show($"“{label}” não vale para essa seleção",
                    fs.Length == 1 ? "Essa opção precisa de dois ou mais arquivos. Selecione todos e tente de novo." :
                    "Essa opção funciona com um arquivo por vez, ou os arquivos são de tipos diferentes.", error: true);
                continue;
            }
            Run(op, fs);
        }
    }


    /// Conta o uso da fatia (para "mais usadas primeiro") e guarda a operação para a fatia Repetir.
    /// Só vira "a última" o que dá para refazer sem perguntar: sem janela, ou com janela de campos simples, e nunca com senha.
    static void Remember(Op op, P p)
    {
        if (op.Replay) return;
        try
        {
            var c = Config.Now;
            var key = WheelCustom.UseKey(op);
            c.WheelUse[key] = (c.WheelUse.TryGetValue(key, out var n) ? n : 0) + 1;
            // Ajuste que depende de arquivo temporário (a camada desenhada no editor de imagem) não se repete: o arquivo já foi apagado.
            bool repeatable = (op.Fixed || op.Ask == null || Form.Used) && !p.ContainsKey("_tmp") && !p.ContainsKey("camada");
            if (repeatable && !Memory.Secret(p.Keys))
                c.Last = new LastOp { Mode = op.Mode.ToString(), Label = op.Label, Group = op.Group, Params = op.Fixed ? new() : Memory.Clean(p, true) };
            c.Save();
        }
        catch (Exception ex) { Log.Write("lembrar: " + ex.Message); }
    }

    static async void Run(Op op, string[] files)
    {
        files = Robust.Resolve(files);
        if (op.Ui != null)
        {
            try { op.Ui(files); }
            catch (Exception ex) { Log.Write(ex.ToString()); Toast.Show("Não deu certo", ex.Message, error: true); }
            return;
        }
        // PDFs com senha: pede a senha e descriptografa para um temp antes de tudo, porque a janela da ferramenta
        // (Organizar, Tarjar, Dividir) já precisa abrir o PDF.
        var originals = files;
        string? pwTmp = null;
        try { (files, pwTmp) = await UnlockPdfs(files); }
        catch (OperationCanceledException) { Trim(); return; }
        catch (Exception ex) { Log.Write(ex.ToString()); Toast.Show("Não deu certo", Friendly(ex), error: true); return; }
        P p = P.None;
        Form.Used = false;
        if (op.Ask != null)
        {
            Form.Context = op.Fixed || op.Replay ? null : (op.Mode, op.Label, op.Group);
            try { p = op.Ask(files)!; }
            catch (Exception ex) { Log.Write(ex.ToString()); Toast.Show("Não deu certo", ex.Message, error: true); p = null!; }
            finally { Form.Context = null; }
            if (p == null) { if (pwTmp != null) Paths.TryDelete(pwTmp); Trim(); return; }
        }
        Remember(op, p);
        string what = files.Length == 1 ? Path.GetFileName(files[0].TrimEnd('\\')) : $"{files.Length} arquivos";
        // Ordem escolhida na janela de ajustes (juntar, carimbar): os arquivos seguem nela, e os motores sabem a ordem.
        if (!ReferenceEquals(p, P.None) && p.ContainsKey("ordem")) { files = Form.Ordered(files, p); originals = Form.Ordered(originals, p); }
        if (!ReferenceEquals(p, P.None)) p["arquivos"] = string.Join("\n", files);
        var started = DateTime.Now.AddSeconds(-2);
        var job = new Job();
        Job.Current = job;
        Paths.Enter();
        Toast.Track(job, $"{op.Label}…", what);
        var outputs = new List<string>();
        var errors = new List<string>();
        var pairs = new List<(string src, string dst)>();
        bool canceled = false;
        try
        {
            if (op.All != null && (op.One == null || p.B("juntar")))
            {
                try { var r = await Task.Run(() => op.All(files, p)); if (r != null) outputs.Add(r); }
                catch (OperationCanceledException) { canceled = true; }
                catch (Exception ex) { errors.Add(Friendly(ex)); Log.Write($"{op.Label}: {ex}"); }
            }
            else if (op.One != null)
            {
                var ui = Application.Current.Dispatcher;
                int n = files.Length;
                if (n > 1) Toast.Status(job, $"{op.Label}… 0 de {n}", Path.GetFileName(files[0]));
                canceled = await Each(op, files, p, job, outputs, errors,
                    (d, f) => { if (n > 1) _ = ui.BeginInvoke(() => Toast.Status(job, $"{op.Label}… {d} de {n}", Path.GetFileName(f))); }, pairs);
            }
        }
        finally
        {
            Paths.Leave();
            Job.Current = null;
            Toast.Finish(job);
            if (p.TryGetValue("_tmp", out var tmp)) Paths.TryDelete(tmp);
            if (pwTmp != null) Paths.TryDelete(pwTmp);
            _ = Application.Current.Dispatcher.BeginInvoke(Trim, DispatcherPriority.ApplicationIdle);
        }

        // Tamanhos de antes e depois (medidos antes de o original sair do lugar) e, se a pessoa pediu, o novo no lugar do original.
        string sizes = "";
        bool replaced = false;
        var extra = new List<string>();
        if (!canceled && errors.Count == 0 && op.Show == null && outputs.Count > 0)
        {
            // Dividir ao lado do original devolve só a primeira parte, e HTML para Markdown cria também a pasta das imagens:
            // o resto do que o trabalho criou (nomes que ele reservou) conta na medida e no registro.
            extra = job.Companions.Select(c => c.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(c => (File.Exists(c) || Directory.Exists(c)) && !originals.Contains(c, StringComparer.OrdinalIgnoreCase)
                    && !outputs.Any(o => string.Equals(o.TrimEnd('\\'), c, StringComparison.OrdinalIgnoreCase) || c.StartsWith(o.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))).ToList();
            sizes = Sizes(originals, outputs.Concat(extra).ToList());
            if (Config.Now.ReplaceOriginal && op.Whole) replaced = Replace(originals, files, pairs, outputs);
        }
        if (op.Show == null) History.Add(op.Label, originals, replaced ? outputs : outputs.Concat(extra));
        if (canceled) { Toast.Show("Cancelado", outputs.Count > 0 ? $"{outputs.Count} já estavam prontos" : what, outputs.FirstOrDefault()); return; }
        if (op.Show != null && errors.Count == 0) { Toast.Close(); op.Show(string.Join("\n", outputs)); return; }
        if (errors.Count == 0)
        {
            if (outputs.Count == 0) { Toast.Show("Nada a fazer", "Os arquivos já estavam assim."); return; }
            if ((DateTime.Now - started).TotalSeconds >= Chime.AfterSeconds + 2) Chime.Play();
            var text = job.Warnings.TryPeek(out var warning) ? warning
                : (outputs.Count == 1 ? Path.GetFileName(outputs[0].TrimEnd('\\')) : Tr.T($"{outputs.Count} arquivos criados"))
                  + (sizes.Length > 0 ? " · " + sizes : "") + (replaced ? " · " + Tr.T("original na Lixeira") : "");
            // Com o original na Lixeira, "Desfazer" apagaria o único arquivo que sobrou: quem quiser voltar restaura da Lixeira.
            Toast.Done("Pronto", text, outputs[0], replaced ? null : UndoFor(outputs.Concat(job.Companions).ToList(), originals, started), outputs.ToArray());
            if (Config.Now.RevealWhenDone) Toast.Reveal(outputs[0]);
        }
        else if (outputs.Count > 0)
            Toast.Show($"{outputs.Count} prontos, {errors.Count} com erro", errors[0], outputs[0], error: true);
        else
            Toast.Show("Não deu certo", errors[0], error: true);
    }

    /// "4,2 MB → 1,1 MB": só quando dá para comparar (um resultado, ou um para cada original, todos arquivos).
    internal static string Sizes(string[] inputs, List<string> outputs)
    {
        try
        {
            if (outputs.Count != 1 && outputs.Count != inputs.Length) return "";
            if (inputs.Any(i => !File.Exists(i)) || outputs.Any(o => !File.Exists(o))) return "";
            long before = inputs.Sum(i => new FileInfo(i).Length), after = outputs.Sum(o => new FileInfo(o).Length);
            return before > 0 && after > 0 ? $"{Dialogs.Human(before)} → {Dialogs.Human(after)}" : "";
        }
        catch { return ""; }
    }

    /// Manda um arquivo ou pasta para a Lixeira (trocável nos testes).
    internal static Func<string, bool> Recycle = path =>
    {
        try
        {
            if (File.Exists(path)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else if (Directory.Exists(path)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else return false;
            return true;
        }
        catch (Exception ex) { Log.Write("lixeira: " + ex.Message); return false; }
    };

    internal static Func<string, bool> HasRecycleBin = path =>
    {
        try { var root = Path.GetPathRoot(Path.GetFullPath(path)); return !string.IsNullOrEmpty(root) && !root.StartsWith(@"\\") && new DriveInfo(root).DriveType == DriveType.Fixed; }
        catch { return false; }
    };

    /// "Pôr o arquivo novo no lugar do original": o original vai para a Lixeira e o novo fica com o nome dele.
    /// Só troca o que é seguro trocar: um arquivo novo para aquele original, na mesma pasta e do mesmo tipo
    /// (imagem por imagem, vídeo por vídeo); vídeo que virou MP3 ou Word que virou PDF ficam os dois.
    internal static bool Replace(string[] originals, string[] files, List<(string src, string dst)> pairs, List<string> outputs)
    {
        bool any = false;
        foreach (var (src, dst) in pairs)
        {
            try
            {
                int i = Array.FindIndex(files, f => string.Equals(f, src, StringComparison.OrdinalIgnoreCase));
                if (i < 0 || !string.Equals(originals[i], src, StringComparison.OrdinalIgnoreCase)) continue; // PDF com senha: o que foi usado era uma cópia
                var original = originals[i];
                if (string.Equals(original, dst, StringComparison.OrdinalIgnoreCase) || !File.Exists(original) || !File.Exists(dst)) continue;
                var dir = Path.GetDirectoryName(original)!;
                if (!string.Equals(dir, Path.GetDirectoryName(dst), StringComparison.OrdinalIgnoreCase)) continue;
                var type = Paths.TypeKey(Path.GetExtension(original));
                if (type.Length == 0 || type != Paths.TypeKey(Path.GetExtension(dst))) continue;
                if (pairs.Count(x => string.Equals(x.src, src, StringComparison.OrdinalIgnoreCase)) != 1) continue;
                // Pendrive e pasta de rede não têm Lixeira: lá o Windows apagaria de vez, então os dois ficam.
                if (!HasRecycleBin(original)) continue;
                if (!Recycle(original)) continue;
                any = true; // daqui em diante o novo é o único que existe, mesmo que não dê para pôr o nome do original nele
                var final = dst;
                var named = Path.Combine(dir, Path.GetFileNameWithoutExtension(original) + Path.GetExtension(dst));
                if (!string.Equals(named, dst, StringComparison.OrdinalIgnoreCase) && !File.Exists(named) && !Directory.Exists(named)) { File.Move(dst, named); final = named; }
                int at = outputs.IndexOf(dst);
                if (at >= 0) outputs[at] = final;
            }
            catch (Exception ex) { Log.Write("substituir o original: " + ex.Message); }
        }
        return any;
    }

    /// "Desfazer" do aviso: manda para a Lixeira só o que este trabalho criou (arquivo ou pasta novos, que não são
    /// os originais). Se algum resultado for um arquivo que já existia (edição no lugar), não oferece desfazer.
    static Action? UndoFor(List<string> outputs, string[] inputs, DateTime started)
    {
        var made = new List<string>();
        foreach (var o in outputs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var path = o.TrimEnd('\\');
            if (inputs.Any(i => string.Equals(i.TrimEnd('\\'), path, StringComparison.OrdinalIgnoreCase))) return null;
            DateTime created;
            if (File.Exists(path)) created = File.GetCreationTime(path);
            else if (Directory.Exists(path)) created = Directory.GetCreationTime(path);
            else continue;
            if (created < started) return null;
            made.Add(path);
        }
        if (made.Count == 0) return null;
        return () =>
        {
            // Entre o aviso e o clique o original pode ter sido apagado ou movido: aí o novo é o único que existe e fica.
            if (inputs.Any(i => !File.Exists(i.TrimEnd('\\')) && !Directory.Exists(i.TrimEnd('\\'))))
            {
                Toast.Show("Não dá para desfazer", "O original saiu do lugar; o arquivo novo ficou onde está.");
                return;
            }
            int ok = 0;
            foreach (var m in made)
                if (Recycle(m)) ok++;
            Toast.Show("Desfeito", ok == 1 ? "O arquivo novo foi para a Lixeira." : $"{ok} arquivos novos foram para a Lixeira.");
        };
    }

    /// Se houver PDF com senha, tenta a senha nos pendentes e devolve a lista com cópias
    /// sem senha num temp; os outros arquivos seguem como estão. Cancelar o prompt cancela a operação.
    static async Task<(string[] files, string? tmp)> UnlockPdfs(string[] files)
    {
        if (!Qpdf.Ok) return (files, null);
        var enc = await Task.Run(() => files
            .Where(f => Path.GetExtension(f).Equals(".pdf", StringComparison.OrdinalIgnoreCase) && Qpdf.NeedsPassword(f))
            .ToArray());
        if (enc.Length == 0) return (files, null);
        string? tmp = null;
        bool retry = false;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            while (true)
            {
                var pending = enc.Distinct(StringComparer.OrdinalIgnoreCase).Where(f => !map.ContainsKey(f)).ToArray();
                if (pending.Length == 0) return (files.Select(f => map.TryGetValue(f, out var d) ? d : f).ToArray(), tmp);
                var pw = Dialogs.PdfPassword(pending, retry);
                if (pw == null) throw new OperationCanceledException();
                tmp ??= Paths.Temp();
                foreach (var f in pending)
                {
                    var dir = Path.Combine(tmp, map.Count.ToString()); Directory.CreateDirectory(dir);
                    var dst = Path.Combine(dir, Path.GetFileName(f));
                    try
                    {
                        await Qpdf.Decrypt(f, pw, dst);
                        Paths.RedirectSource(dst, f);
                        map[f] = dst;
                    }
                    catch (WrongPasswordException) { }
                }
                retry = true;
            }
        }
        catch { if (tmp != null) Paths.TryDelete(tmp); throw; }
    }

    /// Roda op.One em cada arquivo, vários ao mesmo tempo (como o File Converter), cada um na sua vaga da barra.
    /// Devolve true se foi cancelado. Os resultados saem na ordem dos arquivos.
    public static Task<bool> EachPublic(Op op, string[] files, P p, Job job, List<string> outputs, List<string> errors) => Each(op, files, p, job, outputs, errors);

    static async Task<bool> Each(Op op, string[] files, P p, Job job, List<string> outputs, List<string> errors, Action<int, string>? onDone = null, List<(string src, string dst)>? pairs = null)
    {
        int n = files.Length, done = 0;
        bool canceled = false;
        var results = new string?[n];
        var gate = Gate(Parallelism(files));
        job.Slots(n);
        var tasks = files.Select((f, i) => Task.Run(async () =>
        {
            Job.Slot(i);
            try
            {
                await gate.WaitAsync(job.Cts.Token);
                try { Robust.CheckNotEmpty(f); results[i] = await op.One!(f, p); }
                finally { gate.Release(); }
            }
            catch (OperationCanceledException) { canceled = true; }
            catch (Exception ex)
            {
                lock (errors) errors.Add($"{(n > 1 ? Path.GetFileName(f) + ": " : "")}{Friendly(ex)}");
                Log.Write($"{op.Label} {f}: {ex}");
            }
            finally
            {
                Job.Progress(1);
                onDone?.Invoke(Interlocked.Increment(ref done), f);
            }
        })).ToArray();
        await Task.WhenAll(tasks);
        for (int i = 0; i < n; i++) if (results[i] is { } r) { outputs.Add(r); pairs?.Add((files[i], r)); }
        return canceled;
    }

    // Vagas compartilhadas por todos os trabalhos: dois lotes ao mesmo tempo (dois cliques no menu)
    // dividem as mesmas vagas em vez de somar e afogar o processador.
    static readonly Dictionary<int, SemaphoreSlim> gates = new();
    static SemaphoreSlim Gate(int par)
    {
        lock (gates)
        {
            if (!gates.TryGetValue(par, out var g)) gates[par] = g = new SemaphoreSlim(par);
            return g;
        }
    }

    /// Quantos arquivos processar ao mesmo tempo. Vídeo já usa o processador inteiro (ou a placa de vídeo),
    /// então vai um por vez; imagem e áudio usam um núcleo cada e ganham muito em paralelo.
    static int Parallelism(string[] files)
    {
        int cores = Environment.ProcessorCount;
        var kinds = files.Select(Catalog.KindOf).Distinct().ToList();
        if (kinds.Contains(Kind.Video)) return 1;
        // Documentos esperam juntos para ir num Office ou LibreOffice só (quantos programas abrem continua limitado lá).
        if (kinds.Count == 1 && kinds[0] is Kind.Doc or Kind.Sheet or Kind.Slides && (Office.Ok || files.All(f => MsOffice.Takes(f, "pdf")))) return kinds[0] == Kind.Doc ? 12 : 6;
        if (kinds.Any(k => k is Kind.Doc or Kind.Slides or Kind.Sheet or Kind.Csv or Kind.Pdf or Kind.Epub or Kind.Html or Kind.Markdown or Kind.Text)) return 2;
        if (kinds.All(k => k is Kind.Image or Kind.Svg or Kind.Audio or Kind.Subtitle)) return Math.Clamp(cores / 2, 2, 8);
        return 2;
    }

    /// Traduz erros técnicos das ferramentas para algo que dá para entender.
    public static string Friendly(Exception ex)
    {
        var m = ex.Message;
        if (ex is FileNotFoundException || ex is DirectoryNotFoundException || m.Contains("No such file", StringComparison.OrdinalIgnoreCase))
            return "O arquivo não existe mais (foi movido ou apagado?)";
        if (ex is UnauthorizedAccessException) return "Sem permissão para gravar nessa pasta";
        if (ex is IOException io && (io.HResult & 0xFFFF) is 112 or 39) return "O disco está cheio";
        if (ex is IOException io2 && (io2.HResult & 0xFFFF) is 32 or 33) return "O arquivo está aberto em outro programa";
        if (ex is ImageMagick.MagickException) return "Não consegui ler essa imagem (arquivo danificado ou formato desconhecido)";
        if (m.Contains("Invalid data found", StringComparison.OrdinalIgnoreCase) || m.Contains("moov atom not found", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Error opening input", StringComparison.OrdinalIgnoreCase))
            return "Não consegui ler esse arquivo de mídia (danificado ou incompleto?)";
        if (m.Contains("does not contain any stream", StringComparison.OrdinalIgnoreCase) || m.Contains("matches no streams", StringComparison.OrdinalIgnoreCase))
            return "Esse arquivo não tem a faixa necessária (sem áudio ou sem vídeo?)";
        if (ex is UglyToad.PdfPig.Core.PdfDocumentFormatException || m.Contains("not a PDF", StringComparison.OrdinalIgnoreCase))
            return "Esse PDF está danificado";
        if (m.Contains("password", StringComparison.OrdinalIgnoreCase) || m.Contains("encrypted", StringComparison.OrdinalIgnoreCase)
            || m.Contains("senha", StringComparison.OrdinalIgnoreCase) || m.Contains("criptografad", StringComparison.OrdinalIgnoreCase))
            return "Esse arquivo tem senha";
        // Conversores adaptados do Filee e bibliotecas de fora falam inglês técnico. O usuário recebe português; o log guarda o original.
        if (ex.TargetSite?.DeclaringType?.Namespace?.StartsWith("Filee", StringComparison.Ordinal) == true || LooksEnglish(m))
            return "Não consegui converter esse arquivo: ele está danificado ou usa um recurso que o Mexerica ainda não entende";
        return Tr.T(m);
    }

    static readonly System.Text.RegularExpressions.Regex english = new(
        @"\b(the|is|are|was|not|can't|cannot|invalid|unknown|failed|damaged|unsupported|missing|error|unexpected|file|stream|value|index)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static bool LooksEnglish(string m) =>
        m.Length > 0 && !m.Any(c => "ãõçáéíóúâêôàÃÕÇÁÉÍÓÚÂÊÔ".Contains(c)) && english.Matches(m).Count >= 2;

    // Modo de teste sem tela: --executar <Convert|Tools> <rótulo|*> <relatório.txt> [--p chave=valor ...] arquivos...
    static int SelfTest(string[] a)
    {
        if (!Enum.TryParse<Mode>(a[1], true, out var mode) || !Enum.IsDefined(mode))
        { File.WriteAllText(a[3], "ERRO: modo inválido. Use Convert, Tools ou Actions."); return 1; }
        var p = new P();
        var files = new List<string>();
        for (int i = 4; i < a.Length; i++)
        {
            if (a[i] == "--p" && i + 1 < a.Length) { var kv = a[++i].Split('=', 2); p[kv[0]] = kv.Length > 1 ? kv[1] : ""; }
            else files.Add(a[i]);
        }
        var fs = Robust.Resolve(files.ToArray());
        bool hasParameters = p.Count > 0;
        if (fs.Length == 0) { File.WriteAllText(a[3], "ERRO: selecione pelo menos um arquivo."); return 1; }
        if (p.ContainsKey("ordem")) fs = Form.Ordered(fs, p);
        p["arquivos"] = string.Join("\n", fs);
        var lines = new List<string>();
        var ops = Catalog.For(mode, fs);
        lines.Add("opcoes: " + string.Join(", ", ops.Select(o => o.Label)));
        int fails = 0;
        if (!ops.Any(o => a[2] == "*" || o.Label == a[2]))
        { lines.Add($"ERRO {a[2]}: essa operação não está disponível para estes arquivos."); fails++; }
        foreach (var op in ops.Where(o => a[2] == "*" || o.Label == a[2]))
        {
            if (op.Ui != null) { lines.Add($"PULA {op.Label} (só na tela)"); continue; }
            if (op.Ask != null && !hasParameters && a[2] == "*") { lines.Add($"PULA {op.Label} (precisa de ajustes)"); continue; }
            var t0 = DateTime.Now;
            var job = new Job(); Job.Current = job;
            Paths.Enter();
            try
            {
                var res = new List<string>();
                var errs = new List<string>();
                if (op.All != null) { var r = op.All(fs, p).GetAwaiter().GetResult(); if (r != null) res.Add(r); }
                else if (op.One != null) Each(op, fs, p, job, res, errs).GetAwaiter().GetResult();
                if (errs.Count > 0) throw new Exception(string.Join(" | ", errs));
                foreach (var warning in job.Warnings) lines.Add("AVISO " + warning);
                lines.Add($"OK   {op.Label} ({(DateTime.Now - t0).TotalSeconds:0.0}s): {string.Join(" | ", res)}");
            }
            catch (Exception ex) { fails++; var f = Friendly(ex); var raw = f == ex.Message ? "" : " | " + ex.Message; lines.Add($"ERRO {op.Label}: {f}{raw}"); }
            finally { Job.Current = null; Paths.Leave(); }
        }
        File.WriteAllLines(a[3], lines, new UTF8Encoding(false));
        return fails;
    }

    static void OpenSettings()
    {
        var existing = Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault();
        if (existing != null) { existing.Activate(); return; }
        // Cada mudança vale na hora; o idioma refaz o ícone da bandeja e a roda.
        SettingsWindow.LanguageChanged = () =>
        {
            tray.Dispose(); BuildTray();
            Tr.Window(wheel); Toast.LanguageChanged();
        };
        new SettingsWindow().ShowDialog();
        pauseItem.Checked = Config.Now.Paused;
    }

    static void BuildTray()
    {
        var menu = new WF.ContextMenuStrip { RightToLeft = Tr.Rtl ? WF.RightToLeft.Yes : WF.RightToLeft.No };
        pauseItem = new WF.ToolStripMenuItem(Tr.T("Pausar")) { CheckOnClick = true, Checked = Config.Now.Paused };
        pauseItem.CheckedChanged += (_, _) =>
        {
            var c = Config.Now.Clone(); c.Paused = pauseItem.Checked; c.Save();
            tray.Text = c.Paused ? Tr.T("Mexerica (pausado)") : "Mexerica";
            if (c.Paused) wheel.Disarm();
        };
        var auto = new WF.ToolStripMenuItem(Tr.T("Iniciar com o Windows")) { Checked = AutoStart, CheckOnClick = true };
        auto.CheckedChanged += (_, _) => AutoStart = auto.Checked;
        var settings = new WF.ToolStripMenuItem(Tr.T("Configurações…"));
        settings.Click += (_, _) => OpenSettings();
        var help = new WF.ToolStripMenuItem(Tr.T("Como usar"));
        help.Click += (_, _) => HelpWindow.ShowOne();
        var testFolder = new WF.ToolStripMenuItem(Tr.T("Criar pasta de teste"));
        testFolder.Click += (_, _) => TestFolder.CreateAndOpen();
        updateItem = new WF.ToolStripMenuItem(Tr.T("Atualizar o Mexerica")) { Visible = false, Font = new System.Drawing.Font(WF.Control.DefaultFont, System.Drawing.FontStyle.Bold) };
        updateItem.Click += (_, _) => _ = Updater.InstallOffered();
        if (offeredVersion != null) OfferUpdate(offeredVersion);
        var copied = new WF.ToolStripMenuItem(Tr.T("Converter o que foi copiado…"));
        copied.Click += (_, _) => OpenCopied();
        var recent = new WF.ToolStripMenuItem(Tr.T("Conversões recentes…"));
        recent.Click += (_, _) => HistoryWindow.ShowOne();
        var log = new WF.ToolStripMenuItem(Tr.T("Abrir registro de erros"));
        log.Click += (_, _) => { var f = Path.Combine(Paths.Data, "log.txt"); if (File.Exists(f)) System.Diagnostics.Process.Start("notepad.exe", f); else Toast.Show("Nenhum erro registrado", "O registro está vazio."); };
        // O mesmo que "mexerica doctor" na linha de comando.
        var check = new WF.ToolStripMenuItem(Tr.T("Verificar integridade do programa…"));
        check.Click += (_, _) =>
        {
            var text = Cli.DoctorText(out int n);
            MessageBox.Show(text, Tr.T("Mexerica: integridade do programa"), MessageBoxButton.OK, n > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
        };
        var quit = new WF.ToolStripMenuItem(Tr.T("Sair"));
        quit.Click += (_, _) => Quit();
        menu.Items.AddRange(new WF.ToolStripItem[] { updateItem, help, testFolder, recent, copied, settings, pauseItem, auto, new WF.ToolStripSeparator(), check, log, quit });
        tray = new WF.NotifyIcon { Icon = MakeIcon(), Text = Config.Now.Paused ? Tr.T("Mexerica (pausado)") : "Mexerica", Visible = true, ContextMenuStrip = menu };
        // Clique simples abre o mesmo menu do botão direito (sem mensagem no canto da tela).
        // Espera o tempo do clique duplo: clique duplo abre as Configurações e não deve piscar o menu antes.
        var single = new WF.Timer { Interval = WF.SystemInformation.DoubleClickTime };
        single.Tick += (_, _) =>
        {
            single.Stop();
            typeof(WF.NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(tray, null);
        };
        tray.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) { single.Stop(); single.Start(); } };
        tray.MouseDoubleClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) { single.Stop(); OpenSettings(); } };
        if (!AutoStartChosen) AutoStart = true;
    }

    static bool AutoStartChosen
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Mexerica"); return k?.GetValue("AutoInicioEscolhido") != null; }
    }

    static bool AutoStart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Mexerica") != null; }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (value) k.SetValue("Mexerica", $"\"{Environment.ProcessPath}\" --silencioso");
                else k.DeleteValue("Mexerica", false);
            }
            using var s = Registry.CurrentUser.CreateSubKey(@"Software\Mexerica");
            s.SetValue("AutoInicioEscolhido", 1);
        }
    }

    static Icon MakeIcon()
    {
        try { return new Icon(Path.Combine(AppContext.BaseDirectory, "mexerica.ico"), WF.SystemInformation.SmallIconSize); }
        catch { return Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application; }
    }

    /// Devolve ao Windows a memória das janelas e imagens que já fecharam (o Mexerica fica o dia todo na bandeja).
    public static void Trim()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        try { Native.SetProcessWorkingSetSize(System.Diagnostics.Process.GetCurrentProcess().Handle, -1, -1); } catch { }
    }
}
