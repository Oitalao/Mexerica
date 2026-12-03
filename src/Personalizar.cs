using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ImageMagick;

namespace Mexerica;

/// Predefinição: uma fatia a mais na roda Converter, com formato, qualidade e tamanho escolhidos pela pessoa.
sealed class Preset
{
    public string Name { get; set; } = "";        // o que aparece na fatia (curto)
    public string Group { get; set; } = "Image";  // Image, Video ou Audio
    public string Format { get; set; } = "jpg";
    public int Quality { get; set; }              // imagem: 30–100; vídeo/áudio: 0 = alta, 1 = média, 2 = leve
    public int MaxSide { get; set; }              // imagem: maior lado em px; vídeo: altura (1080, 720…); 0 = original
    public string Suffix { get; set; } = "";      // acrescentado ao nome do arquivo novo
    public bool StripMetadata { get; set; }       // imagem: tirar EXIF, GPS etc.
}

/// Fatia da pessoa na roda Ferramentas: uma ferramenta (Comprimir, Carimbar…) com os ajustes já escolhidos.
sealed class ToolPreset
{
    public string Name { get; set; } = "";   // o que aparece na fatia
    public string Group { get; set; } = "";  // tipo de arquivo (Pdf, Image…), como em WheelCustom.Group
    public string Tool { get; set; } = "";   // rótulo da ferramenta
    public Dictionary<string, string> Params { get; set; } = new();
}

/// A última operação feita, para repetir em outros arquivos sem abrir a janela de ajustes.
sealed class LastOp
{
    public string Mode { get; set; } = "";
    public string Label { get; set; } = "";
    public string Group { get; set; } = "";  // tipo de arquivo em que foi feita: "Tamanho" de imagem não é o "Tamanho" de vídeo
    public Dictionary<string, string> Params { get; set; } = new();
}

/// O que se guarda dos ajustes de uma janela: nada que seja só daqueles arquivos, e nunca senha.
static class Memory
{
    public static bool Keeps(string key) =>
        key is not ("nome" or "ordem" or "intervalos" or "arquivos" or "t" or "fatia" or "nao_perguntar") && !key.StartsWith("senha", StringComparison.OrdinalIgnoreCase) && !key.StartsWith('_');
    public static bool Secret(IEnumerable<string> keys) => keys.Any(k => k.StartsWith("senha", StringComparison.OrdinalIgnoreCase));
    /// fixedSlice: fatia guardada ou Repetir, em que os intervalos de páginas fazem parte do pedido ("tirar as páginas 1-3").
    public static Dictionary<string, string> Clean(IEnumerable<KeyValuePair<string, string>>? values, bool fixedSlice = false) =>
        (values ?? Array.Empty<KeyValuePair<string, string>>()).Where(v => v.Key != null && v.Value != null && (Keeps(v.Key) || (fixedSlice && v.Key == "intervalos"))).GroupBy(v => v.Key).ToDictionary(g => g.Key, g => g.First().Value);
    public static P ToP(Dictionary<string, string> values) { var p = new P(); foreach (var (k, v) in values) p[k] = v; return p; }

    /// Responde a janela de ajuste da ferramenta com os valores guardados, sem abri-la: passa pelo mesmo código da janela,
    /// que acerta o que ela acerta depois do "Fazer" (ex.: "Outro" tamanho vira o número digitado).
    public static P? Answer(Op tool, string[] files, Dictionary<string, string> values)
    {
        if (tool.Ask == null) return ToP(values);
        var before = Form.TestAnswer;
        Form.TestAnswer = f => { f.Validate(ToP(values)); return f.Values; };
        try { return tool.Ask(files); }
        finally { Form.TestAnswer = before; }
    }
}

