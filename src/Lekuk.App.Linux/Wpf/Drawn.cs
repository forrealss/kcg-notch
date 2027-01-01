using System.Windows.Automation.Peers;
using System.Windows;
using System.Windows.Input;

namespace Lekuk.App.Ui;

/// <summary>Elemen yang menggambar dirinya sendiri.</summary>
public abstract class DrawnElement : Avalonia.Controls.Control
{
    public double ActualWidth => Bounds.Width;
    public double ActualHeight => Bounds.Height;
    public Size RenderSize => Bounds.Size;
    public Visibility Visibility { get => IsVisible ? Visibility.Visible : Visibility.Collapsed; set => IsVisible = value == Visibility.Visible; }

    private readonly List<(IBrush? Fill, IBrush? Line, Rect Area)> _painted = [];
    public sealed override void Render(Avalonia.Media.DrawingContext context) { _painted.Clear(); using var dc = new DrawingContext(context) { Painted = _painted }; OnRender(dc); ClickArea.Later(); }
    /// <summary>Kotak yang digambari terakhir kali; kosong bila tidak ada.</summary>
    internal Rect Painted(byte least)
    {
        Rect all = default;
        foreach (var (fill, line, area) in _painted) if (area.Width > 0 && area.Height > 0 && (ClickArea.Seen(fill, least) || ClickArea.Seen(line, least))) all = all.Width > 0 ? all.Union(area) : area;
        return all;
    }
    protected virtual void OnRender(DrawingContext dc) { }
    protected virtual void OnRenderSizeChanged(SizeChangedInfo info) { }
    protected virtual void OnPropertyChanged(DependencyPropertyChangedEventArgs e) { }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty && change is AvaloniaPropertyChangedEventArgs<Rect> b && b.OldValue.Value.Size != b.NewValue.Value.Size)
        {
            OnRenderSizeChanged(new(b.OldValue.Value.Size, b.NewValue.Value.Size));
            InvalidateVisual();
        }
        OnPropertyChanged(new DependencyPropertyChangedEventArgs(change.Property, change.OldValue, change.NewValue));
    }

    /// <summary>Anak yang ikut digambar, dipasang dari kode.</summary>
    protected void AddVisualChild(Visual child) => VisualChildren.Add(child);
    protected void AddLogicalChild(object child) { }
    public object? TryFindResource(object key) => ElementNames.Find(this, key);
    public object FindResource(object key) => TryFindResource(key) ?? throw new KeyNotFoundException(key.ToString());
}

/// <summary>Sama dengan <see cref="DrawnElement"/>, ditambah warna teks dan tanggapan mouse.</summary>
public abstract class DrawnControl : DrawnElement
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty = Avalonia.Controls.Documents.TextElement.ForegroundProperty.AddOwner<DrawnControl>();
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected virtual void OnMouseEnter(MouseEventArgs e) { }
    protected virtual void OnMouseLeave(MouseEventArgs e) { }
    protected override void OnPointerEntered(Avalonia.Input.PointerEventArgs e) { base.OnPointerEntered(e); OnMouseEnter(new(e)); }
    protected override void OnPointerExited(Avalonia.Input.PointerEventArgs e) { base.OnPointerExited(e); OnMouseLeave(new(e)); }
}
