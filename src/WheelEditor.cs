using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Mexerica;

/// A roda de verdade, dentro das configurações: mesmo tamanho, mesmas cores (tema e opacidade) e mesma arrumação
/// da roda que abre no arrasto. A pessoa arrasta cada fatia para o lugar que quiser; arrastar para a caixa
/// "Escondidas" tira a fatia da roda, e de lá de volta põe onde soltar. Botão direito também esconde ou mostra.
sealed class WheelEditor : Canvas
{
    const double W = 640, D = WheelWindow.D, R1 = WheelWindow.R1, TrayGap = 14, ChipH = 28;
    double R2 = 205;
    internal double Cx => W / 2;
    internal double Cy => D / 2;
    double TrayTop => D + TrayGap;

    public List<string> Shown { get; private set; } = new();
    public List<string> Hidden { get; private set; } = new();
    /// Avisado quando a pessoa solta uma fatia num lugar novo (ou esconde/mostra uma).
    public event Action? Changed;

    Dictionary<string, string> subs = new();
    Mode mode = Mode.Convert;
    int face;
    int hover = -1;

    // Arrasto em andamento.
    string? drag, pressed;
    List<string> baseShown = new(), baseHidden = new();
    Point downAt, mouse;
    bool dragging;
    int arrowDown; // seta de virar o lado apertada (-1, 1) ou 0
    readonly List<(Rect rect, string label)> chips = new();
    readonly DispatcherTimer flip = new() { Interval = TimeSpan.FromMilliseconds(550) };
    int flipDir;

    public WheelEditor()
    {
        Width = W; Height = D + TrayGap + 96;
        Background = Brushes.Transparent; // recebe o mouse no canvas inteiro
        Focusable = true; FocusVisualStyle = null;
        MouseLeftButtonDown += (_, e) => { Focus(); if (Press(e.GetPosition(this))) { CaptureMouse(); e.Handled = true; } };
        MouseMove += (_, e) => MoveTo(e.GetPosition(this), e.LeftButton == MouseButtonState.Pressed);
        MouseLeftButtonUp += (_, e) => Release(e.GetPosition(this));
        MouseRightButtonUp += OnRight;
        MouseLeave += (_, _) => { if (!dragging && hover >= 0) { hover = -1; Render(); } };
        LostMouseCapture += (_, _) => { if (dragging) Cancel(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape && dragging) { e.Handled = true; Cancel(); } };
        flip.Tick += (_, _) => { if (dragging && flipDir != 0) { Flip(flipDir); Follow(mouse); } };
    }

    public void Load(Mode mode, List<string> shown, List<string> hidden, Dictionary<string, string> subs)
    {
        this.mode = mode; this.subs = subs;
        Shown = shown.ToList(); Hidden = hidden.ToList();
        face = 0; hover = -1; dragging = false; drag = pressed = null;
        Render();
    }

    /// Redesenha com o tema e a opacidade de agora.
    public void Refresh() => Render();

    /// Esconde ou mostra uma fatia (botão direito; também usado nos testes).
    public void Toggle(string label)
    {
        if (Shown.Remove(label)) Hidden.Add(label);
        else if (Hidden.Remove(label)) Shown.Add(label);
        else return;
        face = Math.Min(face, Faces - 1);
        Render();
        Changed?.Invoke();
    }

    int Faces => Math.Max(1, (Shown.Count + WheelWindow.PerFace - 1) / WheelWindow.PerFace);
    List<string> FaceItems => Shown.Skip(face * WheelWindow.PerFace).Take(WheelWindow.PerFace).ToList();
    internal int Face => face;

    void Flip(int d)
    {
        int faces = Faces + (dragging && drag != null && !FaceItems.Contains(drag) && Shown.Count % WheelWindow.PerFace == 0 ? 1 : 0);
        if (faces < 2) return;
        face = ((face + d) % faces + faces) % faces;
        hover = -1;
        Render();
    }

    // ---------- Onde está o mouse ----------

    /// Fatia sob o ponto, na face à mostra (índice dentro da face), ou -1.
    int SliceAt(Point p, int n)
    {
        double dx = p.X - Cx, dy = p.Y - Cy, dist = Math.Sqrt(dx * dx + dy * dy);
        if (n <= 0 || dist < R1 || dist > R2 + 20) return -1;
        double span = 360.0 / n, ang = Math.Atan2(dy, dx) * 180 / Math.PI;
        return (int)(((ang + 90 + span / 2) % 360 + 360) % 360 / span) % n;
    }

