using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Mexerica;

/// Pasta monitorada: tudo o que chegar nela é convertido para Target (o rótulo da fatia, ex.: "PDF", "JPG"),
/// e/ou comprimido quando passa de MinMb. Action: "converter", "comprimir" ou "ambos" (converte e comprime o resultado).
sealed class WatchFolder
{
    public string Folder { get; set; } = "";
    public string Action { get; set; } = "converter";
    public string Target { get; set; } = "PDF";
    public double MinMb { get; set; } = 4;
    /// Tamanho máximo desejado; 0 = compressão média.
    public double TargetMb { get; set; }
    public bool Subfolders { get; set; }
    public bool MoveOriginals { get; set; }
    public bool Enabled { get; set; } = true;

    public WatchFolder Copy() => (WatchFolder)MemberwiseClone();
    [System.Text.Json.Serialization.JsonIgnore] public bool Exists => Folder.Length > 0 && Directory.Exists(Folder);
}

/// Vigia uma pasta e converte/comprime os arquivos novos, um de cada vez, quando terminam de ser gravados.
sealed class FolderWatcher : IDisposable
{
    readonly WatchFolder w;
    readonly FileSystemWatcher fsw;
    readonly Action<string, string?, string?> report;
    readonly SemaphoreSlim one = new(1);
    readonly CancellationTokenSource stop = new();

    // Compartilhados entre os vigias: ao salvar as configurações os vigias são recriados,
    // e o novo não pode pegar um arquivo que o antigo ainda está fazendo ou acabou de gravar.
    static readonly ConcurrentDictionary<string, byte> pending = new(StringComparer.OrdinalIgnoreCase);
    /// Arquivos que nós mesmos gravamos: até quando ignorá-los e qual versão (tamanho e data; -1 = ainda não existe).
    /// Se outro arquivo ocupar o mesmo nome depois, ele deixa de ser considerado nosso.
    static readonly Dictionary<string, (DateTime until, long len, DateTime time)> ours = new(StringComparer.OrdinalIgnoreCase);

    static readonly string[] ignore = { ".tmp", ".crdownload", ".part", ".partial", ".download", ".opdownload", ".lnk", ".ini", ".db" };
    /// Quanto esperar um arquivo que não para de mudar ou continua aberto por outro programa.
    static readonly TimeSpan giveUp = TimeSpan.FromMinutes(30);

    /// report(arquivo, resultado ou null, erro ou null); com resultado e texto, o texto é um detalhe para o aviso.
    public FolderWatcher(WatchFolder w, Action<string, string?, string?> report)
    {
        this.w = w; this.report = report;
        fsw = new FileSystemWatcher(w.Folder) { IncludeSubdirectories = w.Subfolders, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite, InternalBufferSize = 64 * 1024 };
        fsw.Created += (_, e) => Enqueue(e.FullPath, false);
        fsw.Renamed += (_, e) => Enqueue(e.FullPath, false);
        fsw.Changed += (_, e) => Enqueue(e.FullPath, false);
        // Pasta apagada, recriada ou fila de avisos do Windows estourada: o vigia é refeito e confere a pasta inteira.
        fsw.Error += (_, e) =>
        {
            Log.Write($"vigia {w.Folder}: {e.GetException().Message}");
            Broken = true;
            Watchers.Recheck();
        };
        fsw.EnableRaisingEvents = true;
    }

    public bool Broken { get; private set; }

    string OriginalsDir => Path.Combine(w.Folder, "originais");
    bool InOriginals(string path) =>
        path.Equals(OriginalsDir, StringComparison.OrdinalIgnoreCase) || path.StartsWith(OriginalsDir + "\\", StringComparison.OrdinalIgnoreCase);

