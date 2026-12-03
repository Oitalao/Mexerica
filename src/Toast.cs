using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Mexerica;

/// Aviso no canto da tela, com barra de progresso e cancelar durante o trabalho.
/// Clicar no aviso pronto abre a pasta com o resultado selecionado.
sealed class Toast : Window
{
    readonly TextBlock head, body, cancel, openLink, undoLink;
    readonly StackPanel links;
    Action? undoAction;
    readonly ProgressBar bar;
    readonly Border card;
    readonly DispatcherTimer timer = new();
    string? target;
    string[] carry = Array.Empty<string>(); // o que o aviso entrega ao ser arrastado
    Point pressed;
    bool pressing;
    Job? job;
    // Trabalhos em andamento, com o último texto de cada um: o aviso de um que acabou não apaga o do que continua.
    readonly System.Collections.Generic.List<(Job job, string title, string text)> running = new();

    public Toast()
    {
        Tr.Window(this);
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        Width = 360; SizeToContent = SizeToContent.Height;
        head = new TextBlock { Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        body = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxHeight = 64, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
        bar = new ProgressBar { Height = 4, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 9, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(0x3A, 0xA8, 0xFF)), Background = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), BorderThickness = new Thickness(0), Visibility = Visibility.Collapsed };
        cancel = new TextBlock { Text = Tr.T("Cancelar"), Foreground = new SolidColorBrush(Color.FromRgb(0x3A, 0xA8, 0xFF)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand, Visibility = Visibility.Collapsed };
        cancel.MouseLeftButtonUp += (_, e) => { e.Handled = true; job?.Cts.Cancel(); head.Text = Tr.T("Cancelando…"); };
        TextBlock Link(string t) => new() { Text = Tr.T(t), Foreground = new SolidColorBrush(Color.FromRgb(0x3A, 0xA8, 0xFF)), FontSize = 12, Margin = new Thickness(14, 0, 0, 0), Cursor = Cursors.Hand };
        openLink = Link("Abrir"); undoLink = Link("Desfazer");
        openLink.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (target != null) Open(target); Dismiss(); };
        undoLink.MouseLeftButtonUp += (_, e) => { e.Handled = true; var u = undoAction; undoAction = null; Dismiss(); u?.Invoke(); };
        links = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 7, 0, 0), Visibility = Visibility.Collapsed };
        links.Children.Add(openLink); links.Children.Add(undoLink);
        var st = new StackPanel(); st.Children.Add(head); st.Children.Add(body); st.Children.Add(bar); st.Children.Add(cancel); st.Children.Add(links);
        card = new Border
        {
            CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 12, 16, 13), Margin = new Thickness(8),
            Background = new SolidColorBrush(Color.FromArgb(242, 28, 28, 32)), BorderThickness = new Thickness(0, 0, 0, 3), Child = st,
            Cursor = Cursors.Hand,
        };
        Content = card;
        card.MouseLeftButtonUp += (_, _) => { pressing = false; if (job != null) return; OpenTarget(); Dismiss(); };
        // Arrastar o aviso pronto leva o arquivo novo para onde for solto (e-mail, navegador, outra pasta).
        card.MouseLeftButtonDown += (_, e) => { pressed = e.GetPosition(card); pressing = true; };
        card.MouseMove += (_, e) =>
        {
            if (!pressing || job != null || e.LeftButton != MouseButtonState.Pressed) return;
            if ((e.GetPosition(card) - pressed).Length < 6) return;
            pressing = false;
            var files = carry.Where(f => File.Exists(f) || Directory.Exists(f)).ToArray();
            if (files.Length == 0) return;
            timer.Stop();
            try { DragDrop.DoDragDrop(card, new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); }
            catch (Exception ex) { Log.Write("arrastar do aviso: " + ex.Message); }
            if (job == null) Dismiss(); // um trabalho que começou durante o arrasto continua com o aviso dele
        };
        timer.Tick += (_, _) => { timer.Stop(); Dismiss(); };
        SourceInitialized += (_, _) => Native.MakeToolWindow(new WindowInteropHelper(this).Handle, true);
        SizeChanged += (_, _) => Place();
    }

    Action? onClick;

    public void LanguageChanged() { Tr.Window(this); cancel.Text = Tr.T("Cancelar"); openLink.Text = Tr.T("Abrir"); undoLink.Text = Tr.T("Desfazer"); }

    /// Aviso de trabalho pronto com "Abrir" e, quando dá para voltar atrás, "Desfazer". Fica mais tempo na tela.
    public void Done(string title, string text, string path, Action? undo = null, string[]? all = null)
    {
        Show(title, text, path);
        carry = all is { Length: > 0 } ? all.Select(f => f.TrimEnd('\\')).ToArray() : new[] { path.TrimEnd('\\') };
        card.ToolTip = Tr.T("Clique para ver na pasta. Arraste para levar o arquivo a outro programa.");
        undoAction = undo;
        openLink.Visibility = File.Exists(path) || Directory.Exists(path) ? Visibility.Visible : Visibility.Collapsed;
        undoLink.Visibility = undo != null ? Visibility.Visible : Visibility.Collapsed;
        links.Visibility = Visibility.Visible;
        timer.Stop(); timer.Interval = TimeSpan.FromSeconds(undo != null ? 12 : 8); timer.Start();
    }

    static void Open(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { Reveal(path); }
    }

    /// Aviso que faz algo ao ser clicado (ex.: instalar a atualização).
    public void Show(string title, string text, Action click, int seconds = 12)
    {
        Show(title, text);
        onClick = click;
        timer.Stop(); timer.Interval = TimeSpan.FromSeconds(seconds); timer.Start();
    }

    public void Show(string title, string text, string? path = null, bool sticky = false, bool error = false)
    {
        head.Text = Tr.T(title); body.Text = Tr.T(text); target = path; onClick = null; undoAction = null; links.Visibility = Visibility.Collapsed;
        carry = Array.Empty<string>(); card.ToolTip = null; pressing = false;
        card.BorderBrush = new SolidColorBrush(error ? Color.FromRgb(0xF0, 0x4A, 0x4A) : sticky ? Color.FromRgb(0x3A, 0xA8, 0xFF) : Color.FromRgb(0xFF, 0x8A, 0x1F));
        if (!sticky) { job = null; bar.Visibility = cancel.Visibility = Visibility.Collapsed; }
        timer.Stop();
        if (!sticky) { timer.Interval = TimeSpan.FromSeconds(error ? 9 : 5); timer.Start(); }
        if (Form.Capture != null) { Form.Capture(this); return; }
        if (!IsVisible) Show();
        Place();
    }

    /// Fecha o aviso; se ainda há trabalho rodando, volta a mostrar o andamento dele (com o Cancelar).
    void Dismiss()
    {
        if (running.Count == 0) { Hide(); return; }
        var (j, title, text) = running[^1];
        Display(j, title, text);
    }

    /// Fecha o aviso deste trabalho; outro que ainda esteja rodando volta a aparecer, com o Cancelar.
    public void Close() => Dismiss();

    /// O trabalho terminou (ou foi cancelado): sai da lista dos que estão rodando.
    public void Finish(Job j) => running.RemoveAll(r => r.job == j);

    /// Mostra um trabalho em andamento com barra e cancelar.
    public void Track(Job j, string title, string text)
    {
        running.RemoveAll(r => r.job == j);
        running.Add((j, title, text));
        Display(j, title, text);
    }

    void Display(Job j, string title, string text)
    {
        job = j;
        Show(title, text, sticky: true);
        bar.Value = 0; bar.IsIndeterminate = true; bar.Visibility = Visibility.Visible; cancel.Visibility = Visibility.Visible;
        j.OnProgress = f => Dispatcher.BeginInvoke(() => { if (job != j) return; bar.IsIndeterminate = false; bar.Value = f; });
    }

    public void Status(Job j, string title, string text)
    {
        int at = running.FindIndex(r => r.job == j);
        if (at >= 0) running[at] = (j, title, text);
        if (job == j) { head.Text = Tr.T(title); body.Text = Tr.T(text); }
    }

    void Place()
    {
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - ActualWidth - 8;
        Top = wa.Bottom - ActualHeight - 8;
    }

    void OpenTarget()
    {
        if (onClick != null) { var a = onClick; onClick = null; a(); return; }
        if (target == null) return;
        Reveal(target);
    }

    public static void Reveal(string target)
    {
        try
        {
            if (File.Exists(target) || Directory.Exists(target))
                Process.Start("explorer.exe", $"/select,\"{target}\"");
        }
        catch { }
    }
}