    /// Centro da fatia i (na face à mostra), para os testes.
    internal Point SliceCenter(int i)
    {
        int n = FaceItems.Count; double a = (-90 + i * 360.0 / n) * Math.PI / 180, r = (R1 + R2) / 2;
        return new(Cx + r * Math.Cos(a), Cy + r * Math.Sin(a));
    }
    internal Point TrayPoint => new(W / 2, TrayTop + 44);

    bool InTray(Point p) => p.Y >= TrayTop - 2;
    bool OnWheel(Point p) { double dx = p.X - Cx, dy = p.Y - Cy; return dx * dx + dy * dy <= (R2 + 20) * (R2 + 20); }
    Point ArrowCenter(int d) => new(Cx + d * (W / 2 - 30), Cy);
    bool ArrowsVisible => Faces > 1 || (dragging && Shown.Count >= WheelWindow.PerFace);
    int ArrowAt(Point p)
    {
        if (!ArrowsVisible) return 0;
        foreach (var d in new[] { -1, 1 })
            if ((p - ArrowCenter(d)).Length <= 24) return d;
        return 0;
    }
    string? ChipAt(Point p) => chips.FirstOrDefault(c => c.rect.Contains(p)).label;

    // ---------- Mouse ----------

    /// Botão apertado neste ponto. Devolve true se pegou uma fatia, uma ficha ou uma seta.
    internal bool Press(Point p)
    {
        arrowDown = ArrowAt(p);
        pressed = null;
        if (arrowDown == 0)
        {
            var items = FaceItems;
            int i = SliceAt(p, items.Count);
            pressed = i >= 0 ? items[i] : ChipAt(p);
        }
        if (pressed == null && arrowDown == 0) return false;
        downAt = p;
        return true;
    }

    internal void MoveTo(Point p, bool buttonDown)
    {
        mouse = p;
        if (!dragging && pressed != null && buttonDown && (p - downAt).Length > 4)
        {
            dragging = true; drag = pressed;
            baseShown = Shown.ToList(); baseHidden = Hidden.ToList();
            hover = -1;
        }
        if (dragging) { Follow(p); return; }
        var items = FaceItems;
        int h = SliceAt(p, items.Count);
        Cursor = h >= 0 || ChipAt(p) != null || ArrowAt(p) != 0 ? Cursors.Hand : null;
        if (h != hover) { hover = h; Render(); }
    }

    /// Durante o arrasto: põe a fatia onde o mouse está, já mostrando como a roda fica.
    void Follow(Point p)
    {
        if (drag == null) return;
        Cursor = Cursors.SizeAll;
        var shown = Shown; var hidden = Hidden;
        int arrow = ArrowAt(p);
        if (arrow != flipDir) { flipDir = arrow; flip.Stop(); if (arrow != 0) flip.Start(); }
        if (arrow == 0 && InTray(p))
        {
            if (!Hidden.Contains(drag))
            {
                shown = Shown.Where(l => l != drag).ToList();
                hidden = baseHidden.Where(l => l != drag).ToList();
                // Volta para o lugar de onde veio, se veio da caixa; senão, vai para o fim.
                int was = baseHidden.IndexOf(drag);
                if (was >= 0) hidden.Insert(Math.Min(was, hidden.Count), drag); else hidden.Add(drag);
            }
        }
        else if (arrow == 0 && OnWheel(p))
        {
            var items = FaceItems;
            int n = items.Contains(drag) ? items.Count : Math.Min(items.Count + 1, WheelWindow.PerFace);
            int i = SliceAt(p, n);
            if (i >= 0)
            {
                shown = Shown.Where(l => l != drag).ToList();
                shown.Insert(Math.Min(face * WheelWindow.PerFace + i, shown.Count), drag);
                hidden = Hidden.Where(l => l != drag).ToList();
            }
        }
        if (!shown.SequenceEqual(Shown) || !hidden.SequenceEqual(Hidden))
        {
            Shown = shown; Hidden = hidden;
            face = Math.Min(face, Faces - 1);
        }
        Render();
    }

    internal void Release(Point p)
    {
        bool wasDragging = dragging;
        dragging = false; drag = null; pressed = null; flip.Stop(); flipDir = 0;
        int arrow = arrowDown; arrowDown = 0;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = null;
        if (wasDragging)
        {
            Render();
            if (!Shown.SequenceEqual(baseShown) || !Hidden.SequenceEqual(baseHidden)) Changed?.Invoke();
            return;
        }
        if (arrow != 0 && ArrowAt(p) == arrow) Flip(arrow);
    }

