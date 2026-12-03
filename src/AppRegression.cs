using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Mexerica;

/// Regressões do esqueleto: nunca abre janelas nem usa as preferências instaladas.
static class AppRegression
{
    public static int Run(string report)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MEXERICA_TESTE_DADOS")))
            throw new InvalidOperationException("Defina MEXERICA_TESTE_DADOS para isolar os testes.");
        var lines = new List<string>();
        void Test(string name, Action test)
        {
            try { test(); lines.Add("OK " + name); }
            catch (Exception ex) { lines.Add("ERRO " + name + ": " + (ex.InnerException ?? ex).Message); }
            File.WriteAllLines(report, lines);
        }
        var saved = new Config { UseGpu = false };
        Config.Override(saved);
        Directory.CreateDirectory(Paths.Data);
        Test("configuração com valores nulos", () =>
        {
            File.WriteAllText(Path.Combine(Paths.Data, "config.json"), "{\"OutputDir\":null,\"Language\":null,\"Presets\":[null],\"WatchFolders\":null,\"WheelOrder\":{\"Convert:Image\":null},\"WheelHidden\":null}");
            var loaded = (Config)Call(typeof(Config), null, "Load")!;
            Config.Override(loaded);
            _ = new SettingsWindow();
            _ = Catalog.For(Mode.Convert, new[] { "x.jpg" });
        });
        Config.Override(saved);
        Test("histórico danificado não impede janela", () =>
        {
            File.WriteAllText(Path.Combine(Paths.Data, "recentes.json"), "[null,{\"Inputs\":null,\"Outputs\":[]},{\"Op\":null,\"Outputs\":[null]}]");
            typeof(History).GetField("items", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, null);
            _ = new HistoryWindow();
        });
        Test("número NaN recusado", () =>
        {
            var f = new Form("Teste", Array.Empty<string>()).Number("n", "Tamanho", 10, 1, 100);
            Require(f.Validate(new P { ["n"] = "NaN" }) != null, "NaN passou pela validação");
        });
        Test("escolha inexistente recusada", () =>
        {
            var f = new Form("Teste", Array.Empty<string>()).Choice("modo", "Modo", new[] { ("a", "A"), ("b", "B") }, "a");
            Require(f.Validate(new P { ["modo"] = "inexistente" }) != null, "escolha inválida passou");
        });
        Test("cor inválida recusada", () =>
        {
            var f = new Form("Teste", Array.Empty<string>()).Color("cor", "Fundo", "#FFFFFF");
            Require(f.Validate(new P { ["cor"] = "batata" }) != null, "cor inválida passou");
        });
        Test("catálogo de lote PDF com corrompido", () =>
        {
            var a = Path.Combine(Paths.Data, "invalido.pdf"); File.WriteAllText(a, "PDF estragado");
            Require(Catalog.For(Mode.Tools, new[] { a, a }).Count > 0, "catálogo vazio");
        });
        Test("parâmetro numérico não finito usa padrão", () =>
        {
            Require(new P { ["n"] = "NaN" }.D("n", 10) == 10, "NaN chegou ao motor");
            Require(new P { ["n"] = "1e999" }.I("n", 10) == 10, "infinito chegou ao motor");
        });
        Test("nomes de dispositivo não são saídas válidas", () =>
        {
            foreach (var name in new[] { "CON", "AUX.txt", "NUL", "COM1", "LPT9", "com1.extra.pdf" })
            {
                var clean = Paths.CleanName(name)!;
                Require(!new[] { "CON", "AUX", "NUL", "COM1", "LPT9" }.Contains(clean.Split('.')[0], StringComparer.OrdinalIgnoreCase), clean);
            }
        });
        Test("atualizador não aceita instalador sem hash", () =>
        {
            using var json = JsonDocument.Parse("{\"tag_name\":\"v9.0.0\",\"assets\":[{\"name\":\"Mexerica-instalador.exe\",\"browser_download_url\":\"https://example.com/test.exe\",\"size\":1}]}");
            Require(Call(typeof(Updater), null, "Parse", json.RootElement) == null, "release sem SHA-256 foi aceita");
        });
        Test("versões iguais, menores e maiores são comparadas corretamente", () =>
        {
            var current = Updater.Current;
            foreach (var (tag, expected) in new[] { (current.ToString(3), 0), ($"{current.Major}.{current.Minor}.{current.Build + 1}", 1), ($"{current.Major + 1}.0", 1), ($"{Math.Max(0, current.Major - 1)}.0.0", -1) })
            {
                using var json = JsonDocument.Parse("{\"tag_name\":\"v" + tag + "\",\"assets\":[{\"name\":\"Mexerica-instalador.exe\",\"browser_download_url\":\"https://example.com/test.exe\",\"size\":1,\"digest\":\"sha256:" + new string('a', 64) + "\"}]}");
                var release = Call(typeof(Updater), null, "Parse", json.RootElement)!;
                var version = (Version)release.GetType().GetProperty("Version")!.GetValue(release)!;
                Require(Math.Sign(version.CompareTo(current)) == expected && version.ToString(3).Length > 0, $"versão {tag} comparada incorretamente");
            }
        });
        Test("desfazer não inclui vizinho de outro trabalho", () =>
        {
            var first = Path.Combine(Paths.Data, "pedido - parte 1 de 2.pdf");
            var other = Path.Combine(Paths.Data, "pedido - parte 2 de 20.pdf");
            File.WriteAllText(first, "nosso"); File.WriteAllText(other, "outra operação");
            File.SetCreationTime(first, DateTime.Now); File.SetCreationTime(other, DateTime.Now);
            var undo = (Action)Call(typeof(App), null, "UndoFor", new List<string> { first }, new[] { "original.pdf" }, DateTime.Now.AddSeconds(-2))!;
            var made = (List<string>)undo.Target!.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single(f => f.FieldType == typeof(List<string>)).GetValue(undo.Target)!;
            Require(!made.Contains(other), "vizinho de 20 partes entrou no Desfazer de 2 partes");
        });
        Test("parâmetro inteiro excessivo usa padrão", () =>
            Require(new P { ["n"] = "1e100" }.I("n", 10) == 10, "estouro virou inteiro negativo"));
        Test("predefinição com sufixo inválido produz arquivo", () =>
        {
            var src = Path.Combine(Paths.Data, "foto.PNG");
            using (var img = new ImageMagick.MagickImage(ImageMagick.MagickColors.Red, 32, 24)) img.Write(src);
            var dst = Presets.Run(src, new Preset { Name = "Teste", Group = "Image", Format = "png", Suffix = "web: celular/mini" }).GetAwaiter().GetResult()!;
            using var result = new ImageMagick.MagickImage(dst);
            Require(result.Width == 32 && result.Height == 24, "dimensões erradas");
        });
        Test("lote mantém válidos antes e depois do inválido", () =>
        {
            var a = Path.Combine(Paths.Data, "bom.PNG");
            var bad = Path.Combine(Paths.Data, "ruim.PNG");
            var empty = Path.Combine(Paths.Data, "vazio.PNG"); File.WriteAllBytes(empty, Array.Empty<byte>());
            using (var img = new ImageMagick.MagickImage(ImageMagick.MagickColors.Blue, 20, 30)) img.Write(a);
            File.WriteAllText(bad, "corrompido");
            var files = Enumerable.Repeat(a, 32).Concat(new[] { bad, empty }).Concat(Enumerable.Repeat(a, 32)).ToArray();
            var op = Catalog.For(Mode.Convert, files).Single(o => o.Label == "JPG");
            var outputs = new List<string>(); var errors = new List<string>(); var j = new Job(); Job.Current = j;
            try
            {
                App.EachPublic(op, files, new P(), j, outputs, errors).GetAwaiter().GetResult();
                Require(outputs.Count == 64 && errors.Count == 2 && outputs.Distinct().Count() == 64, "contagem ou colisão");
                foreach (var o in outputs) { using var image = new ImageMagick.MagickImage(o); Require(image.Width == 20 && image.Height == 30, "imagem errada"); }
            }
            finally { Job.Current = null; Paths.ReleaseNames(); }
        });
        Test("PDFs com senha e nomes iguais permanecem distintos", () =>
        {
            var originals = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                var dir = Path.Combine(Paths.Data, "senha" + i); Directory.CreateDirectory(dir);
                var plain = Path.Combine(dir, "entrada.pdf");
                using (var pdf = new PdfSharp.Pdf.PdfDocument())
                {
                    var page = pdf.AddPage(); page.Width = PdfSharp.Drawing.XUnit.FromPoint(300 + i * 100); pdf.Save(plain);
                }
                originals.Add(PdfExtras.Protect(plain, new P { ["senha"] = "teste-123" }).GetAwaiter().GetResult()!);
            }
            Form.TestAnswer = _ => new P { ["senha"] = "teste-123" };
            string? tmp = null;
            try
            {
                var unlocked = OnUi(() => (Task<(string[] files, string? tmp)>)Call(typeof(App), null, "UnlockPdfs", (object)originals.ToArray())!); tmp = unlocked.tmp;
                Require(unlocked.files.Distinct().Count() == 2, "os dois PDFs foram substituídos pelo último");
                using var a = UglyToad.PdfPig.PdfDocument.Open(unlocked.files[0]);
                using var b = UglyToad.PdfPig.PdfDocument.Open(unlocked.files[1]);
                Require(a.GetPage(1).Width != b.GetPage(1).Width, "conteúdo do primeiro PDF foi perdido");
            }
            finally { Form.TestAnswer = null; if (tmp != null) Paths.TryDelete(tmp); }
        });
        Test("resultado de PDF desbloqueado fica fora do temporário", () =>
        {
            // O teste faz o próprio PDF com senha: não depende de amostra deixada por outra bateria.
            var folder = Path.Combine(Paths.Data, "senha0"); Directory.CreateDirectory(folder);
            var plain = Path.Combine(folder, "sem senha.pdf");
            var original = Path.Combine(folder, "com senha.pdf");
            using (var document = new PdfSharp.Pdf.PdfDocument()) { document.AddPage(); document.Save(plain); }
            Qpdf.Run(new[] { "--encrypt", "teste-123", "teste-123", "256", "--", plain, original }).GetAwaiter().GetResult();
            Form.TestAnswer = _ => new P { ["senha"] = "teste-123" };
            string? tmp = null;
            try
            {
                var unlocked = OnUi(() => (Task<(string[] files, string? tmp)>)Call(typeof(App), null, "UnlockPdfs", (object)new[] { original })!); tmp = unlocked.tmp;
                var output = Pdf.Organize(unlocked.files[0], new P { ["ordem"] = "1r90" }).GetAwaiter().GetResult();
                // Ao lado do original; ou em Downloads, quando a pasta de teste fica dentro da pasta temporária do Windows.
                var where = Path.GetDirectoryName(output);
                Require(where == Path.GetDirectoryName(original) || where == Paths.Downloads(), "resultado seria apagado junto com " + tmp + ": " + output);
                Paths.TryDelete(tmp!); tmp = null;
                using var result = UglyToad.PdfPig.PdfDocument.Open(output);
                Require(result.NumberOfPages == 1, "PDF final foi perdido ao limpar os temporários");
            }
            finally { Form.TestAnswer = null; if (tmp != null) Paths.TryDelete(tmp); }
        });
        Test("estrutura de entrada Win32 tem tamanho do SDK x64", () =>
            Require(System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>() == 40,
                "INPUT tem " + System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>() + " bytes; SDK exige 40"));
        Test("QR com várias linhas é exibido completo", () =>
        {
            const string text = "BEGIN:VCARD\nVERSION:3.0\nFN:Contato de teste\nEND:VCARD";
            var qr = new ZXing.BarcodeWriterPixelData { Format = ZXing.BarcodeFormat.QR_CODE, Options = new ZXing.Common.EncodingOptions { Width = 256, Height = 256, Margin = 4 } }.Write(text);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(qr.Width, qr.Height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, qr.Pixels, qr.Width * 4)));
            var file = Path.Combine(Paths.Data, "contato.png"); using (var stream = File.Create(file)) png.Save(stream);
            string? shown = null;
            Form.Capture = w => shown = Logical(w).OfType<TextBox>().First().Text;
            try { QrWindow.Show(QrWindow.Read(new[] { file })!); }
            finally { Form.Capture = null; }
            Require(shown == text, "conteúdo exibido: " + shown);
        });
        Test("modo sem tela avisa operação inexistente", () =>
        {
            var file = Path.Combine(Paths.Data, "bom.PNG");
            var result = (int)Call(typeof(App), null, "SelfTest", (object)new[] { "--executar", "Tools", "Inexistente", Path.Combine(Paths.Data, "op-inexistente.txt"), file })!;
            Require(result != 0, "retornou sucesso sem executar nada");
        });
        Test("salvamentos simultâneos não perdem preferências", () =>
        {
            var log = Path.Combine(Paths.Data, "log.txt");
            var before = File.Exists(log) ? File.ReadAllText(log).Length : 0;
            Parallel.For(0, 80, i => new Config { ImageQuality = i + 1 }.Save());
            var added = File.Exists(log) ? File.ReadAllText(log)[before..] : "";
            Require(!added.Contains("config:"), "salvamentos falharam: " + added.Split('\n').FirstOrDefault());
            _ = JsonDocument.Parse(File.ReadAllText(Path.Combine(Paths.Data, "config.json")));
        });
        Config.Override(saved);
        Test("histórico pode ser lido enquanto vigia grava", () =>
        {
            History.Clear(); History.Add("Teste", new[] { "origem" }, new[] { "primeiro" });
            using var enumerator = History.Items.GetEnumerator();
            Require(enumerator.MoveNext(), "histórico vazio");
            Task.Run(() => History.Add("Teste", new[] { "origem" }, new[] { "segundo" })).GetAwaiter().GetResult();
            _ = enumerator.MoveNext();
        });
        Test("predefinições de áudio aceitam 96 kHz", () =>
        {
            var src = Path.Combine(Paths.Data, "alta-definicao.wav");
            Proc.Run(Paths.FindTool("ffmpeg.exe")!, new[] { "-v", "error", "-y", "-f", "lavfi", "-i", "sine=frequency=440:duration=0.25:sample_rate=96000", "-c:a", "pcm_s24le", src }).GetAwaiter().GetResult();
            foreach (var format in new[] { "mp3", "m4a", "ogg", "opus", "flac", "wav" })
            {
                var dst = Presets.Run(src, new Preset { Group = "Audio", Format = format }).GetAwaiter().GetResult()!;
                var info = Ff.Read(dst);
                Require(info.Audios.Count > 0 && info.Duration > 0.15, format + " perdeu áudio");
            }
        });
        Test("predefinições de vídeo aceitam dimensões ímpares", () =>
        {
            var src = Path.Combine(Paths.Data, "video-impar.mkv");
            Proc.Run(Paths.FindTool("ffmpeg.exe")!, new[] { "-v", "error", "-y", "-f", "lavfi", "-i", "testsrc=size=321x241:rate=10:duration=0.3", "-f", "lavfi", "-i", "sine=frequency=440:duration=0.3:sample_rate=96000", "-c:v", "ffv1", "-c:a", "pcm_s24le", "-shortest", src }).GetAwaiter().GetResult();
            foreach (var format in new[] { "mp4", "mov", "mkv", "webm" })
            {
                var dst = Presets.Run(src, new Preset { Group = "Video", Format = format, MaxSide = 720 }).GetAwaiter().GetResult()!;
                var info = Ff.Read(dst);
                Require(info.Video != null && info.Audios.Count > 0 && info.Duration > 0.15, format + " perdeu vídeo/áudio");
            }
        });
        Test("download antigo não substitui uma roda nova", () =>
        {
            var wheel = new WheelWindow(Catalog.For, (_, _) => { });
            var a = new TaskCompletionSource<string>(); var b = new TaskCompletionSource<string>();
            wheel.Download = url => url == "a" ? a.Task : b.Task;
            var armed = typeof(WheelWindow).GetField("<IsArmed>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var files = typeof(WheelWindow).GetField("files", BindingFlags.Instance | BindingFlags.NonPublic)!;
            OnUi(async () =>
            {
                armed.SetValue(wheel, true); Call(typeof(WheelWindow), wheel, "StartDownload", "a");
                wheel.Disarm(); armed.SetValue(wheel, true); files.SetValue(wheel, null);
                Call(typeof(WheelWindow), wheel, "StartDownload", "b");
                a.SetResult(Path.Combine(Paths.Data, "bom.PNG")); await Task.Delay(30);
                Require(files.GetValue(wheel) == null, "download antigo colocou seu arquivo na roda nova");
                b.SetResult(Path.Combine(Paths.Data, "foto.PNG")); await Task.Delay(30);
                Require(((string[])files.GetValue(wheel)!)[0].EndsWith("foto.PNG"), "download novo foi descartado");
                return true;
            });
        });
        Test("atualização com falha não deixa pasta temporária", () =>
        {
            var before = Directory.GetDirectories(Path.GetTempPath(), "mexerica-*").ToHashSet();
            using var json = JsonDocument.Parse("{\"tag_name\":\"v9.0.0\",\"assets\":[{\"name\":\"Mexerica-instalador.exe\",\"browser_download_url\":\"http://127.0.0.1:1/sem-instalador.exe\",\"size\":1,\"digest\":\"sha256:" + new string('a', 64) + "\"}]}");
            var release = Call(typeof(Updater), null, "Parse", json.RootElement)!;
            Form.Capture = _ => { }; App.Toast = new Toast();
            try
            {
                OnUi(async () => { await (Task)Call(typeof(Updater), null, "Install", release)!; return true; });
                Require(Directory.GetDirectories(Path.GetTempPath(), "mexerica-*").All(before.Contains), "pasta do instalador ficou abandonada");
            }
            finally { Form.Capture = null; }
        });
        Test("download interrompido não deixa arquivo incompleto", () =>
        {
            var dir = Paths.Downloads(); Directory.CreateDirectory(dir);
            var before = Directory.GetFiles(dir).ToHashSet();
            var server = Serve("parcial.bin", "abc", 100);
            try { WebDrop.Download(server.url).GetAwaiter().GetResult(); throw new Exception("download incompleto foi aceito"); }
            catch (System.Net.Http.HttpRequestException) { }
            finally { server.done.GetAwaiter().GetResult(); }
            Require(Directory.GetFiles(dir).All(before.Contains), "arquivo parcial ficou em Downloads");
        });
        Test("download evita nome já usado por pasta", () =>
        {
            Directory.CreateDirectory(Path.Combine(Paths.Downloads(), "arquivo.bin"));
            var server = Serve("arquivo.bin", "arquivo completo", 16);
            var dst = WebDrop.Download(server.url).GetAwaiter().GetResult(); server.done.GetAwaiter().GetResult();
            Require(File.ReadAllText(dst) == "arquivo completo", "download incorreto");
        });
        Test("roda de personalizar: arrastar muda o lugar, esconde e mostra, e grava na hora", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var window = new SettingsWindow("roda");
            var editor = window.Editor!;
            int changes = 0; editor.Changed += () => changes++;
            var first = editor.Shown[0];
            void Drag(Point from, Point to) { Require(editor.Press(from), "não pegou a fatia"); editor.MoveTo(from + new Vector(8, 8), true); editor.MoveTo(to, true); editor.Release(to); }
            Drag(editor.SliceCenter(0), editor.SliceCenter(3));
            Require(editor.Shown.IndexOf(first) == 3, "fatia não foi para a posição 4: " + string.Join(",", editor.Shown.Take(5)));
            var key = WheelCustom.Key(Mode.Convert, WheelCustom.Group("x.jpg"));
            Require(Config.Now.WheelOrder[key][3] == first, "a ordem não valeu na hora");
            Require(Catalog.For(Mode.Convert, new[] { "x.jpg" })[2].Label == editor.Shown[2], "a roda de verdade não acompanhou a de personalizar");
            Drag(editor.SliceCenter(3), editor.TrayPoint);
            Require(editor.Hidden.SequenceEqual(new[] { first }) && !editor.Shown.Contains(first), "não escondeu");
            Require(Config.Now.WheelHidden[key].SequenceEqual(new[] { first }) && Config.Now.WheelOrder[key][^1] == first, "não gravou o escondido");
            var onDisk = JsonSerializer.Deserialize<Config>(File.ReadAllText(Path.Combine(Paths.Data, "config.json")))!;
            Require(onDisk.WheelHidden[key].SequenceEqual(new[] { first }), "não gravou no arquivo");
            editor.Press(editor.TrayPoint with { X = 30 }); // a ficha começa no canto esquerdo
            editor.MoveTo(new Point(40, editor.TrayPoint.Y), true); editor.MoveTo(editor.SliceCenter(1), true); editor.Release(editor.SliceCenter(1));
            Require(editor.Shown.IndexOf(first) == 1 && editor.Hidden.Count == 0, "não voltou para a roda na posição 2");
            Require(changes == 3, "avisos de mudança: " + changes);
        });
        Test("roda: fatia que a ordem salva não conhece fica no lugar natural", () =>
        {
            var config = new Config { UseGpu = false };
            // Ordem salva a partir de um JPG (sem a fatia JPG), com PNG levado para o fim.
            var fromJpg = Catalog.For(Mode.Convert, new[] { "x.jpg" }).Select(o => o.Label).ToList();
            fromJpg.Remove("PNG"); fromJpg.Add("PNG");
            config.WheelOrder[WheelCustom.Key(Mode.Convert, "Image")] = fromJpg;
            Config.Override(config);
            var forPng = Catalog.For(Mode.Convert, new[] { "x.png" }).Select(o => o.Label).ToList();
            Require(forPng.IndexOf("JPG") == 0, "JPG deveria abrir a roda de um PNG, ficou na posição " + (forPng.IndexOf("JPG") + 1));
        });
        Test("roda de Ações aceita ordem e esconder", () =>
        {
            var config = new Config { UseGpu = false };
            config.WheelOrder["Actions"] = new() { "Renomear", "Copiar", "Compartilhar", "Flutuar", "Mover", "Caminho", "Terminal" };
            config.WheelHidden["Actions"] = new() { "Terminal" };
            Config.Override(config);
            var actions = Catalog.For(Mode.Actions, new[] { "x.jpg" }).Select(o => o.Label).ToList();
            Require(actions[0] == "Renomear" && actions[1] == "Copiar" && !actions.Contains("Terminal"), string.Join(",", actions));
        });
        Test("página Roda mostra as ferramentas de cada tipo", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var all = string.Join(" | ", WheelCustom.Samples.Select(sm => sm.sample + "=" + string.Join(",", WheelCustom.Natural(Mode.Tools, sm.sample).Select(o => o.Label))));
            var image = WheelCustom.Natural(Mode.Tools, "x.jpg").Select(o => o.Label).ToList();
            Require(image.Contains("Comprimir") && image.Contains("Colagem") && image.Contains("ZIP"), all);
            var pdf = WheelCustom.Natural(Mode.Tools, "x.pdf").Select(o => o.Label).ToList();
            Require(pdf.Contains("Juntar") && pdf.Contains("Dividir"), all);
            Require(WheelCustom.Natural(Mode.Tools, "x.docx").Select(o => o.Label).Contains("Juntar"), all);
        });
        Test("Repetir refaz a última operação com os mesmos ajustes, e senha nunca é guardada", () =>
        {
            var config = new Config { UseGpu = false };
            config.Last = new LastOp { Mode = "Tools", Label = "Girar", Group = "Image", Params = new() { ["giro"] = "h" } };
            Config.Override(config);
            var again = Catalog.For(Mode.Actions, new[] { "x.jpg" }).First();
            Require(again.Label == "Repetir" && again.Sub == "Girar" && again.Replay, again.Label + "/" + again.Sub);
            Require(again.Ask!(new[] { "x.jpg" })!.S("giro") == "h", "ajuste perdido");
            Require(Catalog.For(Mode.Actions, new[] { "x.mp3" }).All(o => o.Label != "Repetir"), "Girar não vale para áudio");
            Require(!Memory.Keeps("senha") && !Memory.Keeps("senha2") && !Memory.Keeps("nome") && Memory.Keeps("nivel"), "campos guardados");
            Require(Memory.Secret(new[] { "senha" }), "senha");
        });
        Test("fatia de ferramenta guardada aparece na roda do tipo e leva os ajustes", () =>
        {
            var config = new Config { UseGpu = false };
            config.ToolPresets.Add(new ToolPreset { Name = "Bem leve", Group = "Image", Tool = "Comprimir", Params = new() { ["modo"] = "nivel", ["nivel"] = "forte" } });
            Config.Override(config);
            var photo = Path.Combine(Paths.Data, "fatia.jpg");
            using (var image = new ImageMagick.MagickImage(ImageMagick.MagickColors.SteelBlue, 64, 48)) image.Write(photo);
            var tools = Catalog.For(Mode.Tools, new[] { photo });
            Require(tools[0].Label == "Bem leve" && tools[0].Fixed && tools[0].One != null, tools[0].Label);
            Require(tools[0].Ask!(new[] { photo })!.S("nivel") == "forte", "ajuste da fatia");
            Require(Catalog.For(Mode.Tools, new[] { "x.pdf" }).All(o => o.Label != "Bem leve"), "fatia de imagem apareceu em PDF");
        });
        Test("fatia guardada com \"Outro\" entrega o número ao motor, como a janela faz", () =>
        {
            var config = new Config { UseGpu = false };
            config.ToolPresets.Add(new ToolPreset { Name = "Até 7,5 MB", Group = "Pdf", Tool = "Limite", Params = new() { ["mb"] = "outro", ["outro"] = "7.5" } });
            Config.Override(config);
            var pdf = Path.Combine(Paths.Data, "fatia.pdf");
            using (var document = new PdfSharp.Pdf.PdfDocument()) { document.AddPage(); document.Save(pdf); }
            var slice = Catalog.For(Mode.Tools, new[] { pdf }).First(o => o.Label == "Até 7,5 MB");
            Require(slice.Ask!(new[] { pdf })!.S("mb") == "7.5", "o motor receberia \"outro\" e usaria 5 MB");
            Require(Form.TestAnswer == null, "resposta automática ficou ligada");
        });
        Test("imagem copiada: o que sai dela vai para Downloads, não para a pasta temporária", () =>
        {
            var pixels = System.Windows.Media.Imaging.BitmapSource.Create(4, 4, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, new byte[4 * 4 * 3], 12);
            var copied = (string)Call(typeof(App), null, "SaveCopied", pixels)!;
            Require(File.Exists(copied), "imagem copiada não foi gravada");
            var output = Paths.Out(copied, "png");
            Paths.ReleaseNames();
            Require(string.Equals(Path.GetDirectoryName(output), Paths.Downloads(), StringComparison.OrdinalIgnoreCase), output);
            Paths.TryDelete(Path.GetDirectoryName(copied)!);
        });
        Test("janela de configurações se refaz (idioma novo, importar) sem erro", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var window = new SettingsWindow();
            Call(typeof(SettingsWindow), window, "Build");
            Call(typeof(SettingsWindow), window, "Build");
        });
        Test("fatia e Repetir guardam os intervalos de páginas; a memória das janelas não", () =>
        {
            var values = new Dictionary<string, string> { ["modo"] = "intervalos", ["intervalos"] = "9-12", ["senha"] = "x", ["nome"] = "a" };
            Require(Memory.Clean(values, true).TryGetValue("intervalos", out var kept) && kept == "9-12", "fatia perderia os intervalos e dividiria 1-3, 4-6");
            Require(!Memory.Clean(values).ContainsKey("intervalos"), "intervalo de um PDF ficaria lembrado para outro");
            Require(!Memory.Clean(values, true).ContainsKey("senha") && !Memory.Clean(values, true).ContainsKey("nome"), "senha ou nome guardados");
        });
        Test("Repetir não leva a ferramenta de um tipo de arquivo para outro de mesmo nome", () =>
        {
            var config = new Config { UseGpu = false, Last = new LastOp { Mode = "Tools", Label = "Tamanho", Group = "Image", Params = new() { ["modo"] = "largura", ["valor"] = "1000" } } };
            Config.Override(config);
            Require(Catalog.For(Mode.Actions, new[] { "x.jpg" }).Any(o => o.Replay), "Repetir sumiu para imagem");
            Require(Catalog.For(Mode.Tools, new[] { "x.mp4" }).Any(o => o.Label == "Tamanho"), "vídeo deveria ter a sua ferramenta Tamanho");
            Require(!Catalog.For(Mode.Actions, new[] { "x.mp4" }).Any(o => o.Replay), "Repetir usaria os ajustes de imagem num vídeo");
        });
        Test("aviso: o trabalho que acabou não tira o andamento do que continua", () =>
        {
            Form.Capture = _ => { };
            try
            {
                var toast = new Toast();
                Job first = new(), second = new();
                toast.Track(first, "Primeiro…", "a.mp4"); toast.Track(second, "Segundo…", "b.mp4");
                toast.Finish(first);
                toast.Done("Pronto", "a.mp3", Path.Combine(Paths.Data, "a.mp3"));
                Call(typeof(Toast), toast, "Dismiss");
                var shown = (Job?)typeof(Toast).GetField("job", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(toast);
                Require(ReferenceEquals(shown, second), "o segundo trabalho ficou sem Cancelar");
                toast.Finish(second);
                Call(typeof(Toast), toast, "Dismiss");
                Require(((System.Collections.ICollection)typeof(Toast).GetField("running", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(toast)!).Count == 0, "trabalho encerrado ficou na lista");
            }
            finally { Form.Capture = null; }
        });
        Test("configuração presa por outro programa não é zerada", () =>
        {
            var path = Path.Combine(Paths.Data, "config.json");
            var gate = typeof(Config).GetField("keepOld", BindingFlags.Static | BindingFlags.NonPublic)!;
            File.WriteAllText(path, JsonSerializer.Serialize(new Config { ImageQuality = 70 }));
            // Presa só por um instante: a leitura espera e consegue.
            var brief = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
            var release = Task.Run(async () => { await Task.Delay(200); brief.Dispose(); });
            var read = (Config)Call(typeof(Config), null, "Load")!;
            release.Wait();
            Require(read.ImageQuality == 70, "não esperou o arquivo soltar");
            // Presa o tempo todo: abre no padrão, mas gravar não passa por cima do arquivo que não foi lido.
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var defaults = (Config)Call(typeof(Config), null, "Load")!;
                Require(defaults.ImageQuality == 90 && (bool)gate.GetValue(null)!, "deveria abrir no padrão e marcar o arquivo como não lido");
                defaults.Save();
            }
            Require(Config.Parse(File.ReadAllText(path)).ImageQuality == 70, "a configuração antiga foi sobrescrita pelos padrões");
            // Solta: a próxima gravação guarda antes a cópia do que não tinha sido lido.
            new Config { ImageQuality = 95 }.Save();
            Require(Config.Parse(File.ReadAllText(Path.Combine(Paths.Data, "config-ilegivel.json"))).ImageQuality == 70, "sem cópia da configuração antiga");
            Require(!(bool)gate.GetValue(null)!, "a trava não saiu");
            File.Delete(path); File.Delete(Path.Combine(Paths.Data, "config-ilegivel.json"));
            Config.Override(new Config { UseGpu = false });
        });
        Test("cópia automática das configurações: uma por dia, três guardadas, e recupera arquivo estragado", () =>
        {
            var path = Path.Combine(Paths.Data, "config.json");
            var day = typeof(Config).GetField("copiedDay", BindingFlags.Static | BindingFlags.NonPublic)!;
            if (Directory.Exists(Config.CopiesDir)) Directory.Delete(Config.CopiesDir, true);
            Directory.CreateDirectory(Config.CopiesDir);
            foreach (var old in new[] { "2020-01-01", "2020-01-02", "2020-01-03" }) File.WriteAllText(Path.Combine(Config.CopiesDir, $"config-{old}.json"), "{}");
            File.WriteAllText(path, JsonSerializer.Serialize(new Config { ImageQuality = 70 }));
            day.SetValue(null, "");
            new Config { ImageQuality = 95 }.Save();
            new Config { ImageQuality = 80 }.Save();
            var copies = Config.Copies();
            Require(copies.Length == 3, "deveria guardar três cópias: " + copies.Length);
            Require(Path.GetFileName(copies[0]) == $"config-{DateTime.Now:yyyy-MM-dd}.json", copies[0]);
            Require(Config.Parse(File.ReadAllText(copies[0])).ImageQuality == 70, "a cópia do dia não é a de antes da primeira mudança");
            Require(!File.Exists(Path.Combine(Config.CopiesDir, "config-2020-01-01.json")), "a cópia mais velha deveria sair");
            File.WriteAllText(path, "{ isto não é json");
            Require(((Config)Call(typeof(Config), null, "Load")!).ImageQuality == 70, "arquivo estragado deveria voltar da cópia");
            File.Delete(path); File.Delete(Path.Combine(Paths.Data, "config-ilegivel.json")); Directory.Delete(Config.CopiesDir, true);
            Config.Override(new Config { UseGpu = false });
        });
        Test("pasta própria por tipo de arquivo novo", () =>
        {
            var pdfs = Path.Combine(Paths.Data, "so-pdf"); Directory.CreateDirectory(pdfs);
            var from = Path.Combine(Paths.Data, "origem"); Directory.CreateDirectory(from);
            var config = new Config { UseGpu = false }; config.OutputDirs["Pdf"] = pdfs;
            Config.Override(config);
            var doc = Path.Combine(from, "contrato.docx"); File.WriteAllText(doc, "x");
            var a = Paths.Out(doc, "pdf"); var b = Paths.Out(Path.Combine(from, "foto.jpg"), "png");
            Paths.ReleaseNames();
            Require(Path.GetDirectoryName(a) == pdfs, "PDF novo fora da pasta dos PDFs: " + a);
            Require(Path.GetDirectoryName(b) != pdfs, "imagem foi parar na pasta dos PDFs");
            Config.Override(new Config { UseGpu = false });
        });
        Test("novo no lugar do original: troca só o mesmo tipo, na mesma pasta", () =>
        {
            var dir = Path.Combine(Paths.Data, "trocar"); if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var bin = Path.Combine(dir, "lixeira"); Directory.CreateDirectory(bin);
            string Make(string name) { var f = Path.Combine(dir, name); File.WriteAllText(f, name); return f; }
            var photo = Make("foto.png"); var small = Make("foto (comprimido).jpg");
            var video = Make("aula.mp4"); var sound = Make("aula.mp3");
            var other = Make("b.jpg"); var away = Path.Combine(bin, "b.png"); File.WriteAllText(away, "b.png");
            var recycle = App.Recycle; var hasBin = App.HasRecycleBin;
            App.Recycle = f => { File.Move(f, Path.Combine(bin, "foi-" + Path.GetFileName(f))); return true; };
            try
            {
                // Sem Lixeira (pendrive, rede) nada é trocado.
                App.HasRecycleBin = _ => false;
                Require(!App.Replace(new[] { photo }, new[] { photo }, new List<(string, string)> { (photo, small) }, new List<string> { small }) && File.Exists(photo), "sem Lixeira o original seria apagado de vez");
                App.HasRecycleBin = _ => true;
                var inputs = new[] { photo, video, other };
                var outputs = new List<string> { small, sound, away };
                var pairs = new List<(string, string)> { (photo, small), (video, sound), (other, away) };
                Require(App.Replace(inputs, inputs, pairs, outputs), "nada foi trocado");
                Require(!File.Exists(photo) && File.Exists(Path.Combine(bin, "foi-foto.png")), "o original da imagem deveria ir para a Lixeira");
                Require(outputs[0] == Path.Combine(dir, "foto.jpg") && File.ReadAllText(outputs[0]) == "foto (comprimido).jpg", "o novo deveria ficar com o nome do original: " + outputs[0]);
                Require(File.Exists(video) && File.Exists(sound), "vídeo que virou MP3 perdeu o original");
                Require(File.Exists(other), "resultado em outra pasta apagou o original");
            }
            finally { App.Recycle = recycle; App.HasRecycleBin = hasBin; }
            Require(App.Sizes(new[] { video }, new List<string> { sound }).Contains("→"), "sem tamanhos de antes e depois");
            Require(App.Sizes(new[] { video, other }, new List<string> { sound, Path.Combine(dir, "nao-existe") }) == "", "tamanho com arquivo que não existe");
        });
        Test("só as ferramentas que devolvem o arquivo inteiro podem trocar o original", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var tools = Catalog.For(Mode.Tools, new[] { "x.mp4" });
            Require(tools.First(o => o.Label == "Comprimir").Whole, "Comprimir deveria poder trocar");
            Require(tools.Where(o => o.Label is "Cortar" or "Dividir" or "Quadro" or "Áudio").All(o => !o.Whole), "ferramenta que tira um pedaço trocaria o original");
            Require(Catalog.For(Mode.Convert, new[] { "x.jpg" }).All(o => o.Whole), "conversão");
        });
        Test("Repetir não leva ajuste de seleção misturada para outro tipo", () =>
        {
            Config.Override(new Config { UseGpu = false, Last = new LastOp { Mode = "Tools", Label = "Tamanho", Group = "", Params = new() { ["largura"] = "1000" } } });
            Require(!Catalog.For(Mode.Actions, new[] { "x.mp4" }).Any(o => o.Replay), "ajuste de imagem iria para o vídeo");
        });
        Test("pasta de páginas segue a pasta própria do tipo, e a pasta pedida na chamada vence", () =>
        {
            var images = Path.Combine(Paths.Data, "so-imagem"); Directory.CreateDirectory(images);
            var from = Path.Combine(Paths.Data, "origem2"); Directory.CreateDirectory(from);
            var config = new Config { UseGpu = false }; config.OutputDirs["Image"] = images;
            Config.Override(config);
            var folder = Paths.OutDir(Path.Combine(from, "doc.pdf"), "páginas", "png");
            Paths.ReleaseNames();
            Require(Path.GetDirectoryName(folder) == images, "pasta de páginas fora da pasta das imagens: " + folder);
            Config.Override(new Config { UseGpu = false });
        });
        Test("fatia Repetir some quando desligada", () =>
        {
            var config = new Config { UseGpu = false, Last = new LastOp { Mode = "Convert", Label = "PNG", Group = "Image" } };
            Config.Override(config);
            Require(Catalog.For(Mode.Actions, new[] { "x.jpg" }).Any(o => o.Replay), "Repetir deveria aparecer");
            config.RepeatSlice = false;
            Require(!Catalog.For(Mode.Actions, new[] { "x.jpg" }).Any(o => o.Replay), "Repetir apareceu desligada");
            Config.Override(new Config { UseGpu = false });
        });
        Test("Conversões recentes: só desfaz o que foi criado e continua igual, com o original no lugar", () =>
        {
            var dir = Path.Combine(Paths.Data, "desfazer"); Directory.CreateDirectory(dir);
            var input = Path.Combine(dir, "a.jpg"); var output = Path.Combine(dir, "a.png");
            File.WriteAllText(input, "a"); File.WriteAllText(output, "b");
            var recent = new Recent { When = DateTime.Now, Op = "PNG", Inputs = new[] { input }, Outputs = new[] { output }, Sizes = new[] { 1L } };
            Require(HistoryWindow.CanUndo(recent), "deveria dar para desfazer");
            Require(!HistoryWindow.CanUndo(new Recent { When = DateTime.Now, Op = "PNG", Inputs = new[] { input }, Outputs = new[] { output }, Sizes = new[] { 99L } }), "outro arquivo no lugar do criado seria apagado");
            Require(!HistoryWindow.CanUndo(new Recent { When = DateTime.Now, Op = "PNG", Inputs = new[] { input }, Outputs = new[] { output } }), "registro antigo, sem tamanho anotado");
            Require(!HistoryWindow.CanUndo(new Recent { When = DateTime.Now.AddHours(-1), Op = "PNG", Inputs = new[] { input }, Outputs = new[] { output }, Sizes = new[] { 1L } }), "arquivo mexido depois seria apagado");
            Require(!HistoryWindow.CanUndo(new Recent { When = DateTime.Now, Op = "Editar", Inputs = new[] { input }, Outputs = new[] { input }, Sizes = new[] { 1L } }), "edição no lugar apagaria o original");
            var folder = Path.Combine(dir, "paginas"); Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "1.png"), "p");
            var pages = new Recent { When = DateTime.Now, Op = "PNG", Inputs = new[] { input }, Outputs = new[] { folder }, Sizes = new[] { -1L } };
            Require(HistoryWindow.CanUndo(pages), "pasta criada deveria dar para desfazer");
            pages.When = DateTime.Now.AddMinutes(-10);
            Require(!HistoryWindow.CanUndo(pages), "pasta com arquivo posto depois seria apagada inteira");
            File.Delete(input);
            Require(!HistoryWindow.CanUndo(recent), "sem o original, o novo é o único que sobrou");
        });
        Test("prévia do Comprimir: tamanho e as duas imagens, sem deixar arquivo", () =>
        {
            var dir = Path.Combine(Paths.Data, "previa"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            var photo = Path.Combine(dir, "foto.jpg");
            using (var image = new ImageMagick.MagickImage("plasma:fractal", new ImageMagick.MagickReadSettings { Width = 900, Height = 700 })) { image.Quality = 98; image.Write(photo); }
            var made = Images.Trial(photo, new P { ["modo"] = "nivel", ["nivel"] = "forte" }, true)!;
            Require(made.Size > 0 && made.Size < new FileInfo(photo).Length, "previsão sem redução: " + made.Size);
            var before = (System.Windows.Media.Imaging.BitmapSource)made.Before!; var after = (System.Windows.Media.Imaging.BitmapSource)made.After!;
            Require(before.PixelWidth == 192 && before.PixelHeight == 140 && after.PixelWidth == 192, $"trecho {before.PixelWidth}x{before.PixelHeight} / {after.PixelWidth}");
            var half = Images.Trial(photo, new P { ["modo"] = "pct", ["pct"] = "50" }, false)!;
            Require(half.Size <= new FileInfo(photo).Length / 2 && half.Before == null, "previsão por porcentagem: " + half.Size);
            Require(Directory.GetFiles(dir).Length == 1, "a previsão deixou arquivo ao lado da foto");
            Require(Dialogs.TrialAll(new[] { photo, photo }, new P { ["nivel"] = "forte" }, false)!.Size == made.Size * 2, "soma de várias imagens");
        });
        Test("renomear que falha no meio devolve todos os nomes", () =>
        {
            var dir = Path.Combine(Paths.Data, "renomear"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            string At(string name) => Path.Combine(dir, name);
            File.WriteAllText(At("2.txt"), "era 2"); File.WriteAllText(At("1.txt"), "era 1"); File.WriteAllText(At("x.txt"), "era x"); File.WriteAllText(At("3.txt"), "de outro programa");
            try { Actions.Apply(new List<(string, string)> { (At("2.txt"), At("1.txt")), (At("1.txt"), At("2.txt")), (At("x.txt"), At("3.txt")) }); throw new InvalidOperationException("deveria ter falhado"); }
            catch (Exception ex) when (ex is not InvalidOperationException) { }
            Require(File.ReadAllText(At("2.txt")) == "era 2" && File.ReadAllText(At("1.txt")) == "era 1" && File.ReadAllText(At("x.txt")) == "era x", "os conteúdos ficaram trocados");
            Require(Directory.GetFiles(dir).Length == 4, "sobrou arquivo provisório");
        });
        Test("pasta monitorada: a varredura dos antigos só termina quando todos foram feitos", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var dir = Path.Combine(Paths.Data, "vigiada"); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            for (int n = 1; n <= 3; n++) using (var image = new ImageMagick.MagickImage(ImageMagick.MagickColors.SteelBlue, 40, 30)) image.Write(Path.Combine(dir, $"antiga{n}.jpg"));
            using var watcher = new FolderWatcher(new WatchFolder { Folder = dir, Target = "PNG" }, (_, _, _) => { });
            var scan = watcher.ScanExisting();
            Require(scan.Wait(60000) && scan.Result, "a varredura não terminou");
            // Ao lado dos originais; ou em Downloads, quando a pasta de teste fica dentro da pasta temporária do Windows.
            int made = Directory.GetFiles(dir, "antiga*.png").Length + (Directory.Exists(Paths.Downloads()) ? Directory.GetFiles(Paths.Downloads(), "antiga*.png").Length : 0);
            Require(made == 3, "terminou sem converter todos: " + made);
        });
        Test("roda perto da borda encosta na borda; no meio fica centrada", () =>
        {
            var wheel = new WheelWindow(Catalog.For, (_, _) => { });
            var handle = new System.Windows.Interop.WindowInteropHelper(wheel).EnsureHandle();
            try
            {
                var area = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                var corner = new Native.POINT { X = area.Left + 5, Y = area.Top + 5 };
                Require((bool)Call(typeof(WheelWindow), wheel, "Place", corner, true)!, "no canto deveria sair do centro do mouse");
                Native.GetWindowRect(handle, out var r);
                int size = r.Right - r.Left, slack = (int)(30 * Native.ScaleAt(corner)) + 1;
                Require(r.Left >= area.Left - slack && r.Top >= area.Top - slack, $"a roda saiu da tela: {r.Left},{r.Top}");
                var middle = new Native.POINT { X = area.Left + area.Width / 2, Y = area.Top + area.Height / 2 };
                Require(!(bool)Call(typeof(WheelWindow), wheel, "Place", middle, true)!, "no meio da tela deveria ficar centrada");
                Native.GetWindowRect(handle, out r);
                Require(Math.Abs((r.Left + r.Right) / 2 - middle.X) <= 1, "fora do centro");
            }
            finally { wheel.Close(); }
        });
        Test("\"não perguntar de novo\" não fica lembrado", () =>
        {
            Require(!Memory.Keeps("nao_perguntar"), "a caixa voltaria marcada ao religar a pergunta");
        });
        Test("mais usadas primeiro reordena só quando ligado", () =>
        {
            var config = new Config { UseGpu = false };
            config.WheelUse["Tools:Image|Girar"] = 5; config.WheelUse["Tools:Image|Tamanho"] = 2;
            Config.Override(config);
            Require(Catalog.For(Mode.Tools, new[] { "x.jpg" })[0].Label == "Comprimir", "desligado deveria manter a ordem");
            config.WheelByUse = true;
            var byUse = Catalog.For(Mode.Tools, new[] { "x.jpg" }).Select(o => o.Label).ToList();
            Require(byUse[0] == "Girar" && byUse[1] == "Tamanho" && byUse[2] == "Comprimir", string.Join(",", byUse));
        });
        Test("exportar e importar configurações devolve tudo e recusa arquivo estranho", () =>
        {
            var config = new Config { UseGpu = false, ImageQuality = 80, ConvertKey = 0x31, WheelByUse = true };
            config.ToolPresets.Add(new ToolPreset { Name = "Bem leve", Group = "Image", Tool = "Comprimir", Params = new() { ["nivel"] = "forte", ["senha"] = "x" } });
            var back = Config.Parse(JsonSerializer.Serialize(config));
            Require(back.ImageQuality == 80 && back.ConvertKey == 0x31 && back.WheelByUse && back.ToolPresets.Single().Params["nivel"] == "forte", "valores");
            Require(!back.ToolPresets.Single().Params.ContainsKey("senha"), "senha não pode vir de arquivo");
            var clash = Config.Parse("{\"OpenKey\":32,\"ConvertKey\":160,\"ToolsKey\":160,\"ActionsKey\":164}");
            Require(clash.ToolsKey == 0xA2, "teclas repetidas deveriam voltar ao padrão");
            bool refused = false;
            try { SettingsWindow.Import("[1,2]"); } catch { refused = true; }
            Require(refused, "aceitou arquivo que não é configuração");
        });
        Test("roda pelo teclado: digitar leva à fatia, em qualquer lado", () =>
        {
            Config.Override(new Config { UseGpu = false });
            var wheel = new WheelWindow(Catalog.For, (_, _) => { });
            try
            {
                wheel.ArmKeyboard(Mode.Convert, new[] { "x.jpg" }, new Native.POINT { X = -4000, Y = -4000 });
                var all = Catalog.For(Mode.Convert, new[] { "x.jpg" }).Select(o => o.Label).ToList();
                string Selected()
                {
                    int sel = (int)typeof(WheelWindow).GetField("sel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(wheel)!;
                    int face = (int)typeof(WheelWindow).GetField("face", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(wheel)!;
                    return sel < 0 ? "" : all[face * WheelWindow.PerFace + sel];
                }
                wheel.Type('P'); wheel.Type('D');
                Require(Selected() == "PDF", "PD levou a " + Selected());
                var last = all.Last();
                System.Threading.Thread.Sleep(950);
                foreach (var ch in last.ToUpperInvariant().Where(char.IsLetterOrDigit)) wheel.Type(ch);
                Require(Selected() == last || all.First(l => l.ToUpperInvariant().StartsWith(new string(last.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()))) == Selected(), last + " levou a " + Selected());
            }
            finally { wheel.Disarm(); wheel.Close(); }
        });
        Test("configuração já gravada é lida ao abrir o programa (não cai nos padrões)", () =>
        {
            // Num processo novo, como na vida real: a leitura acontece enquanto os campos estáticos ainda estão nascendo.
            var data = Path.Combine(Path.GetTempPath(), "mexerica-config-" + Guid.NewGuid().ToString("N")[..8]);
            try
            {
                Directory.CreateDirectory(data);
                var info = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                info.ArgumentList.Add("opcoes"); info.ArgumentList.Add(Path.Combine(data, "x.jpg"));
                info.Environment["MEXERICA_TESTE_DADOS"] = data;
                info.Environment.Remove("MEXERICA_TESTE_APP");
                File.WriteAllText(Path.Combine(data, "x.jpg"), "");
                var folder = data;
                var config = new Config { ImageQuality = 77 };
                config.WheelHidden["Convert:Image"] = new() { "WEBP" };
                File.WriteAllText(Path.Combine(folder!, "config.json"), JsonSerializer.Serialize(config));
                using (var second = System.Diagnostics.Process.Start(info)!) Require(second.WaitForExit(60000), "o programa não terminou");
                Require(!File.Exists(Path.Combine(folder!, "config-ilegivel.json")), "a configuração gravada não foi lida");
                var log = Path.Combine(folder!, "log.txt");
                Require(!File.Exists(log) || !File.ReadAllText(log).Contains("config:"), "erro ao ler a configuração");
            }
            finally { try { Directory.Delete(data, true); } catch { } }
        });
        Test("som de término é um WAV curto e baixo", () =>
        {
            var wave = (byte[])typeof(Chime).GetMethod("Make", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null)!;
            Require(Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" && wave.Length < 60000, "formato");
            int peak = 0;
            for (int i = 44; i + 1 < wave.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wave, i)));
            Require(peak > 500 && peak < short.MaxValue * 0.15, "volume de pico " + peak);
        });
        Test("janela de ajuste lembra o último valor só dentro do contexto", () =>
        {
            var config = new Config { UseGpu = false };
            config.FormMemory["Tools:Image:Girar"] = new() { ["giro"] = "h", ["nome"] = "x" };
            Config.Override(config);
            var answer = Form.TestAnswer; Form.TestAnswer = null;
            try
            {
                Form.Context = (Mode.Tools, "Girar", "Image");
                var remembered = new Form("Girar", new[] { "x.jpg" }).Choice("giro", "Giro", new[] { ("90", "90"), ("h", "Espelhar") }, "90").Text("nome", "Nome", "padrão");
                Require(remembered.Values.S("giro") == "h" && remembered.Values.S("nome") == "padrão", remembered.Values.S("giro") + "/" + remembered.Values.S("nome"));
                Form.Context = null;
                Require(new Form("Girar", new[] { "x.jpg" }).Choice("giro", "Giro", new[] { ("90", "90"), ("h", "Espelhar") }, "90").Values.S("giro") == "90", "sem contexto vale o padrão");
            }
            finally { Form.Context = null; Form.TestAnswer = answer; }
        });
        Config.Override(saved);
        Test("trocar tipo da predefinição usa tamanho mostrado", () =>
        {
            var window = new PresetWindow(null);
            var group = Logical(window).OfType<ComboBox>().Single(c => c.Items.OfType<ComboBoxItem>().Any(i => (string)i.Tag == "Video"));
            group.SelectedItem = group.Items.OfType<ComboBoxItem>().Single(i => (string)i.Tag == "Video");
            var p = (Preset)typeof(PresetWindow).GetField("p", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
            var size = Logical(window).OfType<ComboBox>().Single(c => c.Items.OfType<ComboBoxItem>().Any(i => (string)i.Tag == "720"));
            Require(p.MaxSide.ToString() == (string)((ComboBoxItem)size.SelectedItem).Tag, "tamanho oculto " + p.MaxSide + " diverge da tela");
        });
        Test("boas-vindas traduz parágrafos concatenados", () =>
        {
            var previous = Config.Now.Language; Config.Now.Language = "en";
            try
            {
                var window = new WelcomeWindow();
                foreach (var tb in Logical(window).OfType<TextBlock>()) tb.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, tb));
                Require(!Logical(window).OfType<TextBlock>().Any(t => t.Text.StartsWith("Ele converte") || t.Text.StartsWith("O Mexerica fica quietinho") || t.Text.Contains("Espaço")), "parágrafos ou atalho permanecem em português");
            }
            finally { Config.Now.Language = previous; }
        });
        Test("assinatura copiada de executável alterado é recusada", () =>
        {
            var source = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LibreOffice", "program", "soffice.exe");
            if (!File.Exists(source)) throw new Exception("amostra assinada do LibreOffice não está instalada");
            LibreOfficeSetup.VerifyPackage(source);
            var fake = Path.Combine(Paths.Data, "libreoffice-alterado.exe"); File.Copy(source, fake, true);
            var bytes = File.ReadAllBytes(fake);
            int pe = BitConverter.ToInt32(bytes, 0x3c);
            int section = pe + 24 + BitConverter.ToUInt16(bytes, pe + 20);
            int data = BitConverter.ToInt32(bytes, section + 20);
            bytes[data + 128] ^= 1; File.WriteAllBytes(fake, bytes);
            bool rejected = false;
            try { LibreOfficeSetup.VerifyPackage(fake); } catch { rejected = true; }
            Require(rejected, "assinante correto bastou mesmo com conteúdo adulterado");
        });
        Test("tarjar mostra a página pedida após navegação rápida", () =>
        {
            var src = Path.Combine(Paths.Data, "navegacao.pdf");
            using (var pdf = new PdfSharp.Pdf.PdfDocument())
            {
                var one = pdf.AddPage(); one.Width = PdfSharp.Drawing.XUnit.FromPoint(400); one.Height = PdfSharp.Drawing.XUnit.FromPoint(200);
                var two = pdf.AddPage(); two.Width = PdfSharp.Drawing.XUnit.FromPoint(200); two.Height = PdfSharp.Drawing.XUnit.FromPoint(400);
                using var g = PdfSharp.Drawing.XGraphics.FromPdfPage(two);
                for (int i = 0; i < 3000; i++) g.DrawEllipse(PdfSharp.Drawing.XPens.Red, i % 190, i % 390, 10, 10);
                pdf.Save(src);
            }
            OnUi(async () =>
            {
                var doc = await Pdf.Open(src);
                var window = Activator.CreateInstance(typeof(PdfRedactWindow), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { src }, null)!;
                typeof(PdfRedactWindow).GetField("doc", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, doc);
                typeof(PdfRedactWindow).GetField("count", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, 2);
                var a = (Task)Call(typeof(PdfRedactWindow), window, "Show", 2)!;
                var b = (Task)Call(typeof(PdfRedactWindow), window, "Show", 1)!;
                await Task.WhenAll(a, b);
                var image = (Image)typeof(PdfRedactWindow).GetField("page", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
                var bmp = (System.Windows.Media.Imaging.BitmapSource)image.Source;
                Require(bmp.PixelWidth > bmp.PixelHeight, "página 2 apareceu enquanto tarjas eram atribuídas à página 1");
                return true;
            });
        });
        Test("tarjar bloqueia marcação enquanto carrega a página", () =>
        {
            var src = Path.Combine(Paths.Data, "navegacao.pdf");
            OnUi(async () =>
            {
                var window = Activator.CreateInstance(typeof(PdfRedactWindow), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { src }, null)!;
                typeof(PdfRedactWindow).GetField("doc", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, await Pdf.Open(src));
                typeof(PdfRedactWindow).GetField("count", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, 2);
                await (Task)Call(typeof(PdfRedactWindow), window, "Show", 1)!;
                var loading = (Task)Call(typeof(PdfRedactWindow), window, "Show", 2)!;
                var layer = (System.Windows.Controls.Canvas)typeof(PdfRedactWindow).GetField("layer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
                bool accepted = layer.IsHitTestVisible;
                await loading;
                Require(!accepted && layer.IsHitTestVisible, "página antiga aceitava marcações durante a troca");
                return true;
            });
        });
        Test("editor exporta anotações na posição correta em português e árabe", () =>
        {
            var previous = Config.Now.Language;
            try
            {
                foreach (var language in new[] { "pt-BR", "ar" })
                {
                    Config.Now.Language = language;
                    var window = (Window)Activator.CreateInstance(typeof(ImageEditor), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { Path.Combine(Paths.Data, "foto.PNG"), false }, null)!;
                    var ink = (Canvas)typeof(ImageEditor).GetField("ink", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
                    var mark = new System.Windows.Shapes.Rectangle { Width = 8, Height = 8, Fill = System.Windows.Media.Brushes.Red };
                    Canvas.SetLeft(mark, 4); Canvas.SetTop(mark, 5); ink.Children.Add(mark);
                    var visual = (FrameworkElement)window.Content; visual.Measure(new Size(1180, 800)); visual.Arrange(new Rect(0, 0, 1180, 800)); visual.UpdateLayout();
                    var dst = Path.Combine(Paths.Data, "camada-" + language + ".png"); Call(typeof(ImageEditor), window, "SaveLayer", dst);
                    using var image = new ImageMagick.MagickImage(dst);
                    var pixel = image.GetPixels().GetPixel(6, 7).ToColor()!;
                    Require(image.Width == 32 && image.Height == 24 && pixel.R > 200 && pixel.G < 30 && pixel.A > 200, "posição ou transparência errada: " + language);
                }
            }
            finally { Config.Now.Language = previous; }
        });
        Test("nomes longos e arquivo somente leitura preservam original", () =>
        {
            var dir = Paths.Data;
            while (dir.Length < 270) dir = Path.Combine(dir, "pasta com espaço e acento ção");
            Directory.CreateDirectory(dir);
            var src = Path.Combine(dir, "coração 🍊 FOTO.PNG");
            using (var image = new ImageMagick.MagickImage(ImageMagick.MagickColors.Green, 27, 19)) using (var stream = File.Create(src)) image.Write(stream, ImageMagick.MagickFormat.Png);
            var bytes = File.ReadAllBytes(src); File.SetAttributes(src, FileAttributes.ReadOnly);
            try
            {
                var dst = Images.Convert(src, "jpg"); using var image = Images.Load(dst);
                Require(image.Width == 27 && image.Height == 19 && File.ReadAllBytes(src).SequenceEqual(bytes), "dimensão ou original alterado");
            }
            finally { File.SetAttributes(src, FileAttributes.Normal); }
        });
        Test("janela de tarjas cabe na área útil da tela", () =>
        {
            var window = (Window)Activator.CreateInstance(typeof(PdfRedactWindow), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { "teste.pdf" }, null)!;
            Require(window.Height <= SystemParameters.WorkArea.Height, $"janela: {window.Height}; tela útil: {SystemParameters.WorkArea.Height}");
        });
        Test("lote de PDFs com senhas diferentes conclui sem repetir os já abertos", () =>
        {
            var plain = Path.Combine(Paths.Data, "senhas-diferentes.pdf");
            using (var document = new PdfSharp.Pdf.PdfDocument()) { document.AddPage(); document.Save(plain); }
            var a = PdfExtras.Protect(plain, new P { ["senha"] = "senha-um" }).GetAwaiter().GetResult()!;
            var b = PdfExtras.Protect(plain, new P { ["senha"] = "senha-dois" }).GetAwaiter().GetResult()!;
            int prompts = 0;
            Form.TestAnswer = _ => ++prompts switch { 1 => new P { ["senha"] = "senha-um" }, 2 => new P { ["senha"] = "senha-dois" }, _ => null };
            string? tmp = null;
            try
            {
                var unlocked = OnUi(() => (Task<(string[] files, string? tmp)>)Call(typeof(App), null, "UnlockPdfs", (object)new[] { a, b })!); tmp = unlocked.tmp;
                Require(prompts == 2 && unlocked.files.Distinct().Count() == 2 && unlocked.files.All(f => !Qpdf.NeedsPassword(f)), "senhas aceitas foram pedidas novamente");
            }
            finally { Form.TestAnswer = null; if (tmp != null) Paths.TryDelete(tmp); }
        });
        Test("legendas dos ajustes do editor seguem os 13 idiomas", () =>
        {
            var previous = Config.Now.Language;
            try
            {
                foreach (var language in Tr.Languages.Where(l => l.Code != "auto"))
                {
                    Config.Now.Language = language.Code;
                    var editor = (Window)Activator.CreateInstance(typeof(ImageEditor), BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { Path.Combine(Paths.Data, "foto.PNG"), false }, null)!;
                    Call(typeof(ImageEditor), editor, "SetTool", Enum.Parse(typeof(ImageEditor).GetNestedType("Tool", BindingFlags.NonPublic)!, "Adjust"));
                    Require(Logical(editor).OfType<TextBlock>().Any(t => t.Text.StartsWith(Tr.T("Brilho") + ":")), "legenda fora do idioma " + language.Code);
                }
            }
            finally { Config.Now.Language = previous; }
        });
        Config.Override(saved);
        File.WriteAllLines(report, lines);
        return lines.Count(l => l.StartsWith("ERRO"));
    }

    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    static (string url, Task done) Serve(string filename, string content, int length)
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); listener.Start();
        var url = "http://127.0.0.1:" + ((System.Net.IPEndPoint)listener.LocalEndpoint).Port + "/teste";
        var done = Task.Run(async () =>
        {
            try
            {
                using var client = await listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, leaveOpen: true);
                while (await reader.ReadLineAsync() is { Length: > 0 }) { }
                var response = System.Text.Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {length}\r\nContent-Disposition: attachment; filename=\"{filename}\"\r\nConnection: close\r\n\r\n{content}");
                await stream.WriteAsync(response);
            }
            finally { listener.Stop(); }
        });
        return (url, done);
    }
    internal static IEnumerable<DependencyObject> Logical(DependencyObject root)
    {
        yield return root;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var item in Logical(child)) yield return item;
    }
    internal static T OnUi<T>(Func<Task<T>> make)
    {
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        var previous = System.Threading.SynchronizationContext.Current;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(dispatcher));
        try
        {
            var task = make();
            if (!task.IsCompleted)
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                _ = task.ContinueWith(_ => dispatcher.BeginInvoke(() => frame.Continue = false), TaskScheduler.Default);
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
            return task.GetAwaiter().GetResult();
        }
        finally { System.Threading.SynchronizationContext.SetSynchronizationContext(previous); }
    }
    internal static object? Call(Type type, object? instance, string name, params object?[] args) =>
        type.GetMethod(name, BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(instance, args);
}