/// Ordem das fatias, fatias escondidas e predefinições, por tipo de arquivo.
static class WheelCustom
{
    /// Grupo de um arquivo: o tipo embutido (Image, Video…) ou o nome do módulo que o entende.
    public static string Group(string file)
    {
        var k = Catalog.KindOf(file);
        if (k != Kind.Other) return k.ToString();
        var e = Modules.Ext(file);
        var m = Modules.All.FirstOrDefault(m => m.Inputs.Contains(e, StringComparer.OrdinalIgnoreCase));
        return m != null ? "m:" + m.Name : "Other";
    }

    public static string? CommonGroup(string[] files)
    {
        var g = files.Select(Group).Distinct().ToList();
        return g.Count == 1 ? g[0] : null;
    }

    /// Chave da ordem e do esconder: por roda e tipo de arquivo; a roda de Ações é uma só para todos os tipos.
    public static string Key(Mode mode, string group) => mode == Mode.Actions ? "Actions" : $"{mode}:{group}";

    /// Ferramentas que devolvem o arquivo inteiro de outro jeito (ver Op.Whole). Cortar, Dividir, Quadro, Extrair,
    /// Tarjar, Senha e as demais ficam de fora: o original continua sendo outra coisa.
    static readonly string[] WholeTools = { "Comprimir", "Tamanho", "Girar", "Recortar", "Fundo", "Normalizar", "Canais", "OCR", "PDF/A" };

    /// Acrescenta predefinições e aplica ordem e esconder.
    public static List<Op> Apply(Mode mode, string[] files, List<Op> ops)
    {
        var c = Config.Now;
        string? g = mode == Mode.Actions ? "" : files.Length == 0 ? null : CommonGroup(files);
        foreach (var o in ops) { o.Mode = mode; o.Group = g ?? ""; o.Whole = mode == Mode.Convert || (mode == Mode.Tools && WholeTools.Contains(o.Label)); }
        if (mode == Mode.Actions && Repeat(files) is { } again) ops.Insert(0, again);
        if (g == null) return ops;
        if (mode == Mode.Tools)
        {
            var mine = new List<Op>();
            foreach (var t in c.ToolPresets.Where(t => t.Group == g))
            {
                var tool = ops.FirstOrDefault(o => o.Label == t.Tool);
                if (tool == null || mine.Any(o => o.Label == t.Name) || ops.Any(o => o.Label == t.Name)) continue;
                var fixedValues = t.Params;
                mine.Add(new Op { Label = t.Name, Sub = t.Tool, Fixed = true, Ask = fs => Memory.Answer(tool, fs, fixedValues), One = tool.One, All = tool.All, Show = tool.Show, Mode = mode, Group = g, Whole = tool.Whole });
            }
            ops.InsertRange(0, mine);
        }
        if (mode == Mode.Convert)
        {
            // As predefinições da pessoa vêm primeiro (ficam no primeiro lado da roda), a não ser que ela mude a ordem.
            var mine = c.Presets.Where(p => p.Group == g).Select(p => { var pr = p; return new Op { Label = pr.Name, Sub = "predefinição", One = (f, _) => Presets.Run(f, pr), Mode = mode, Group = g, Whole = true }; }).ToList();
            ops.InsertRange(0, mine);
        }
        var key = Key(mode, g);
        if (c.WheelHidden.TryGetValue(key, out var hidden) && hidden.Count > 0)
            ops = ops.Where(o => !hidden.Contains(o.Label)).ToList();
        if (c.WheelOrder.TryGetValue(key, out var order) && order.Count > 0)
            ops = Sort(ops, o => o.Label, order, c);
        // Mais usadas primeiro: quem tem mais usos passa à frente; entre iguais vale a ordem que já estava.
        if (c.WheelByUse && c.WheelUse.Count > 0)
            ops = ops.Select((o, i) => (o, i)).OrderByDescending(x => x.o.Replay ? int.MaxValue : c.WheelUse.TryGetValue(UseKey(x.o), out var n) ? n : 0).ThenBy(x => x.i).Select(x => x.o).ToList();
        return ops;
    }

    public static string UseKey(Op op) => Key(op.Mode, op.Group) + "|" + op.Label;