    void OnRight(object s, MouseButtonEventArgs e)
    {
        if (dragging) return;
        var p = e.GetPosition(this);
        var items = FaceItems;
        int i = SliceAt(p, items.Count);
        var label = i >= 0 ? items[i] : ChipAt(p);
        if (label == null) return;
        e.Handled = true;
        hover = -1;
        Toggle(label);
    }

    void Cancel()
    {
        if (!dragging) return;
        dragging = false; drag = null; pressed = null; flip.Stop(); flipDir = 0; arrowDown = 0;
        Shown = baseShown.ToList(); Hidden = baseHidden.ToList();
        face = Math.Min(face, Faces - 1);
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = null;
        Render();
    }

    // ---------- Desenho (as medidas são as de WheelWindow.Layout) ----------

    void Render()
    {
        Children.Clear();
        chips.Clear();
        var (fill, stroke, dim, fg) = WheelWindow.Palette();
        var accent = WheelWindow.accent[mode];
        var accentBrush = new SolidColorBrush(accent);
        var items = FaceItems;
        int n = items.Count;
        R2 = n <= 8 ? 205 : 245;

        // Palco: faz as vezes da área de trabalho atrás da roda.
        Children.Add(new Rectangle { Width = W, Height = D, RadiusX = 14, RadiusY = 14, Fill = Ui.Stage });

        if (n == 0)
        {
            var empty = new Ellipse { Width = 2 * R2, Height = 2 * R2, Stroke = stroke, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 4 } };
            SetLeft(empty, Cx - R2); SetTop(empty, Cy - R2);
            Children.Add(empty);
        }
        double span = n == 0 ? 360 : 360.0 / n, gap = n == 1 ? 0.6 : 1.1;
        double r = n <= 2 ? (R1 + R2) / 2 : (R1 + R2) / 2 + (n > 8 ? 12 : 4);
        double labelW = n <= 3 ? 120 : Math.Min(112, r * span * Math.PI / 180 - 8);
        for (int i = 0; i < n; i++)
        {
            double mid = -90 + i * span;
            bool isDrag = dragging && items[i] == drag;
            Children.Add(new Path
            {
                Data = WheelWindow.Segment(Cx, Cy, R1, R2, mid - span / 2 + gap, mid + span / 2 - gap),
                Fill = isDrag ? new SolidColorBrush(Color.FromArgb(245, accent.R, accent.G, accent.B)) : fill,
                Stroke = isDrag ? fg : i == hover ? accentBrush : stroke,
                StrokeThickness = i == hover && !isDrag ? 2 : 1,
            });
            var label = SliceLabel(items[i], labelW, n, fg, dim);
            double a = mid * Math.PI / 180;
            label.Measure(new Size(labelW, 60));
            SetLeft(label, Cx + r * Math.Cos(a) - labelW / 2);
            SetTop(label, Cy + r * Math.Sin(a) - label.DesiredSize.Height / 2);
            Children.Add(label);
        }

