using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Mexerica;

/// O programa do Office está aberto pela pessoa e não aceita uma segunda cópia (PowerPoint).
sealed class OfficeBusyException : Exception { public OfficeBusyException(string m) : base(m) { } }

/// Documentos, planilhas e apresentações convertidos pelo Microsoft Office da própria pessoa, quando há:
/// a paginação sai igual à dela. Sem ele, ou se ele falhar, o LibreOffice converte.
/// Cada programa roda invisível, numa thread própria, serve o lote inteiro e fecha quando fica parado.
/// Nunca mexe no que a pessoa está usando: se não vier uma cópia nova, desiste.
sealed class MsOffice
{
    const string Key = "mexerica"; // senha de propósito errada: documento protegido dá erro em vez de abrir a caixa que pergunta

    static readonly MsOffice word = new("Word", "Word.Application", "WINWORD",
        new[] { "docx", "doc", "docm", "dotx", "dotm", "dot", "rtf" }, new[] { "pdf", "docx", "rtf", "odt" },
        a => a.Documents,
        a => { a.DisplayAlerts = 0; a.AutomationSecurity = 3; },
        a => { a.DisplayAlerts = -1; a.AutomationSecurity = 1; a.Visible = true; a.UserControl = true; },
        a => a.Quit(0), WordSave);

    static readonly MsOffice excel = new("Excel", "Excel.Application", "EXCEL",
        new[] { "xlsx", "xls", "xlsm", "xlsb", "xltx", "xltm", "xlt" }, new[] { "pdf", "xlsx", "ods" },
        a => a.Workbooks,
        a => { a.DisplayAlerts = false; a.AutomationSecurity = 3; a.EnableEvents = false; },
        a => { a.DisplayAlerts = true; a.AutomationSecurity = 1; a.EnableEvents = true; a.Visible = true; a.UserControl = true; },
        a => a.Quit(), ExcelSave);

    static readonly MsOffice powerPoint = new("PowerPoint", "PowerPoint.Application", "POWERPNT",
        new[] { "pptx", "ppt", "pptm", "ppsx", "pps", "ppsm", "potx", "potm", "pot" }, new[] { "pdf", "pptx", "odp" },
        a => a.Presentations,
        a => { a.DisplayAlerts = 1; a.AutomationSecurity = 3; },
        a => { a.DisplayAlerts = 2; a.AutomationSecurity = 1; },
        a => a.Quit(), PowerPointSave) { single = true };

    public static readonly MsOffice[] All = { word, excel, powerPoint };

    static string Engine => Config.Now.OfficeEngine;
    static string Ext(string f) => Path.GetExtension(f).TrimStart('.').ToLowerInvariant();
    static MsOffice? For(string src, string ext) => All.FirstOrDefault(o => o.inputs.Contains(Ext(src)) && o.outputs.Contains(ext) && Ext(src) != ext);

    /// Este Office converte este arquivo para este formato (está instalado e a pessoa não escolheu o LibreOffice).
    public static bool Takes(string src, string ext) => Engine != "libreoffice" && For(src, ext)?.Installed == true;
    /// A pessoa pediu o Office e só ele: o erro aparece em vez de cair no LibreOffice.
    public static bool Only => Engine == "office";
    /// Pediram só o Office e o programa certo não está instalado.
    public static string? Missing(string src, string ext) => Only && For(src, ext) is { Installed: false } o ? o.Name : null;
    public static Task Convert(string src, string ext, string dst) => For(src, ext)!.Run(src, ext, dst);

    public readonly string Name;
    /// Teste: MEXERICA_SEM_OFFICE=1 faz o Mexerica agir como se o Office não estivesse instalado.
    public readonly bool Installed;
    readonly string progId, process;
    readonly HashSet<string> inputs, outputs;
    readonly Func<dynamic, object> files; // Documents, Workbooks, Presentations
    readonly Action<dynamic> quiet, handOver, quit;
    readonly Action<dynamic, string, string, string> save;
    bool single; // uma cópia só por pessoa: se já está aberto, não dá para ter a nossa