    /// A fatia Repetir (roda Ações): a última operação, com os mesmos ajustes, quando ela vale para estes arquivos.
    static Op? Repeat(string[] files)
    {
        var last = Config.Now.RepeatSlice ? Config.Now.Last : null;
        if (last == null || files.Length == 0 || !Enum.TryParse<Mode>(last.Mode, out var mode) || mode == Mode.Actions) return null;
        // Ferramenta de mesmo nome muda de um tipo para outro (Tamanho de imagem e de vídeo): só repete no mesmo tipo,
        // e nunca o que foi feito numa seleção de tipos misturados.
        if (mode == Mode.Tools && (string.IsNullOrEmpty(last.Group) || CommonGroup(files) != last.Group)) return null;
        Op? target;
        try { target = Catalog.For(mode, files).FirstOrDefault(o => o.Label == last.Label); }
        catch { return null; }
        if (target == null || target.Ui != null) return null;
        var values = last.Params;
        return new Op
        {
            Label = "Repetir", Sub = target.Label, Replay = true, Mode = Mode.Actions, Whole = target.Whole,
            Ask = target.Fixed ? target.Ask : _ => Memory.ToP(values), One = target.One, All = target.All, Show = target.Show,
        };
    }

    /// Põe na ordem salva. O que a ordem salva não conhece fica no lugar natural: predefinição nova no começo; o resto logo
    /// depois do vizinho que vem antes dele na roda padrão (um PNG mostra JPG onde um JPG mostra PNG, não no fim da roda).
    public static List<T> Sort<T>(List<T> natural, Func<T, string> label, List<string> order, Config c)
    {
        var left = natural.ToList();
        var result = new List<T>();
        foreach (var l in order)
        {
            int i = left.FindIndex(x => label(x) == l);
            if (i >= 0) { result.Add(left[i]); left.RemoveAt(i); }
        }
        int presets = 0;
        for (int n = 0; n < natural.Count; n++)
        {
            var x = natural[n];
            if (!left.Contains(x)) continue;
            if (c.Presets.Any(p => p.Name == label(x)) || c.ToolPresets.Any(p => p.Name == label(x))) { result.Insert(presets++, x); continue; }
            int at = 0;
            for (int j = n - 1; j >= 0; j--)
            {
                int r = result.IndexOf(natural[j]);
                if (r >= 0) { at = r + 1; break; }
            }
            result.Insert(at, x);
        }
        return result;
    }

    /// Exemplos para personalizar a roda: um arquivo fictício de cada tipo e outro do mesmo tipo com extensão diferente
    /// (um JPG não mostra a fatia JPG; com os dois, a lista tem todas as fatias que o tipo pode mostrar).
    public static readonly (string name, string sample, string? other)[] Samples =
    {
        ("Imagens", "x.jpg", "x.png"), ("SVG", "x.svg", null), ("Vídeo", "x.mp4", "x.mov"), ("Áudio", "x.mp3", "x.wav"), ("PDF", "x.pdf", null),
        ("Word e documentos", "x.docx", "x.odt"), ("Planilhas", "x.xlsx", "x.ods"), ("CSV", "x.csv", "x.tsv"), ("Apresentações", "x.pptx", "x.odp"),
        ("Texto", "x.txt", null), ("Markdown", "x.md", null), ("Páginas HTML", "x.html", null), ("E-books", "x.epub", null),
        ("Legendas", "x.srt", "x.vtt"), ("Compactados", "x.zip", "x.tar"), ("Dados (JSON, YAML…)", "x.json", "x.yaml"),
        ("Fontes", "x.ttf", "x.otf"), ("Modelos 3D", "x.glb", "x.stl"), ("Mapas", "x.geojson", "x.kml"), ("CAD", "x.dxf", null), ("E-mail", "x.eml", null),
    };

