using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Lekuk.App.Ui;

// Isi panelnya; cara membukanya ada di Flyout.Open.cs.
public sealed partial class Flyout
{
    public void Title(string text)
    {
        var title = Make.Text(text, "Strong");
        (title.Margin, title.TextTrimming) = (new Thickness(8, 4, 8, 8), TextTrimming.CharacterEllipsis);
        Items.Add(title);
    }

    public void Note(string text)
    {
        var note = Make.Text(text, "Dim", 12.5);
        (note.TextWrapping, note.Margin) = (TextWrapping.Wrap, new Thickness(8, 2, 8, 8));
        Items.Add(note);
    }

    public void Line()
    {
        var line = new Border { Height = 1, Margin = new Thickness(8, 5, 8, 5) };
        line.SetResourceReference(Border.BackgroundProperty, "Track");
        Items.Add(line);
    }

    public void Rename(Button row, string label)
    {
        ((DockPanel)row.Content).Children.OfType<TextBlock>().Last().Text = label;
        AutomationProperties.SetName(row, label);
    }

    /// <summary>Keterangan redup di ujung kanan baris, misalnya pintasan keyboard.</summary>
    public void Hint(Button row, string text)
    {
        var hint = Make.Text(text, "Dim", 12);
        DockPanel.SetDock(hint, Dock.Right);
        ((DockPanel)row.Content).Children.Insert(0, hint);
    }

    /// <param name="keep">Panelnya tetap terbuka setelah diklik.</param>
    public Button Item(string icon, string label, Action run, bool keep = false)
    {
        var glyph = Make.Glyph(icon, 14);
        glyph.Width = 26;
        return Item(glyph, label, run, keep);
    }

    public Button Item(FrameworkElement icon, string label, Action run, bool keep = false)
    {
        var line = new DockPanel { Height = 32 };
        line.Children.Add(icon);
        line.Children.Add(new TextBlock { Text = label, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        Button button = null!;
        button = Make.Clickable(line, () =>
        {
            bool keyboard = button.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
            if (!keep) Close();
            run();
            if (keep && keyboard && !_panel.Children.Contains(button)) FocusFirst(); // isinya diganti dengan submenu
        }, "RowButton");
        button.Padding = new Thickness(4, 0, 4, 0);
        AutomationProperties.SetName(button, label);
        Items.Add(button);
        return button;
    }
}