    /// scan = arquivo que já estava lá (ou chegou dentro de uma pasta): não espera terminar de gravar e não refaz o que já foi feito.
    Task? Enqueue(string path, bool scan)
    {
        if (stop.IsCancellationRequested || InOriginals(path)) return null;
        var name = Path.GetFileName(path);
        if (name.StartsWith("~$") || name.StartsWith(".")) return null;
        if (Directory.Exists(path))
        {
            // Pasta inteira chegando: os arquivos de dentro não geram aviso próprio.
            if (w.Subfolders) _ = Task.Run(() => ScanDir(path));
            return null;
        }
        if (ignore.Contains(Path.GetExtension(path).ToLowerInvariant())) return null;
        if (Ours(path)) return null;
        if (!pending.TryAdd(path, 0)) return null;
        return Task.Run(() => Process(path, scan));
    }

    static (long, DateTime) Stamp(string path)
    {
        try { var f = new FileInfo(path); return f.Exists ? (f.Length, f.LastWriteTimeUtc) : (-1, default); }
        catch { return (-1, default); }
    }

    static bool Ours(string path)
    {
        lock (ours)
        {
            if (!ours.TryGetValue(path, out var m) || m.until <= DateTime.Now) return false;
            if (m.len < 0) return true;
            var (len, time) = Stamp(path);
            return len < 0 || (len == m.len && time == m.time);
        }
    }

    static void Mark(string path, TimeSpan for_)
    {
        var (len, time) = Stamp(path);
        lock (ours) ours[path] = (for_ == TimeSpan.MaxValue ? DateTime.MaxValue : DateTime.Now + for_, len, time);
    }

    string MoveToOriginals(string path)
    {
        Directory.CreateDirectory(OriginalsDir);
        var dest = Free(Path.Combine(OriginalsDir, Path.GetFileName(path)));
        File.Move(path, dest);
        return dest;
    }

