using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Mexerica;

static class Paths
{
    public static readonly string Data = Environment.GetEnvironmentVariable("MEXERICA_TESTE_DADOS") is { Length: > 0 } testData
        ? Path.GetFullPath(testData)
        : !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MEXERICA_TESTE_UI"))
            ? Path.Combine(AppContext.BaseDirectory, "capturas", "dados")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mexerica");

    /// Caminho de saída ao lado do original, sem sobrescrever nada.
    public static string Out(string src, string ext, string? suffix = null, string? name = null)
    {
        var dir = Dir(src, ext);
        var b = Path.GetFileNameWithoutExtension(src.TrimEnd('\\'));
        if (b.EndsWith(".tar", StringComparison.OrdinalIgnoreCase)) b = b[..^4];
        if (suffix != null) b += $" ({SafeName(suffix)})";
        if (CleanName(name) is { } n) b = n;
        lock (reserved)
        {
            var p = Reserve(i => Path.Combine(dir, i == 0 ? $"{b}.{ext}" : $"{b} ({i}).{ext}"));
            Job.Current?.Companions.Enqueue(p);
            return p;
        }
    }

    /// Escolhe o primeiro nome livre e o reserva, tudo de uma vez só diante das outras cópias do Mexerica
    /// (consultar e anotar em momentos separados deixaria duas cópias escolherem o mesmo nome).
    static string Reserve(Func<int, string> candidate)
    {
        string? chosen = null;
        string Pick(HashSet<string> others)
        {
            var p = candidate(0);
            for (int i = 1; Taken(p) || others.Contains(p); i++) p = candidate(i);
            return chosen = p;
        }
        Shared(null, pick: Pick);
        chosen ??= Pick(new());
        reserved.Add(chosen);
        return chosen;
    }