    MsOffice(string name, string progId, string process, string[] inputs, string[] outputs, Func<dynamic, object> files,
        Action<dynamic> quiet, Action<dynamic> handOver, Action<dynamic> quit, Action<dynamic, string, string, string> save)
    {
        Name = name; this.progId = progId; this.process = process;
        this.inputs = inputs.ToHashSet(); this.outputs = outputs.ToHashSet();
        this.files = files; this.quiet = quiet; this.handOver = handOver; this.quit = quit; this.save = save;
        Installed = Environment.GetEnvironmentVariable("MEXERICA_SEM_OFFICE") != "1" && Type.GetTypeFromProgID(progId) != null;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Close();
    }

    // ---------- fila ----------

    const int Idle = 15000;       // fecha depois deste tempo sem trabalho
    const int Stalled = 45000;    // sem usar processador por este tempo: travou (caixa de diálogo escondida, por exemplo)
    const int Limit = 900000;     // nem trabalhando passa disto

    sealed class Work
    {
        public string Src = "", Ext = "", Dst = "";
        public int State; // 0 na fila, 1 rodando, 2 abandonado
        public readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    readonly object gate = new();
    readonly Queue<Work> queue = new();
    Thread? thread;
    bool closing;
    volatile HashSet<int>? starting; // as cópias que existiam antes de pedirmos a nossa
    volatile int pid;                // só preenchido quando dá para saber qual processo é o nosso

    /// Fecha os programas invisíveis antes de o Mexerica sair (a linha de comando chama ao terminar).
    public static void Shutdown() => System.Threading.Tasks.Parallel.ForEach(All, o => o.Close());

    void Close()
    {
        Thread? t;
        lock (gate) { closing = true; t = thread; Monitor.PulseAll(gate); }
        if (t != null && !t.Join(12000)) Kill();
    }

    async Task Run(string src, string ext, string dst)
    {
        var token = Job.Token;
        token.ThrowIfCancellationRequested();
        if (Encrypted(src)) throw new WrongPasswordException();
        var tmp = Paths.Temp();
        try
        {
            // Copia só o conteúdo: não disputa o arquivo com quem está com ele aberto, e o original nunca é tocado.
            // O nome fica, porque cabeçalhos e rodapés podem mostrá-lo (na subpasta, para não chocar com a saída).
            var dir = Directory.CreateDirectory(Path.Combine(tmp, "e")).FullName;
            var name = Path.GetFileName(src);
            if (dir.Length + name.Length > 200) name = "documento" + Path.GetExtension(src);
            var w = new Work { Src = Path.Combine(dir, name), Ext = ext, Dst = Path.Combine(tmp, "saida." + ext) };
            using (var i = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var o = File.Create(w.Src)) await i.CopyToAsync(o, token);
            lock (gate)
            {
                if (closing) throw new OperationCanceledException();
                queue.Enqueue(w);
                if (thread == null)
                {
                    thread = new Thread(Loop) { IsBackground = true, Name = Name };
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                }
                Monitor.PulseAll(gate);
            }
            // Os limites contam da vez deste documento, não do tempo na fila.
            long started = 0, lastBusy = 0;
            var lastCpu = TimeSpan.Zero;
            while (!w.Done.Task.IsCompleted)
            {
                await Task.WhenAny(w.Done.Task, Task.Delay(100));
                if (w.Done.Task.IsCompleted) break;
                bool late = false;
                if (Volatile.Read(ref w.State) == 1)
                {
                    long now = Environment.TickCount64;
                    if (started == 0) started = lastBusy = now;
                    var cpu = Cpu();
                    if (Math.Abs((cpu - lastCpu).TotalMilliseconds) > 100) { lastCpu = cpu; lastBusy = now; }
                    late = now - lastBusy > Stalled || now - started > Limit;
                }
                if (!late && !token.IsCancellationRequested) continue;
                if (Interlocked.Exchange(ref w.State, 2) == 1) Kill();
                token.ThrowIfCancellationRequested();
                throw new Exception("Demorou demais e foi interrompido");
            }
            await w.Done.Task;
            if (!File.Exists(w.Dst) || new FileInfo(w.Dst).Length == 0) throw new Exception(Failed);
            File.Move(w.Dst, dst);
        }
        finally { Paths.TryDelete(tmp); }
    }