    /// Todas as fatias que a roda pode mostrar para um tipo, na ordem padrão (sem a ordem nem o esconder da pessoa).
    public static List<Op> Natural(Mode mode, string sample)
    {
        var saved = Config.Now;
        try
        {
            var plain = saved.Clone(); plain.WheelOrder = new(); plain.WheelHidden = new(); plain.WheelByUse = false; plain.Last = null;
            Config.Override(plain);
            Modules.Listing = true;
            List<Op> List(params string[] names) => Catalog.For(mode, names.Select(n => Path.Combine(Path.GetTempPath(), n)).ToArray()).GroupBy(o => o.Label).Select(g => g.First()).ToList();
            var ops = List(sample);
            // Acrescenta o que só outra lista tem, logo depois da fatia que vem antes dela nessa lista.
            void Merge(List<Op> more)
            {
                for (int i = 0; i < more.Count; i++)
                {
                    if (ops.Any(o => o.Label == more[i].Label)) continue;
                    int at = 0;
                    for (int j = i - 1; j >= 0; j--)
                    {
                        int r = ops.FindIndex(o => o.Label == more[j].Label);
                        if (r >= 0) { at = r + 1; break; }
                    }
                    ops.Insert(at, more[i]);
                }
            }
            if (mode == Mode.Actions) return ops;
            var other = Samples.FirstOrDefault(s => s.sample == sample).other;
            if (other != null && Group(other) == Group(sample)) Merge(List(other));
            // Ferramentas que só aparecem com vários arquivos de uma vez (Juntar, Colagem).
            if (mode == Mode.Tools) Merge(List(sample, "y" + Path.GetExtension(sample)));
            return ops;
        }
        finally { Config.Override(saved); Modules.Listing = false; }
    }
}

/// Executa uma predefinição.
static class Presets
{
    public static Task<string?> Run(string src, Preset p) => p.Group switch
    {
        "Image" or "Svg" => Task.Run(() => (string?)Image(src, p)),
        "Video" => Video(src, p),
        "Audio" => Audio(src, p),
        _ => throw new Exception("Predefinição sem tipo"),
    };

    static string Out(string src, Preset p) => Paths.Out(src, p.Format, p.Suffix.Trim().Length > 0 ? p.Suffix.Trim() : null);

    static string Image(string src, Preset p)
    {
        using var frames = Images.LoadFrames(src, p.Format);
        foreach (var img in frames)
        {
            if (p.MaxSide > 0 && Math.Max(img.Width, img.Height) > p.MaxSide) img.Resize(new MagickGeometry((uint)p.MaxSide, (uint)p.MaxSide));
            if (p.StripMetadata) img.Strip();
            img.ResetPage();
        }
        var dst = Out(src, p);
        Images.SaveFrames(frames, dst, p.Format, p.Quality > 0 ? (uint)Math.Clamp(p.Quality, 30, 100) : null);
        return dst;
    }

    static async Task<string?> Video(string src, Preset p)
    {
        int crf = p.Quality switch { 1 => 23, 2 => 27, _ => 20 };
        var dst = Out(src, p);
        var a = new List<string> { "-i", src, "-map", "0:v:0", "-map", "0:a?", "-sn" };
        var vf = p.MaxSide > 0 ? $"scale=-2:'max(2,trunc(min({p.MaxSide},ih)/2)*2)'" : "scale=trunc(iw/2)*2:trunc(ih/2)*2";
        if (p.Format == "webm") a.AddRange(new[] { "-vf", vf, "-c:v", "libvpx-vp9", "-crf", (crf + 10).ToString(), "-b:v", "0", "-c:a", "libopus", "-b:a", "128k" });
        else a.AddRange(new[] { "-vf", vf + ",format=yuv420p", "-c:v", "libx264", "-preset", "medium", "-crf", crf.ToString(), "-c:a", "aac", "-b:a", p.Quality == 2 ? "112k" : "160k", "-movflags", "+faststart" });
        a.Add(dst);
        try { await Ff.Run(a, Ff.Duration(src)); return dst; }
        catch { Paths.TryDelete(dst); throw; }
    }