    /// Nome digitado pela pessoa, sem caracteres que o Windows recusa e sem a extensão (se ela digitou). Null se vazio.
    public static string? CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var n = SafeName(name);
        var e = Path.GetExtension(n);
        if (e.Length is > 1 and <= 5 && e.Skip(1).All(char.IsLetterOrDigit)) n = Path.GetFileNameWithoutExtension(n);
        return n.Length == 0 ? null : n;
    }

    internal static string SafeName(string name)
    {
        var n = string.Concat(name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c))).TrimEnd(' ', '.');
        var device = n.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            || (device.Length == 4 && (device.StartsWith("COM") || device.StartsWith("LPT")) && "123456789¹²³".Contains(device[3]))) n = "_" + n;
        return n;
    }

    // Nomes já entregues a trabalhos em andamento: com vários arquivos ao mesmo tempo,
    // dois deles não podem escolher o mesmo nome antes de o primeiro gravar.
    static readonly HashSet<string> reserved = new(StringComparer.OrdinalIgnoreCase);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> sources = new(StringComparer.OrdinalIgnoreCase);
    internal static void RedirectSource(string temporary, string original) => sources[temporary] = original;
    static bool Taken(string p) => File.Exists(p) || Directory.Exists(p) || reserved.Contains(p);

    /// Esquece os nomes reservados (quando nenhum trabalho está rodando).
    public static void ReleaseNames() { lock (reserved) { reserved.Clear(); Shared(null, forget: true); } }

    // Duas cópias do Mexerica ao mesmo tempo (duas chamadas da linha de comando, ou ela e a roda) não enxergam
    // a reserva em memória uma da outra: os nomes em uso ficam também num arquivo, uma linha "processo<TAB>caminho".
    static bool sharedMine;

    /// Devolve os nomes reservados por outras cópias vivas. Com add, anota mais um nome desta; com forget, tira os desta.
    static HashSet<string> Shared(string? add, bool forget = false, Func<HashSet<string>, string>? pick = null)
    {
        var others = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (forget && !sharedMine) return others;
        try
        {
            var list = Path.Combine(Data, "nomes-em-uso.txt");
            if (add == null && !forget && pick == null && !File.Exists(list)) return others;
            using var mutex = new Mutex(false, @"Local\Mexerica.Nomes");
            bool held;
            try { held = mutex.WaitOne(2000); } catch (AbandonedMutexException) { held = true; }
            if (!held) return others;
            try
            {
                int me = Environment.ProcessId;
                var alive = new Dictionary<int, bool>();
                var keep = new List<string>();
                if (File.Exists(list))
                    foreach (var line in File.ReadAllLines(list))
                    {
                        var parts = line.Split('\t', 2);
                        if (parts.Length != 2 || !int.TryParse(parts[0], out var pid)) continue;
                        if (pid == me) { if (!forget) keep.Add(line); continue; }
                        if (!alive.TryGetValue(pid, out var lives))
                        {
                            try { using var other = Process.GetProcessById(pid); lives = !other.HasExited && other.ProcessName.Equals("Mexerica", StringComparison.OrdinalIgnoreCase); }
                            catch { lives = false; }
                            alive[pid] = lives;
                        }
                        if (lives) { keep.Add(line); others.Add(parts[1]); }
                    }
                if (pick != null) add = pick(others);
                if (add != null) { keep.Add(me + "\t" + add); sharedMine = true; }
                if (forget) sharedMine = false;
                if (add != null || forget || keep.Count != (File.Exists(list) ? File.ReadAllLines(list).Length : 0))
                {
                    if (keep.Count == 0) File.Delete(list);
                    else { Directory.CreateDirectory(Data); File.WriteAllLines(list, keep); }
                }
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception ex) { Log.Write("nomes em uso: " + ex.Message); }
        return others;
    }

    static int users;
    /// Um trabalho começou (janela, menu ou pasta monitorada).
    public static void Enter() { lock (reserved) users++; }
    /// Um trabalho acabou; o último a sair libera os nomes reservados.
    public static void Leave() { lock (reserved) if (--users <= 0) { users = 0; reserved.Clear(); Shared(null, forget: true); } }

    /// ext: o tipo do que vai dentro da pasta, para ela seguir a pasta própria desse tipo.
    public static string OutDir(string src, string? suffix = null, string? ext = null)
    {
        var dir = Dir(src, ext);
        var b = Path.GetFileNameWithoutExtension(src.TrimEnd('\\'));
        if (b.EndsWith(".tar", StringComparison.OrdinalIgnoreCase)) b = b[..^4];
        if (suffix != null) b += $" ({SafeName(suffix)})";
        lock (reserved)
        {
            var p = Reserve(i => Path.Combine(dir, i == 0 ? b : $"{b} ({i})"));
            Job.Current?.Companions.Enqueue(p);
            return p;
        }
    }

    /// Tipos que podem ter pasta própria para os arquivos novos, pela extensão do arquivo novo.
    internal static string TypeKey(string ext) => Catalog.KindOf("x." + ext.TrimStart('.')) switch
    {
        Kind.Image or Kind.Svg => "Image", Kind.Video => "Video", Kind.Audio => "Audio", Kind.Pdf => "Pdf",
        Kind.Doc or Kind.Sheet or Kind.Slides or Kind.Csv or Kind.Text or Kind.Markdown or Kind.Html or Kind.Epub => "Doc",
        _ => "",
    };

    /// A pasta escolhida para arquivos novos com essa extensão (a do tipo, ou a geral); vazio = ao lado do original.
    internal static string ChosenDir(string? ext)
    {
        var c = Config.Now;
        if (ext != null && c.OutputDirs.TryGetValue(TypeKey(ext), out var own) && own.Length > 0 && Directory.Exists(own) && Writable(own)) return own;
        return c.OutputDir.Length > 0 && Directory.Exists(c.OutputDir) && Writable(c.OutputDir) ? c.OutputDir : "";
    }

    /// Pasta de saída: a escolhida nas configurações (a do tipo do arquivo novo, ou a geral) ou a do original.
    static string Dir(string src, string? ext = null)
    {
        if (sources.TryGetValue(src, out var original)) src = original;
        if (ChosenDir(ext) is { Length: > 0 } chosen) return chosen;
        var o = Config.Now.OutputDir;
        if (o.Length > 0 && Directory.Exists(o) && Writable(o)) return o;
        var d = Path.GetDirectoryName(src.TrimEnd('\\'))!;
        // Arquivo que veio de pasta temporária (imagem arrastada do navegador, anexo aberto do e-mail):
        // o resultado vai para Downloads, onde a pessoa acha e de onde o Windows não apaga sozinho.
        if (InTemp(d)) { var t = Downloads(); Directory.CreateDirectory(t); return t; }
        if (Writable(d)) return d;
        // Pasta só de leitura (CD, compartilhamento, Arquivos de Programas): vai para Downloads.
        var dl = Downloads();
        Directory.CreateDirectory(dl);
        return dl;
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SHGetKnownFolderPath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out string path);

    /// Pasta Downloads de verdade (pode ter sido mudada de lugar pela pessoa).
    static bool InTemp(string dir)
    {
        try
        {
            var full = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            foreach (var t in new[] { Path.GetTempPath(), Environment.GetEnvironmentVariable("TEMP"), Environment.GetEnvironmentVariable("TMP"),
                         Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp") })
            {
                if (string.IsNullOrEmpty(t)) continue;
                var root = Path.GetFullPath(t).TrimEnd('\\') + "\\";
                // As pastas de trabalho do próprio Mexerica (mexerica-…) ficam de fora: são passos intermediários.
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    return !full[root.Length..].StartsWith("mexerica", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch { }
        return false;
    }

    public static string Downloads()
    {
        if (Environment.GetEnvironmentVariable("MEXERICA_TESTE_DADOS") is { Length: > 0 } isolated)
            return Path.Combine(Path.GetFullPath(isolated), "Downloads");
        try { if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0 && Directory.Exists(p)) return p; } catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    static readonly Dictionary<string, (bool ok, DateTime when)> writable = new(StringComparer.OrdinalIgnoreCase);

    static bool Writable(string dir)
    {
        lock (writable)
            if (writable.TryGetValue(dir, out var w) && DateTime.Now - w.when < TimeSpan.FromMinutes(2)) return w.ok;
        bool ok;
        try
        {
            var probe = Path.Combine(dir, ".mexerica-" + Guid.NewGuid().ToString("N")[..8]);
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            ok = true;
        }
        catch { ok = false; }
        lock (writable) writable[dir] = (ok, DateTime.Now);
        return ok;
    }

    public static string Temp()
    {
        var d = Path.Combine(Path.GetTempPath(), "mexerica-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(d);
        return d;
    }

    public static void TryDelete(string p)
    {
        try { if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p); } catch { }
        foreach (var key in sources.Keys.Where(k => k.Equals(p, StringComparison.OrdinalIgnoreCase) || k.StartsWith(p.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
            sources.TryRemove(key, out _);
    }

    public static string? FindTool(string exe)
    {
        var local = Path.Combine(AppContext.BaseDirectory, "tools", exe);
        if (File.Exists(local)) return local;
        exe = Path.GetFileName(exe);
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try { var p = Path.Combine(d.Trim(), exe); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }
}

static class Log
{
    static readonly object gate = new();
    public static void Write(string msg)
    {
        try
        {
            lock (gate)
            {
                Directory.CreateDirectory(Paths.Data);
                var f = Path.Combine(Paths.Data, "log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 1_000_000) File.Delete(f);
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}\r\n");
            }
        }
        catch { }
    }
}

static class Proc
{
    /// Roda um programa sem janela e devolve a saída de erro; falha com as últimas linhas do erro.
    /// Respeita o cancelamento do trabalho atual (mata o processo) e repassa cada linha da saída padrão.
    public static async Task<string> Run(string exe, IEnumerable<string> args, int timeoutSec = 7200, string? cwd = null, Action<string>? onOut = null)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        if (cwd != null) psi.WorkingDirectory = cwd;
        foreach (var a in args) psi.ArgumentList.Add(a);
        var token = Job.Token;
        token.ThrowIfCancellationRequested();
        using var p = Process.Start(psi) ?? throw new Exception($"Não consegui abrir {Path.GetFileName(exe)}");
        var err = p.StandardError.ReadToEndAsync();
        var outp = Task.Run(async () =>
        {
            var sb = new System.Text.StringBuilder();
            string? line;
            while ((line = await p.StandardOutput.ReadLineAsync()) != null)
            {
                if (sb.Length < 4_000_000) sb.AppendLine(line);
                try { onOut?.Invoke(line); } catch { }
            }
            return sb.ToString();
        });
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSec));
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { }
            if (token.IsCancellationRequested) throw new OperationCanceledException(token);
            throw new Exception("Demorou demais e foi interrompido");
        }
        var e = await err; await outp;
        if (p.ExitCode != 0)
        {
            var lines = e.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).TakeLast(3);
            Log.Write($"{Path.GetFileName(exe)} saiu com {p.ExitCode}: {e}");
            var msg = string.Join(" ", lines);
            throw new Exception(msg.Length > 0 ? msg : $"{Path.GetFileName(exe)} falhou (código {p.ExitCode})");
        }
        return e;
    }

    /// Versão curta e síncrona que devolve a saída padrão (consultas rápidas: ffprobe, exiftool).
    public static string RunOutput(string exe, IEnumerable<string> args, int timeoutSec = 60)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new Exception($"Não consegui abrir {Path.GetFileName(exe)}");
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutSec * 1000)) { try { p.Kill(true); } catch { } throw new Exception("Demorou demais"); }
        return o.Result;
    }

    /// Roda e devolve só o código de saída, sem falhar quando ele não é zero (consultas do tipo "isto tem senha?").
    public static int Code(string exe, IEnumerable<string> args, int timeoutSec = 60)
    {
        var psi = new ProcessStartInfo(exe)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new Exception($"Não consegui abrir {Path.GetFileName(exe)}");
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutSec * 1000)) { try { p.Kill(true); } catch { } return -1; }
        _ = o.Result; _ = e.Result;
        return p.ExitCode;
    }
}