    /// O próprio caminho, ou o mesmo nome com 2, 3... no fim, se já existir.
    static string Free(string p)
    {
        var dir = Path.GetDirectoryName(p)!; var b = Path.GetFileNameWithoutExtension(p); var ext = Path.GetExtension(p);
        for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, $"{b} {i}{ext}");
        return p;
    }

    static Op? CompressOp(string file) =>
        Catalog.For(Mode.Tools, new[] { file }).FirstOrDefault(o => o.Label == "Comprimir" && o.One != null);

    bool CanCompress(string file) =>
        w.Action != "converter" && File.Exists(file) && new FileInfo(file).Length > w.MinMb * 1024 * 1024 && CompressOp(file) != null;

    /// Já convertido antes (o arquivo com a extensão de destino está ao lado ou na pasta de saída)?
    bool AlreadyConverted(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path) + "." + w.Target.ToLowerInvariant();
        if (File.Exists(Path.Combine(Path.GetDirectoryName(path)!, name))) return true;
        var o = Paths.ChosenDir(w.Target.ToLowerInvariant());
        return o.Length > 0 && File.Exists(Path.Combine(o, name));
    }

    /// Comprime file. Arquivo gerado por nós é trocado no lugar; o que chegou vai para "originais".
    /// O resultado fica com o nome do arquivo (e a extensão que a compressão der). Devolve null se não deu para reduzir.
    async Task<(string path, string note)?> Compress(string file, bool ours)
    {
        var op = CompressOp(file)!;
        var p = new P();
        if (w.TargetMb > 0) { p["modo"] = "mb"; p["mb"] = w.TargetMb.ToString(System.Globalization.CultureInfo.InvariantCulture); }
        else p["nivel"] = "media";
        string? res;
        try { res = await op.One!(file, p); }
        catch (Exception ex) when (ex.Message.StartsWith("Esse PDF já está bem comprimido"))
        {
            Log.Write($"vigia {file}: já estava comprimido");
            return null;
        }
        if (res == null) return null;
        long before = new FileInfo(file).Length, after = new FileInfo(res).Length;
        // Ganho pequeno não compensa a perda de qualidade (e evita comprimir de novo o que já foi comprimido).
        if (after > before * 0.95) { Paths.TryDelete(res); Log.Write($"vigia {file}: a compressão quase não reduziu"); return null; }
        var final = Path.ChangeExtension(file, Path.GetExtension(res));
        Mark(res, TimeSpan.FromMinutes(1));
        Mark(file, TimeSpan.FromMinutes(1));
        string kept;
        if (ours) { File.Delete(file); kept = file; }
        else kept = MoveToOriginals(file);
        // A extensão mudou (ex.: PNG virou JPG) e já existe outro arquivo com esse nome: não apaga, usa o nome com 2 no fim.
        if (!final.Equals(file, StringComparison.OrdinalIgnoreCase)) final = Free(final);
        var span = ours ? TimeSpan.MaxValue : TimeSpan.FromMinutes(1);
        Mark(final, span);
        File.Move(res, final);
        Mark(final, span); // agora com a versão gravada
        History.Add("Comprimir (pasta monitorada)", new[] { kept }, new[] { final });
        return (final, $"{before / 1048576.0:0.0} MB → {after / 1048576.0:0.0} MB");
    }

    /// Processa o que já está na pasta (pasta nova, configuração mudada ou avisos perdidos).
    /// Devolve true quando tudo o que estava na pasta foi visto até o fim. Se o programa fechar (ou a pasta for
    /// desligada) antes disso, a pasta não conta como varrida e os que faltaram são retomados na próxima vez.
    public Task<bool> ScanExisting() => Task.Run(async () =>
    {
        // Arquivo que outro vigia desta pasta (o de antes de uma mudança de opção) ainda segura não entra na fila:
        // espera ele soltar e olha de novo, senão a pasta contaria como varrida com arquivo por fazer.
        while (true)
        {
            var work = new List<Task>();
            bool busy = false;
            if (!ScanDir(w.Folder, work, () => busy = true)) return false;
            await Task.WhenAll(work);
            if (stop.IsCancellationRequested) return false;
            if (!busy) return true;
            try { await Task.Delay(2000, stop.Token); } catch (OperationCanceledException) { return false; }
        }
    });

    bool ScanDir(string dir, List<Task>? work = null, Action? busy = null)
    {
        try
        {
            var opts = new EnumerationOptions { RecurseSubdirectories = w.Subfolders, IgnoreInaccessible = true };
            foreach (var f in Directory.EnumerateFiles(dir, "*", opts))
            {
                if (pending.ContainsKey(f)) busy?.Invoke();
                if (Enqueue(f, true) is { } task) work?.Add(task);
            }
            return true;
        }
        catch (Exception ex) { Log.Write($"vigia {dir}: {ex.Message}"); return false; }
    }

    static bool Locked(string path)
    {
        try { using var _ = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None); return false; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    async Task Process(string path, bool scan)
    {
        try
        {
            if (!File.Exists(path)) return;
            // Da varredura, só espera se o arquivo ainda estiver sendo gravado.
            if (!scan || Locked(path))
            {
                // Espera o arquivo terminar de chegar: tamanho parado e dá para abrir sozinho.
                var start = DateTime.Now;
                long last = -1;
                for (int stable = 0; stable < 3;)
                {
                    await Task.Delay(700, stop.Token);
                    if (!File.Exists(path)) return;
                    if (DateTime.Now - start > giveUp) { Log.Write($"vigia {path}: continua aberto ou mudando; desisti"); return; }
                    long len;
                    try { len = new FileInfo(path).Length; } catch (IOException) { stable = 0; continue; }
                    if (Locked(path)) { stable = 0; continue; }
                    if (len == last) stable++; else { stable = 0; last = len; }
                }
            }
            if (Ours(path) || new FileInfo(path).Length == 0) return; // arquivo vazio: nada a fazer
            bool doConvert = w.Action != "comprimir", doCompress = w.Action != "converter";
            Op? conv = null;
            if (doConvert && !(scan && AlreadyConverted(path)))
            {
                conv = Catalog.For(Mode.Convert, new[] { path }).FirstOrDefault(o => string.Equals(o.Label, w.Target, StringComparison.OrdinalIgnoreCase));
                if (conv?.One == null) conv = null;
            }
            // Já comprimido antes: o original (com o mesmo nome, talvez outra extensão) está em "originais".
            if (scan && Directory.Exists(OriginalsDir) &&
                Directory.EnumerateFiles(OriginalsDir, Path.GetFileNameWithoutExtension(path) + ".*").Any()) doCompress = false;
            if (conv == null && !(doCompress && CanCompress(path))) return;
            await one.WaitAsync(stop.Token);
            Paths.Enter();
            try
            {
                var job = new Job(); Job.Current = job;
                try
                {
                    string cur = path, note = "";
                    if (conv != null)
                    {
                        var res = await conv.One!(path, P.None);
                        if (res == null) return;
                        Mark(res, TimeSpan.MaxValue);
                        History.Add($"{conv.Label} (pasta monitorada)", new[] { path }, new[] { res });
                        if (w.MoveOriginals) MoveToOriginals(path);
                        cur = res;
                    }
                    if (doCompress && CanCompress(cur))
                    {
                        var done = await Compress(cur, cur != path);
                        if (done != null) { note = done.Value.note; cur = done.Value.path; }
                    }
                    if (cur == path && note == "") return; // nada mudou
                    report(path, cur, note == "" ? null : note);
                }
                finally { Job.Current = null; }
            }
            finally { one.Release(); Paths.Leave(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Write($"vigia {path}: {ex}"); report(path, null, App.Friendly(ex)); }
        finally { pending.TryRemove(path, out _); }
    }

    public void Dispose() { stop.Cancel(); fsw.EnableRaisingEvents = false; fsw.Dispose(); }
}

/// Liga e desliga os vigias conforme as configurações.
static class Watchers
{
    /// Vigias rodando, pela chave (pasta e opções): o que não mudou continua, com a fila intacta.
    static readonly Dictionary<string, FolderWatcher> running = new();
    static Timer? timer;
    static string lastState = "";

    static string Key(WatchFolder w) => string.Join("|", w.Folder.TrimEnd('\\').ToLowerInvariant(), w.Action, w.Target, w.MinMb, w.TargetMb, w.Subfolders, w.MoveOriginals);

    /// Quais pastas ligadas existem agora; se mudar (pasta apagada, pendrive tirado ou recolocado), religa os vigias.
    static string State() => string.Join("|", Config.Now.WatchFolders.Where(w => w.Enabled).Select(w => w.Folder + "=" + w.Exists));

    static readonly HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

    /// Pasta apagada (a unidade continua lá, só a pasta sumiu) sai da lista. Unidade ausente (pendrive, rede) fica, esperando voltar.
    static bool Prune()
    {
        var gone = Config.Now.WatchFolders.Where(w =>
        {
            if (w.Exists) { seen.Add(w.Folder); return false; }
            // Pasta que nunca existiu neste computador (configuração importada de outro) fica esperando existir.
            if (!seen.Contains(w.Folder)) return false;
            try { var root = Path.GetPathRoot(w.Folder); return !string.IsNullOrEmpty(root) && Directory.Exists(root); }
            catch { return false; }
        }).ToList();
        if (gone.Count == 0) return false;
        foreach (var g in gone) { Config.Now.WatchFolders.Remove(g); Log.Write($"vigia {g.Folder}: pasta apagada, saiu da lista"); }
        Config.Now.Save();
        return true;
    }

    /// Confere de novo (chamado pelo relógio e quando um vigia perde a pasta).
    public static void Recheck() => Application.Current?.Dispatcher.BeginInvoke(() =>
    {
        bool broken; lock (running) broken = running.Values.Any(r => r.Broken);
        if (Prune() || broken || State() != lastState) Apply();
    });

    static void Report(string src, string? res, string? err) => Application.Current?.Dispatcher.BeginInvoke(() =>
    {
        if (res != null && err != null) App.Toast.Show("Pasta monitorada", $"{Path.GetFileName(src)}: {err}", res);
        else if (res != null) App.Toast.Show("Pasta monitorada", $"{Path.GetFileName(src)} → {Path.GetFileName(res.TrimEnd('\\'))}", res);
        else App.Toast.Show("Pasta monitorada: não deu certo", $"{Path.GetFileName(src)}: {err}", error: true);
    });

    /// A varredura dos antigos terminou: anota, para não refazer a cada abertura.
    static void Scanned(string key, FolderWatcher watcher) => Application.Current?.Dispatcher.BeginInvoke(() =>
    {
        lock (running)
        {
            if (!running.TryGetValue(key, out var now) || !ReferenceEquals(now, watcher) || Config.Now.WatchScanned.Contains(key)) return;
            Config.Now.WatchScanned.Add(key);
            Config.Now.Save();
        }
    });

    /// Liga os vigias. Pasta nova (ou com configuração mudada) processa uma vez o que já está nela;
    /// as já varridas ficam em Config.WatchScanned, para não refazer a cada abertura.
    public static void Apply()
    {
        lock (running)
        {
            Prune();
            var want = new Dictionary<string, WatchFolder>();
            foreach (var w in Config.Now.WatchFolders.Where(w => w.Enabled && w.Exists)) want.TryAdd(Key(w), w);
            var rescan = new HashSet<string>();
            foreach (var (k, fw) in running.ToList())
            {
                if (want.ContainsKey(k) && !fw.Broken) continue;
                if (fw.Broken) rescan.Add(k);
                fw.Dispose();
                running.Remove(k);
            }
            bool unmarked = false;
            foreach (var (k, w) in want)
            {
                if (running.ContainsKey(k)) continue;
                try
                {
                    var fw = new FolderWatcher(w.Copy(), Report);
                    running[k] = fw;
                    if (rescan.Contains(k) || !Config.Now.WatchScanned.Contains(k))
                    {
                        // Varredura refeita (avisos perdidos): a marca antiga sai já, e só volta quando esta terminar.
                        if (Config.Now.WatchScanned.Remove(k)) unmarked = true;
                        var key = k;
                        fw.ScanExisting().ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion && t.Result) Scanned(key, fw); }, TaskScheduler.Default);
                    }
                }
                catch (Exception ex) { Log.Write($"vigia {w.Folder}: {ex.Message}"); }
            }
            // Ficam anotadas só as pastas ligadas cuja varredura já terminou (Scanned acrescenta as novas quando acabam).
            var keys = Config.Now.WatchScanned.Where(running.ContainsKey).Distinct().ToList();
            if (unmarked || keys.Count != Config.Now.WatchScanned.Count) { Config.Now.WatchScanned = keys; Config.Now.Save(); }
            lastState = State();
            timer ??= new Timer(_ => Recheck(), null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        }
    }
}