        // Centro: nome da roda e lado, como na roda de verdade.
        var disc = new Ellipse { Width = 2 * R1 - 8, Height = 2 * R1 - 8, Fill = fill, Stroke = stroke, StrokeThickness = 1 };
        SetLeft(disc, Cx - disc.Width / 2); SetTop(disc, Cy - disc.Height / 2);
        Children.Add(disc);
        var center = new StackPanel { Width = 2 * R1 - 26, IsHitTestVisible = false };
        center.Children.Add(new TextBlock { Text = Tr.T(WheelWindow.names[mode]), Foreground = accentBrush, FontWeight = FontWeights.SemiBold, FontSize = 14, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        int faces = Faces;
        var info = n == 0 ? Tr.T("Arraste para cá") : faces > 1 ? Tr.T($"Lado {face + 1} de {faces}") : Tr.T($"{Shown.Count} fatias");
        center.Children.Add(new TextBlock { Text = info, Foreground = dim, FontSize = 10.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        center.Measure(new Size(center.Width, 80));
        SetLeft(center, Cx - center.Width / 2); SetTop(center, Cy - center.DesiredSize.Height / 2);
        Children.Add(center);

        // Setas para virar o lado (com mais de 12 fatias, ou durante o arrasto, para levar a fatia ao outro lado).
        if (ArrowsVisible)
            foreach (var d in new[] { -1, 1 })
            {
                var c = ArrowCenter(d);
                bool hot = dragging && flipDir == d;
                var b = new Border
                {
                    Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = hot ? accentBrush : Ui.Panel,
                    BorderBrush = Ui.Line, BorderThickness = new Thickness(1), IsHitTestVisible = false,
                    Child = new TextBlock { Text = d < 0 ? "" : "", FontFamily = Ui.Icons, FontSize = 14, Foreground = hot ? Ui.Ink : Ui.Fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                };
                SetLeft(b, c.X - 20); SetTop(b, c.Y - 20);
                Children.Add(b);
            }

        RenderTray(accentBrush);

        if (dragging && drag != null)
        {
            var ghost = new Border
            {
                Background = accentBrush, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 4, 12, 5), Opacity = 0.94,
                IsHitTestVisible = false, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.5 },
                Child = new TextBlock { Text = Tr.T(drag), Foreground = Ui.Ink, FontWeight = FontWeights.SemiBold },
            };
            SetLeft(ghost, mouse.X + 12); SetTop(ghost, mouse.Y + 6);
            Children.Add(ghost);
        }
    }

    FrameworkElement SliceLabel(string l, double width, int n, Brush fg, Brush dim)
    {
        var label = new StackPanel { Width = width, IsHitTestVisible = false };
        var shown = Tr.T(l);
        double fs = shown.Length <= 5 ? 19 : shown.Length <= 8 ? 14.5 : 13;
        if (n > 8) fs = Math.Min(fs, shown.Length <= 5 ? 16 : 13);
        label.Children.Add(new TextBlock
        {
            Text = shown, Foreground = fg, FontWeight = FontWeights.SemiBold, FontSize = fs,
            TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (subs.TryGetValue(l, out var sub) && sub.Length > 0)
            label.Children.Add(new TextBlock { Text = Tr.T(sub), Foreground = dim, FontSize = n > 8 ? 9.5 : 10.5, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return label;
    }

    void RenderTray(Brush accentBrush)
    {
        const double pad = 14, top = 36, gapX = 8, gapY = 8;
        bool target = dragging && drag != null && Hidden.Contains(drag);
        // Fichas: arruma em linhas, quebrando quando não cabe.
        var placed = new List<(FrameworkElement chip, double x, double y, string label)>();
        double x = pad, y = top;
        foreach (var l in Hidden)
        {
            bool isDrag = dragging && l == drag;
            var chip = new Border
            {
                Height = ChipH, CornerRadius = new CornerRadius(ChipH / 2), Padding = new Thickness(12, 0, 12, 0),
                Background = isDrag ? accentBrush : Ui.Panel, BorderBrush = isDrag ? Ui.Fg : Ui.Line, BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Child = new TextBlock { Text = Tr.T(l), Foreground = isDrag ? Ui.Ink : Ui.Fg, VerticalAlignment = VerticalAlignment.Center, FontWeight = isDrag ? FontWeights.SemiBold : FontWeights.Normal },
            };
            chip.Measure(new Size(W, ChipH));
            double w = Math.Min(chip.DesiredSize.Width, W - 2 * pad);
            if (x + w > W - pad && x > pad) { x = pad; y += ChipH + gapY; }
            placed.Add((chip, x, y, l));
            x += w + gapX;
        }
        double h = Math.Max(96, (Hidden.Count == 0 ? top + ChipH : y + ChipH) + pad);
        var box = new Rectangle
        {
            Width = W, Height = h, RadiusX = 14, RadiusY = 14, Fill = Ui.CardBg,
            Stroke = target ? accentBrush : Ui.Line, StrokeThickness = target ? 1.6 : 1, StrokeDashArray = new DoubleCollection { 5, 4 },
        };
        SetLeft(box, 0); SetTop(box, TrayTop);
        Children.Add(box);
        var head = new TextBlock { Text = Tr.T("Escondidas"), Foreground = Ui.Fg, FontWeight = FontWeights.SemiBold, IsHitTestVisible = false };
        SetLeft(head, pad); SetTop(head, TrayTop + 10);
        Children.Add(head);
        if (Hidden.Count == 0)
        {
            var tip = new TextBlock { Text = Tr.T("Arraste para cá o que você não usa."), Foreground = Ui.Dim, IsHitTestVisible = false };
            SetLeft(tip, pad); SetTop(tip, TrayTop + top + 4);
            Children.Add(tip);
        }
        foreach (var (chip, cx, cy, l) in placed)
        {
            SetLeft(chip, cx); SetTop(chip, TrayTop + cy);
            Children.Add(chip);
            chips.Add((new Rect(cx, TrayTop + cy, chip.DesiredSize.Width, ChipH), l));
        }
        Height = TrayTop + h + 2;
    }
}