    const string Failed = "O Microsoft Office não conseguiu converter esse arquivo";

    /// Um arquivo do Office novo (zip) que na verdade é um pacote OLE está cifrado com senha.
    static bool Encrypted(string src)
    {
        var e = Ext(src);
        if (e.Length != 4 || e[^1] is not ('x' or 'm' or 'b')) return false;
        try
        {
            using var f = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[8];
            if (f.Read(head, 0, 8) < 8 || BitConverter.ToUInt64(head, 0) != 0xE11AB1A1E011CFD0) return false;
            // Um .doc renomeado para .docx também é OLE: só é cifrado se trouxer o fluxo EncryptedPackage.
            f.Position = 0;
            using var m = new MemoryStream(); f.CopyTo(m);
            return m.GetBuffer().AsSpan(0, (int)m.Length).IndexOf(System.Text.Encoding.Unicode.GetBytes("EncryptedPackage")) >= 0;
        }
        catch (IOException) { return false; }
    }

    // ---------- processo ----------

    HashSet<int> Running() => Process.GetProcessesByName(process).Select(p => { using (p) return p.Id; }).ToHashSet();

    /// O processo que é comprovadamente nosso (0 = não dá para saber).
    int Mine()
    {
        int id = pid;
        // Ainda nascendo: é nosso se for o único novo desde então.
        if (id == 0 && starting is { } old && Running().Except(old).ToList() is { Count: 1 } one) id = one[0];
        return id;
    }

    TimeSpan Cpu()
    {
        int id = Mine();
        if (id == 0) return TimeSpan.Zero;
        try { using var p = Process.GetProcessById(id); return p.TotalProcessorTime; } catch { return TimeSpan.Zero; }
    }

    void Kill()
    {
        int id = Mine();
        if (id == 0) return;
        try
        {
            using var p = Process.GetProcessById(id);
            // Com janela na tela, alguém abriu um documento nessa cópia: não se fecha o trabalho de ninguém.
            if (p.ProcessName.Equals(process, StringComparison.OrdinalIgnoreCase) && p.MainWindowHandle == IntPtr.Zero)
            { p.Kill(); p.WaitForExit(5000); } // solta os arquivos antes da limpeza
        }
        catch { }
    }

    void Loop()
    {
        object? app = null;
        while (true)
        {
            Work? w = null;
            lock (gate)
            {
                long until = Environment.TickCount64 + Idle;
                while (queue.Count == 0 && !closing)
                {
                    long left = until - Environment.TickCount64;
                    if (left <= 0) break;
                    Monitor.Wait(gate, (int)left);
                }
                if (closing) while (queue.TryDequeue(out var x)) x.Done.TrySetCanceled();
                else queue.TryDequeue(out w);
            }
            if (w == null)
            {
                Quit(ref app);
                lock (gate)
                {
                    if (queue.Count > 0 && !closing) continue; // chegou trabalho enquanto fechava
                    thread = null;
                    return;
                }
            }
            if (Interlocked.CompareExchange(ref w.State, 1, 0) != 0) continue;
            try
            {
                if (app != null && !Empty(app)) Quit(ref app);
                app ??= Start();
                save(app, w.Src, w.Ext, w.Dst);
                w.Done.TrySetResult();
            }
            catch (Exception ex)
            {
                Quit(ref app); // depois de um erro, a próxima conversão começa com uma cópia limpa
                w.Done.TrySetException(ex is OfficeBusyException ? ex : WrongKey(ex) ? new WrongPasswordException() : new Exception(Failed, ex));
            }
        }
    }

    static bool WrongKey(Exception ex) => (ex.HResult & 0xFFFF) == 5408 // Word
        || ex.Message.Contains("senha", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase);