    static async Task<string?> Audio(string src, Preset p)
    {
        var dst = Out(src, p);
        var a = new List<string> { "-i", src, "-vn", "-map", "0:a:0" };
        string[] q = p.Format switch
        {
            "mp3" => new[] { "-c:a", "libmp3lame", "-q:a", p.Quality switch { 1 => "4", 2 => "6", _ => "2" } },
            "m4a" => new[] { "-c:a", "aac", "-b:a", p.Quality switch { 1 => "160k", 2 => "112k", _ => "192k" } },
            "ogg" => new[] { "-c:a", "libvorbis", "-q:a", p.Quality switch { 1 => "4", 2 => "2", _ => "6" } },
            "opus" => new[] { "-c:a", "libopus", "-b:a", p.Quality switch { 1 => "96k", 2 => "64k", _ => "128k" } },
            "flac" => new[] { "-c:a", "flac" },
            _ => new[] { "-c:a", Ff.PcmCodec(src, p.Format) },
        };
        a.AddRange(q);
        a.Add(dst);
        try { await Ff.Run(a, Ff.Duration(src), hw: false); return dst; }
        catch { Paths.TryDelete(dst); throw; }
    }
}

/// Criar ou editar uma predefinição.
sealed class PresetWindow : Window
{
    readonly Preset p;

    public static Preset? Ask(Window owner, Preset? edit)
    {
        var w = new PresetWindow(edit) { Owner = owner };
        return w.ShowDialog() == true ? w.p : null;
    }

    static readonly Dictionary<string, string[]> formats = new()
    {
        ["Image"] = new[] { "jpg", "png", "webp", "avif", "heic", "tiff", "gif" },
        ["Video"] = new[] { "mp4", "webm", "mkv", "mov" },
        ["Audio"] = new[] { "mp3", "m4a", "ogg", "opus", "flac", "wav" },
    };

    public static string Describe(Preset p)
    {
        var tipo = p.Group switch { "Video" => "vídeo", "Audio" => "áudio", _ => "imagem" };
        var q = p.Group == "Image" ? (p.Quality > 0 ? $"qualidade {p.Quality}" : "qualidade padrão") : new[] { "alta", "média", "leve" }[Math.Clamp(p.Quality, 0, 2)];
        var s = p.MaxSide > 0 ? (p.Group == "Video" ? $", até {p.MaxSide}p" : $", até {p.MaxSide} px") : "";
        return $"{tipo} → {p.Format.ToUpperInvariant()}, {q}{s}{(p.StripMetadata ? ", sem metadados" : "")}";
    }

