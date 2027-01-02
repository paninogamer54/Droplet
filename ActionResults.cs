// Come si vedono nella chat le azioni: i file trovati o creati, la conferma prima di rinominare e l'annulla.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class NotchWindow
{
    static readonly Brush Quiet_ = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA));

    // Clic: apre. Trascinando si porta dove vuoi
    UIElement FileRow(string path)
    {
        var name = System.IO.Path.GetFileName(path); var g = new Grid { Height = 44 };
        g.Children.Add(new Image { Source = Native.Thumbnail(path, 64), Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(9, 0, 0, 0) });
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(47, 0, 10, 1) }; string when = ""; try { when = " · " + System.IO.File.GetLastWriteTime(path).ToString("d MMM yyyy", Lang.Culture); } catch { }
        s.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        s.Children.Add(new TextBlock { Text = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path)) + when, FontSize = 11.5, Foreground = Quiet_, TextTrimming = TextTrimming.CharacterEllipsis }); g.Children.Add(s);
        var card = (Brush)host.FindResource("Card"); var b = new Border { Child = g, CornerRadius = new CornerRadius(12), Background = card, Margin = new Thickness(0, 6, 0, 0), Cursor = Cursors.Hand, ToolTip = path + Lang.T("\nClic: apri   Trascina: portalo dove vuoi", "\nClick: open   Drag: drop it anywhere") + (System.IO.File.Exists(path) ? Lang.T(". È anche nel ripiano", ". It's on the shelf too") : "") };
        b.MouseEnter += delegate { b.Background = new SolidColorBrush(Color.FromArgb(0x2C, 0xFF, 0xFF, 0xFF)); }; b.MouseLeave += delegate { b.Background = card; };
        Takeable(b, path); return b;
    }
    void Takeable(Border b, string path)
    {
        Point down = new Point(); bool armed = false;
        b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; down = e.GetPosition(this); armed = true; };
        b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; if (!armed) return; armed = false; try { launch(path, ""); } catch { Fail(Lang.T("Non si apre", "Can't open it")); } };
        b.MouseMove += delegate(object o, MouseEventArgs e)
        {
            if (!armed || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - down).Length < 6) return;
            armed = false; draggingOut = true;
            try { DragDrop.DoDragDrop(b, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy); } catch { } finally { draggingOut = false; }
            if (chatting && !IsActive) StopChat(false);
        };
    }

    Action undoLast; // annulla l'ultima cosa fatta, se si puo'
    UIElement UndoLink(Turn t)
    {
        var u = new TextBlock { Text = Lang.T("Annulla", "Undo"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Amber), HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 44, 0), ToolTip = Lang.T("Rimetti tutto com'era (Ctrl+Z)", "Put everything back (Ctrl+Z)") };
        Action undo = delegate { if (t.Undo == null) return; var back = t.Undo; t.Undo = null; back(); u.Text = Lang.T("Annullato", "Undone"); u.Foreground = Quiet_; u.Cursor = Cursors.Arrow; }; undoLast = undo;
        u.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; undo(); };
        return u;
    }

    Button planYes;
    void BuildPlan()
    {
        var yes = planYes = DropButton(Lang.T("Rinomina", "Rename")); yes.Click += delegate { if (plan != null) plan.Answer.TrySetResult(true); }; Lit(yes, true, false); yes.ToolTip = Lang.T("Invio", "Enter");
        var no = DropButton("No"); Lit(no, false, false); no.Margin = new Thickness(8, 0, 0, 0); no.Click += delegate { if (plan != null) plan.Answer.TrySetResult(false); }; no.ToolTip = "Esc";
        F<StackPanel>("PlanEnd").Children.Add(yes); F<StackPanel>("PlanEnd").Children.Add(no);
    }

    void ShowPlan(Plan_ p)
    {
        plan = p; if (p != null) ((TextBlock)planYes.Content).Text = p.Verb; var rows = F<StackPanel>("PlanRows");
        if (p != null)
        {
            rows.Children.Clear(); int max = p.Moves.Count > 6 ? 5 : 6;
            for (int i = 0; i < p.Moves.Count && i < max; i++)
            {
                var g = new Grid { Height = 25 }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
                var a = new TextBlock { Text = System.IO.Path.GetFileName(p.Moves[i][0]), FontSize = 12.5, Foreground = Quiet_, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                var m = new TextBlock { Text = "→", FontSize = 12.5, Foreground = Quiet_, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(m, 1);
                var b = new TextBlock { Text = System.IO.Path.GetFileName(p.Moves[i][1]), FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, ToolTip = System.IO.Path.GetFileName(p.Moves[i][1]) }; Grid.SetColumn(b, 2);
                g.Children.Add(a); g.Children.Add(m); g.Children.Add(b); rows.Children.Add(g);
            }
            if (p.Moves.Count > max) { var all = new List<string>(); foreach (var m in p.Moves) all.Add(System.IO.Path.GetFileName(m[0]) + "  →  " + System.IO.Path.GetFileName(m[1])); rows.Children.Add(new TextBlock { Text = Lang.T("e altri ", "and ") + (p.Moves.Count - max) + Lang.T(": passa qui il mouse per vederli", " more: hover here to see them"), FontSize = 12, Foreground = new SolidColorBrush(Lagoon), Margin = new Thickness(0, 4, 0, 0), ToolTip = string.Join("\n", all) }); }
        }
        RefreshAi(); RefreshCompact(); if (chatting) Retarget();
    }
}