    /// Ninguém abriu nada nesta cópia.
    [MethodImpl(MethodImplOptions.NoInlining)]
    bool Empty(dynamic app)
    {
        object? list = null;
        try { list = files(app); return !System.Convert.ToBoolean(app.Visible) && (int)((dynamic)list).Count == 0; }
        catch { return false; }
        finally { Free(list); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    object Start()
    {
        var before = Running();
        if (single && before.Count > 0) throw new OfficeBusyException($"O {Name} está aberto");
        starting = before;
        object? app = null;
        try
        {
            app = Activator.CreateInstance(Type.GetTypeFromProgID(progId)!)!;
            var born = Running(); born.ExceptWith(before);
            // Não é uma cópia nova: solta sem fechar nem mudar nada.
            if (born.Count == 0 || !Empty(app)) throw new OfficeBusyException($"O {Name} está aberto");
            pid = born.Count == 1 ? born.First() : 0; // duas nasceram juntas: não dá para saber qual é a nossa, então nunca mata
            quiet(app);
            return app;
        }
        catch (Exception ex)
        {
            if (app != null && ex is not OfficeBusyException) Quit(ref app);
            else Free(app);
            pid = 0;
            throw;
        }
        finally { starting = null; }
    }

    /// Todo objeto do Office tem de ser solto na hora: um só que sobre mantém o programa aberto para sempre.
    static void Free(object? o)
    {
        try { if (o != null && Marshal.IsComObject(o)) Marshal.FinalReleaseComObject(o); } catch { }
    }

    void Quit(ref object? app)
    {
        if (app == null) return;
        bool mine = Leave(app);
        Free(app);
        app = null;
        int id = pid;
        // Só termina quando o processo sumir (o PowerPoint não abre outra cópia antes disso). Se ele teimar, encerra.
        if (mine && id != 0)
        {
            try { using var p = Process.GetProcessById(id); if (!p.WaitForExit(5000)) Kill(); } catch { }
        }
        pid = 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    bool Leave(object app)
    {
        try
        {
            // Se a pessoa abriu um documento e o Windows o pôs nesta cópia, a cópia passa a ser dela.
            if (Empty(app)) { quit(app); return true; }
            handOver(app);
        }
        catch { }
        return false;
    }

    // ---------- gravação ----------

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void WordSave(dynamic app, string src, string ext, string dst)
    {
        dynamic list = app.Documents; object? open = null;
        try
        {
            dynamic doc = open = list.Open(FileName: src, ConfirmConversions: false, ReadOnly: true, AddToRecentFiles: false,
                PasswordDocument: Key, WritePasswordDocument: Key, Visible: false, OpenAndRepair: false, NoEncodingDialog: true);
            doc.SaveAs2(FileName: dst, FileFormat: ext switch { "docx" => 16, "rtf" => 6, "odt" => 23, _ => 17 }, AddToRecentFiles: false);
        }
        finally { if (open != null) try { ((dynamic)open).Close(0); } catch { } Free(open); Free(list); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void ExcelSave(dynamic app, string src, string ext, string dst)
    {
        dynamic list = app.Workbooks; object? open = null;
        try
        {
            dynamic book = open = list.Open(Filename: src, UpdateLinks: 0, ReadOnly: true, Password: Key, WriteResPassword: Key,
                IgnoreReadOnlyRecommended: true, Editable: true, AddToMru: false);
            if (ext == "pdf") book.ExportAsFixedFormat(Type: 0, Filename: dst, IgnorePrintAreas: false, OpenAfterPublish: false);
            else
            {
                book.CheckCompatibility = false;
                book.SaveAs(Filename: dst, FileFormat: ext == "ods" ? 60 : 51, AddToMru: false);
            }
        }
        finally { if (open != null) try { ((dynamic)open).Close(false); } catch { } Free(open); Free(list); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void PowerPointSave(dynamic app, string src, string ext, string dst)
    {
        // Só os formatos antigos precisam da senha no caminho; nos novos a cifra já foi vista antes de abrir.
        bool old = Ext(src) is "ppt" or "pps" or "pot";
        dynamic list = app.Presentations; object? open = null;
        try
        {
            dynamic deck = open = list.Open(old ? src + "::" + Key + "::" + Key : src, -1, 0, 0);
            deck.SaveAs(dst, ext switch { "pptx" => 24, "odp" => 35, _ => 32 });
            deck.Saved = -1;
        }
        finally { if (open != null) try { ((dynamic)open).Close(); } catch { } Free(open); Free(list); }
    }
}