    internal PresetWindow(Preset? edit)
    {
        p = edit == null ? new Preset { Name = "Site", Group = "Image", Format = "jpg", Quality = 80, MaxSide = 1600, StripMetadata = true }
                         : new Preset { Name = edit.Name, Group = edit.Group, Format = edit.Format, Quality = edit.Quality, MaxSide = edit.MaxSide, Suffix = edit.Suffix, StripMetadata = edit.StripMetadata };
        Title = edit == null ? "Nova predefinição" : "Editar predefinição";
        Width = 470; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Ui.Dark(this);
        var st = new StackPanel { Margin = new Thickness(24, 20, 24, 18) };
        st.Children.Add(new TextBlock { Text = edit == null ? "Nova predefinição" : "Editar predefinição", FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ui.Orange });
        st.Children.Add(new TextBlock { Text = "Uma fatia a mais na roda Converter, já com estes ajustes.", Foreground = Ui.Dim, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 14) });
        var name = Ui.Text(p.Name, 170);
        name.MaxLength = 14;
        st.Children.Add(Ui.Row("Nome na roda", name, "É o que aparece escrito na fatia. Até 14 letras, para caber."));
        var fmtHost = new ContentControl();
        var qHost = new ContentControl();
        var sizeHost = new ContentControl();
        void Rebuild()
        {
            var fs = formats[p.Group];
            if (!fs.Contains(p.Format)) p.Format = fs[0];
            fmtHost.Content = Ui.Combo(fs.Select(f => (f, f.ToUpperInvariant())), p.Format, v => p.Format = v);
            qHost.Content = p.Group == "Image"
                ? Ui.Combo(new[] { ("0", "Padrão do Mexerica"), ("95", "Muito alta"), ("90", "Alta"), ("80", "Média"), ("70", "Leve"), ("55", "Bem leve") }, p.Quality.ToString(), v => p.Quality = int.Parse(v))
                : Ui.Combo(new[] { ("0", "Alta"), ("1", "Média"), ("2", "Arquivo menor") }, Math.Clamp(p.Quality, 0, 2).ToString(), v => p.Quality = int.Parse(v));
            sizeHost.Content = p.Group == "Video"
                ? Ui.Combo(new[] { ("0", "Original"), ("2160", "4K (2160p)"), ("1080", "1080p"), ("720", "720p"), ("480", "480p") }, p.MaxSide.ToString(), v => p.MaxSide = int.Parse(v))
                : p.Group == "Image"
                    ? Ui.Combo(new[] { ("0", "Original"), ("3840", "3840 px"), ("2560", "2560 px"), ("1920", "1920 px"), ("1600", "1600 px"), ("1280", "1280 px"), ("1080", "1080 px"), ("800", "800 px"), ("512", "512 px") }, p.MaxSide.ToString(), v => p.MaxSide = int.Parse(v))
                    : new TextBlock { Text = "—", Foreground = Ui.Dim };
        }
        st.Children.Add(Ui.Row("Tipo de arquivo", Ui.Combo(new[] { ("Image", "Imagens"), ("Video", "Vídeo"), ("Audio", "Áudio") }, p.Group, v => { p.Group = v; p.MaxSide = 0; if (v != "Image") p.Quality = 0; Rebuild(); })));
        st.Children.Add(Ui.Row("Formato", fmtHost));
        st.Children.Add(Ui.Row("Qualidade", qHost));
        st.Children.Add(Ui.Row("Tamanho máximo", sizeHost, "Imagem ou vídeo maior que isto é reduzido, mantendo a proporção; o que já é menor fica do tamanho que está. Em imagem, a medida é a do lado maior; em vídeo, a altura."));
        var suffix = Ui.Text(p.Suffix, 170);
        st.Children.Add(Ui.Row("Acrescentar ao nome", suffix, "Texto posto no fim do nome do arquivo novo, para diferenciar do original. Ex.: com \"site\", foto.png vira foto (site).jpg. Vazio, fica só o nome original."));
        st.Children.Add(Ui.Check("Tirar metadados (local, câmera, data) das imagens", p.StripMetadata, v => p.StripMetadata = v));
        Rebuild();
        var ok = Ui.Button("Salvar", true);
        ok.Click += (_, _) =>
        {
            p.Name = name.Text.Trim(); p.Suffix = suffix.Text.Trim();
            if (p.Name.Length == 0) { Tr.Box(this, "Dê um nome curto à predefinição.", "Mexerica"); return; }
            // Nome igual ao de outra fatia confunde a roda e o menu do botão direito ("PNG" que faz JPG).
            var sample = p.Group switch { "Video" => "x.mp4", "Audio" => "x.mp3", _ => "x.jpg" };
            var taken = WheelCustom.Natural(Mode.Convert, sample).Select(o => o.Label).Where(l => edit == null || l != edit.Name);
            if (taken.Any(l => string.Equals(l, p.Name, StringComparison.OrdinalIgnoreCase))) { Tr.Box(this, "Já existe uma fatia com esse nome. Use outro.", "Mexerica"); return; }
            DialogResult = true;
        };
        var cancel = Ui.Button("Cancelar", false);
        cancel.Click += (_, _) => DialogResult = false;
        var bar = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        bar.Children.Add(cancel); bar.Children.Add(ok);
        st.Children.Add(bar);
        Content = st;
    }
}