/// Janela de uma pasta monitorada (nova ou já existente): o que fazer com o que chegar nela.
sealed class WatchEdit : Window
{
    readonly WatchFolder w;
    readonly StackPanel options = new();

    public static WatchFolder? Ask(Window owner, WatchFolder folder, bool isNew)
    {
        var window = new WatchEdit(folder, isNew) { Owner = owner };
        return window.ShowDialog() == true ? window.w : null;
    }

    static readonly string[] formats = { "PDF", "JPG", "PNG", "WEBP", "AVIF", "HEIC", "MP4", "MP3", "M4A", "DOCX", "TXT", "XLSX", "CSV", "EPUB", "ZIP" };

    internal WatchEdit(WatchFolder folder, bool isNew)
    {
        w = folder.Copy();
        Title = isNew ? "Mexerica: nova pasta monitorada" : "Mexerica: pasta monitorada";
        Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Ui.Dark(this);
        var st = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };

        // Cabeçalho: a pasta.
        var name = Path.GetFileName(w.Folder.TrimEnd('\\'));
        var title = new TextBlock { Text = name.Length > 0 ? name : w.Folder, FontSize = 18, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var path = new TextBlock { Text = w.Folder, Foreground = Ui.Dim, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        Tr.Raw(title); Tr.Raw(path);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, ToolTip = w.Folder };
        names.Children.Add(title); names.Children.Add(path);
        var glyph = Ui.Icon("\uE8B7", 26); glyph.Foreground = Ui.Orange; glyph.Margin = new Thickness(0, 0, 14, 0);
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
        DockPanel.SetDock(glyph, Dock.Left);
        head.Children.Add(glyph); head.Children.Add(names);
        st.Children.Add(head);

        // O que fazer: três opções lado a lado.
        st.Children.Add(new TextBlock { Text = "O que fazer com o que chegar", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        var choices = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(-4, 0, -4, 14) };
        foreach (var (value, label, note) in new[]
        {
            ("converter", "Converter", "Muda o formato de cada arquivo."),
            ("comprimir", "Comprimir", "Diminui os arquivos grandes."),
            ("ambos", "Os dois", "Converte e depois comprime."),
        })
        {
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold });
            text.Children.Add(new TextBlock { Text = note, Foreground = Ui.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            var choice = new RadioButton { Style = (Style)Tema.Dictionary()["Option"], GroupName = "acao", Content = text, IsChecked = w.Action == value, Margin = new Thickness(4, 0, 4, 0) };
            var v = value;
            choice.Checked += (_, _) => { w.Action = v; Fill(); };
            choices.Children.Add(choice);
        }
        st.Children.Add(choices);
        st.Children.Add(options);

        var ok = Ui.Button(isNew ? "Adicionar" : "Salvar", true);
        var cancel = Ui.Button("Cancelar", false);
        ok.Click += (_, _) => DialogResult = true;
        cancel.Click += (_, _) => DialogResult = false;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
        bar.Children.Add(cancel); bar.Children.Add(ok);
        st.Children.Add(bar);
        Content = st;
        Fill();
    }

    static FrameworkElement Mb(double value, Action<double> set)
    {
        var t = Ui.Text(value.ToString("0.##"), 70);
        t.TextChanged += (_, _) =>
        {
            if (double.TryParse(t.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) && d >= 0) set(d);
        };
        var unit = new TextBlock { Text = "MB", Foreground = Ui.Dim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        Tr.Raw(unit);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(t); row.Children.Add(unit);
        return row;
    }

    /// As opções que valem para a escolha de agora.
    void Fill()
    {
        options.Children.Clear();
        var rows = new List<FrameworkElement>();
        if (w.Action != "comprimir")
        {
            var known = formats.FirstOrDefault(f => f.Equals(w.Target, StringComparison.OrdinalIgnoreCase));
            if (known != null) w.Target = known;
            var fmts = known != null ? formats : formats.Append(w.Target).ToArray();
            rows.Add(Ui.Setting("Converter para", Ui.Combo(fmts.Select(f => (f, f)), w.Target, v => w.Target = v),
                "O arquivo novo fica ao lado do que chegou. O que já está nesse formato, ou não pode virar esse formato, fica como está."));
        }
        if (w.Action != "converter")
        {
            rows.Add(Ui.Setting("Comprimir os maiores que", Mb(w.MinMb, v => w.MinMb = v),
                "Só o que passar deste tamanho é comprimido. Vale para PDF, imagem, vídeo e áudio. O comprimido fica com o nome do arquivo; o que chegou vai para a subpasta \"originais\"."));
            rows.Add(Ui.Setting("Deixar com até", Mb(w.TargetMb, v => w.TargetMb = v),
                "Tamanho máximo de cada arquivo comprimido, como o limite de um sistema de envio. Com 0, faz uma compressão média, sem tamanho certo."));
        }
        rows.Add(Ui.Setting("Incluir as subpastas", Ui.Switch(w.Subfolders, v => w.Subfolders = v)));
        if (w.Action == "converter")
            rows.Add(Ui.Setting("Guardar os originais numa subpasta \"originais\"", Ui.Switch(w.MoveOriginals, v => w.MoveOriginals = v),
                "Depois de converter, o arquivo que chegou sai da pasta e vai para a subpasta \"originais\", para a pasta ficar só com os convertidos."));
        options.Children.Add(Ui.Card(rows.ToArray()));
        options.Children.Add(new TextBlock
        {
            Text = "O que já está na pasta também é processado ao salvar.",
            Foreground = Ui.Dim, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, -4, 0, 10),
        });
    }
}
