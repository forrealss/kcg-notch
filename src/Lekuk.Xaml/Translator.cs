using System.Xml.Linq;

namespace Lekuk.Xaml;

/// <summary>Menerjemahkan satu berkas XAML WPF ke XAML Avalonia. Hanya mengenal bagian yang dipakai KCG Notch; yang asing dianggap galat.</summary>
public sealed class Translator
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation", X = "http://schemas.microsoft.com/winfx/2006/xaml", Ava = "https://github.com/avaloniaui";

    /// <summary>Atribut tanpa padanan yang aman dilewati: fokusnya digambar Avalonia sendiri, dan sisanya hanya petunjuk untuk penggambar WPF.</summary>
    private static readonly HashSet<string> Dropped =
    [
        "FocusVisualStyle", "RecognizesAccessKey", "TextOptions.TextHintingMode", "VirtualizingPanel.VirtualizationMode", "ScrollViewer.CanContentScroll", "PanningMode",
        "IsMoveToPointEnabled", "ShutdownMode", "OverridesDefaultStyle", "SnapsToDevicePixels", "KeyboardNavigation.DirectionalNavigation", "LineStackingStrategy", "StrokeEndLineCap",
    ];

    private static readonly Dictionary<string, string> Renamed = new()
    {
        ["Style"] = "Theme", ["ToolTip"] = "ToolTip.Tip", ["StrokeStartLineCap"] = "StrokeLineCap", ["StrokeLineJoin"] = "StrokeJoin", ["ItemContainerStyle"] = "ItemContainerTheme",
        ["TextElement.Foreground"] = "Foreground", ["AllowDrop"] = "DragDrop.AllowDrop",
    };

    private static readonly Dictionary<(string, string), string> States = new()
    {
        [("IsMouseOver", "True")] = ":pointerover", [("IsPressed", "True")] = ":pressed", [("IsEnabled", "False")] = ":disabled", [("IsChecked", "True")] = ":checked", [("IsSelected", "True")] = ":selected",
        [("IsKeyboardFocused", "True")] = ":focus", [("IsKeyboardFocusWithin", "True")] = ":focus-within", [("Orientation", "Horizontal")] = ":horizontal", [("Text", "")] = ":empty", [("IsHighlighted", "True")] = ":pointerover",
    };

    /// <summary>Gaya yang ditulis tangan untuk Avalonia. Menggantikan gaya WPF yang kuncinya sama, di tempat yang sama; sisanya ditaruh paling awal.</summary>
    public XElement[] Handwritten { get; init; } = [];
    private XElement? ByHand(XElement style) => Handwritten.FirstOrDefault(h => Plain((string?)h.Attribute(X + "Key")) == Plain(KeyOf(style)));
    private static string Plain(string? key) => (key ?? "").Replace("{x:Type ", "").TrimEnd('}');
    public string File { get; init; } = "";

    public XDocument Translate(XDocument source)
    {
        var root = Element(source.Root!, null)!;
        var replaced = source.Descendants(Wpf + "Style").Select(KeyOf).Select(Plain).ToHashSet();
        root.AddFirst(Handwritten.Where(h => !replaced.Contains(Plain((string?)h.Attribute(X + "Key")))).Select(h => new XElement(h)));
        // Avalonia hanya menerima deklarasi ruang nama di elemen akar.
        root.Add(new XAttribute("xmlns", Ava.NamespaceName), new XAttribute(XNamespace.Xmlns + "wc", Controls.NamespaceName), new XAttribute(XNamespace.Xmlns + "ww", Windows.NamespaceName));
        if ((string?)root.Attribute(X + "Class") is { } type) Fields(root, type);
        return new(root);
    }

    /// <summary>Kelas yang punya versi sendiri di folder Wpf proyek Linux.</summary>
    private static readonly XNamespace Controls = "using:System.Windows.Controls", Windows = "using:System.Windows";
    private static XNamespace HomeOf(string name) => name.Split('.')[0] switch { "Grid" or "UserControl" or "TextBox" or "PasswordBox" => Controls, "Window" => Windows, _ => Ava };

    /// <summary>Anggota C# untuk yang bernama tetapi bukan kontrol, misalnya kuas dan kolom. Avalonia hanya membuatkannya untuk kontrol.</summary>
    public string Members { get; private set; } = "";
    private static readonly HashSet<string> Lists = ["ColumnDefinitions", "RowDefinitions", "GradientStops", "Children"];
    private static bool IsPart(string name) => name.EndsWith("Brush", StringComparison.Ordinal) || name.EndsWith("Transform", StringComparison.Ordinal) || name.EndsWith("Effect", StringComparison.Ordinal) || name is "ColumnDefinition" or "RowDefinition" or "GradientStop" or "TransformGroup";

    private void Fields(XElement root, string type)
    {
        var lines = new List<string>();
        foreach (var e in root.Descendants().Where(e => IsPart(e.Name.LocalName) && e.Attribute(X + "Name") is not null).ToArray())
        {
            string name = (string)e.Attribute(X + "Name")!;
            e.Attribute(X + "Name")!.Remove();
            lines.Add($"    private global::Avalonia.{SpaceOf(e.Name.LocalName)}.{e.Name.LocalName} {name} => field ??= {Path(e, root)};");
        }
        if (lines.Count == 0) return;
        int dot = type.LastIndexOf('.');
        Members = $"namespace {type[..dot]}\n{{\n    partial class {type[(dot + 1)..]}\n    {{\n    {string.Join("\n    ", lines)}\n    }}\n}}\n";
    }

    private static string SpaceOf(string name) => name.EndsWith("Definition", StringComparison.Ordinal) ? "Controls" : "Media";

    private string Path(XElement e, XElement root)
    {
        if (e == root) return "this";
        if (!IsPart(e.Name.LocalName))
        {
            if (e.Attribute(X + "Name") is null) e.Add(new XAttribute(X + "Name", "Pemilik" + ++_owners));
            return (string)e.Attribute(X + "Name")!;
        }
        var parent = e.Parent!;
        bool inside = parent.Name.LocalName.Contains('.');
        string property = inside ? parent.Name.LocalName.Split('.')[1] : parent.Name.LocalName == "TransformGroup" ? "Children" : "GradientStops";
        string at = Path(inside ? parent.Parent! : parent, root) + "." + property + (Lists.Contains(property) ? $"[{e.ElementsBeforeSelf().Count()}]" : "");
        return $"((global::Avalonia.{SpaceOf(e.Name.LocalName)}.{e.Name.LocalName}){at}!)";
    }

    private int _owners;

    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

    private Exception Unknown(XElement at, string what) => new NotSupportedException($"{File}: {what} pada <{at.Name.LocalName}> belum dikenal penerjemah XAML.");

    /// <summary>ButtonBase bernama Button di Avalonia, yang juga induk semua tombol lainnya.</summary>
    private static string Target(string type) => type.Replace("ButtonBase", "Button", StringComparison.Ordinal);
    private static string? KeyOf(XElement style) => (string?)style.Attribute(X + "Key") ?? (string?)style.Attribute("TargetType");

    private XElement? Element(XElement e, string? template)
    {
        string name = e.Name.LocalName;
        if (e.Name.Namespace == Wpf)
        {
            if (name == "Style") return ByHand(e) is { } hand ? new XElement(hand) : (string?)e.Attribute("TargetType") is null ? null : Theme(e);
            if (name == "ResourceDictionary" && (string?)e.Attribute("Source") is { } source) return new XElement(Ava + "ResourceInclude", new XAttribute("Source", "avares://kcgnotch/" + System.IO.Path.ChangeExtension(source, ".axaml")));
            if (name is "Style.Triggers" or "ControlTemplate.Triggers") return null; // sudah diambil Theme
            if (name == "ControlTemplate") return Template(e);
        }
        if (name == "ScrollViewer" && (string?)e.Attribute(X + "Name") == "PART_ContentHost") return TextHost(e);
        if (name == "Boolean") return new XElement(X + "Boolean", e.Attribute(X + "Key"), e.Value);
        if (name.EndsWith(".Style", StringComparison.Ordinal))
        {
            var theme = Theme(e.Elements().Single());
            return new XElement(HomeOf(name) + (name[..^5] + "Theme"), theme);
        }
        var made = new XElement((e.Name.Namespace == Wpf ? HomeOf(name) : e.Name.Namespace) + name switch { "Track.DecreaseRepeatButton" => "Track.DecreaseButton", "Track.IncreaseRepeatButton" => "Track.IncreaseButton", "DropShadowEffect" => "DropShadowDirectionEffect", _ => name });
        foreach (var a in e.Attributes()) Attribute(e, a, made);
        if (template is not null && name == "ContentPresenter")
        {
            if (made.Attribute("Content") is null) made.Add(new XAttribute("Content", "{TemplateBinding Content}"), new XAttribute("ContentTemplate", "{TemplateBinding ContentTemplate}"));
            if (made.Attribute(X + "Name") is null) made.Add(new XAttribute(X + "Name", "PART_ContentPresenter"));
        }
        foreach (var node in e.Nodes())
            if (node is XElement child) { if (Element(child, template) is { } next) made.Add(next); }
            else if (node is XText text) made.Add(new XText(text.Value));
        // Di WPF teks yang belum diisi adalah "", bukan null.
        if (name == "TextBlock" && e.Attribute(X + "Name") is not null && e.Attribute("Text") is null && !e.Nodes().Any()) made.Add(new XAttribute("Text", ""));
        return made;
    }

    /// <summary>Tempat teks kolom ketik. Di WPF isinya diurus TextBox sendiri; di Avalonia harus ditulis di templatnya.</summary>
    private static XElement TextHost(XElement host)
    {
        var text = new XElement(Ava + "TextPresenter", new XAttribute(X + "Name", "PART_TextPresenter"), new XAttribute("Margin", "2,0"), new XAttribute("Text", "{TemplateBinding Text, Mode=TwoWay}"));
        foreach (string name in new[] { "CaretBlinkInterval", "CaretBrush", "CaretIndex", "LineHeight", "LetterSpacing", "PasswordChar", "RevealPassword", "SelectionBrush", "SelectionEnd", "SelectionForegroundBrush", "SelectionStart", "TextAlignment", "TextWrapping" })
            text.Add(new XAttribute(name, $"{{TemplateBinding {name}}}"));
        var made = new XElement(Ava + "ScrollViewer", new XAttribute(X + "Name", "PART_ScrollViewer"), new XAttribute("Margin", "{TemplateBinding Padding}"), text);
        foreach (string name in new[] { "HorizontalScrollBarVisibility", "VerticalScrollBarVisibility" }) made.Add(new XAttribute(name, $"{{TemplateBinding (ScrollViewer.{name})}}"));
        if (host.Attribute("VerticalAlignment") is { } at) made.Add(new XAttribute(at));
        return made;
    }

    private void Attribute(XElement owner, XAttribute a, XElement made)
    {
        string name = a.Name.LocalName, value = a.Value;
        if (a.IsNamespaceDeclaration)
        {
            if (value == Wpf.NamespaceName) return; // elemennya sudah membawa ruang nama Avalonia
            made.Add(value.StartsWith("clr-namespace:System;", StringComparison.Ordinal) ? null : new XAttribute(a.Name, value));
            return;
        }
        if (a.Name.Namespace == X && name is "Name" or "Key" or "Class") { made.Add(new XAttribute(a.Name, value)); return; }
        if (Dropped.Contains(name) || name == "Style" && value == "{x:Null}") return;
        (name, value) = Property(owner, name, value);
        var full = a.Name.Namespace == XNamespace.None ? XNamespace.None + name : a.Name.Namespace + name;
        if (made.Attribute(full) is null) made.Add(new XAttribute(full, value));
    }

    private (string Name, string Value) Property(XElement owner, string name, string value)
    {
        if (name == "Visibility") return ("IsVisible", value == "Visible" ? "True" : value is "Collapsed" or "Hidden" ? "False" : throw Unknown(owner, "Visibility=" + value));
        if (name == "Typography.NumeralAlignment") return ("FontFeatures", "+tnum");
        // Di WPF angka relatif 0 sampai 1; di Avalonia angka polos berarti piksel.
        if (name is "StartPoint" or "EndPoint" or "RenderTransformOrigin") return (name, string.Join(',', value.Split(',').Select(v => Math.Round(double.Parse(v, Invariant) * 100, 4).ToString(Invariant) + "%")));
        if (Renamed.TryGetValue(name, out var other)) name = other;
        if (value.Contains("RelativeSource TemplatedParent") && !value.Contains("Mode=TwoWay")) value = "{TemplateBinding " + value["{Binding ".Length..value.IndexOf(',')] + "}";
        return (name, value);
    }

    // Gaya bernama WPF menjadi ControlTheme, yang dipasang lewat Theme dan berlaku dengan cara yang sama.
    private XElement Theme(XElement style)
    {
        string target = Target((string)style.Attribute("TargetType")!);
        string? key = (string?)style.Attribute(X + "Key"), parent = (string?)style.Attribute("BasedOn");
        bool nested = style.Parent?.Name.LocalName.EndsWith(".Style", StringComparison.Ordinal) == true;
        var theme = new XElement(Ava + "ControlTheme", new XAttribute(X + "Key", key ?? $"{{x:Type {target}}}"), new XAttribute("TargetType", target));
        if (nested) theme.Attribute(X + "Key")!.Remove();
        if (parent is not null) theme.Add(new XAttribute("BasedOn", parent));
        foreach (var setter in style.Elements(Wpf + "Setter")) if (Setter(setter) is { } s) theme.Add(s);
        var template = style.Elements(Wpf + "Setter").FirstOrDefault(s => (string?)s.Attribute("Property") == "Template")?.Descendants(Wpf + "ControlTemplate").FirstOrDefault();
        foreach (var trigger in style.Elements(Wpf + "Style.Triggers").Elements()) State(theme, trigger, null);
        if (template is not null) foreach (var trigger in template.Elements(Wpf + "ControlTemplate.Triggers").Elements()) State(theme, trigger, template, style);
        else if (style.Elements(Wpf + "Setter").FirstOrDefault(s => (string?)s.Attribute("Property") == "Template")?.Attribute("Value")?.Value is { } shared && shared.StartsWith("{StaticResource ", StringComparison.Ordinal))
        {
            string name = shared["{StaticResource ".Length..^1];
            if (style.Document!.Descendants(Wpf + "ControlTemplate").FirstOrDefault(t => (string?)t.Attribute(X + "Key") == name) is { } common)
                foreach (var trigger in common.Elements(Wpf + "ControlTemplate.Triggers").Elements()) State(theme, trigger, common, style);
        }
        return theme;
    }

    /// <summary>Semua gaya bernama di semua berkas, untuk mencari gaya induk.</summary>
    public required IReadOnlyList<XElement> Library { get; init; }

    /// <summary>Di WPF, trigger gaya (juga dari gaya induk) menang atas trigger templat untuk properti yang sama.</summary>
    private bool Outranked(XElement? style, (string, string) when, string property)
    {
        while (style is not null)
        {
            if (style.Elements(Wpf + "Style.Triggers").Elements().Any(t => ((string?)t.Attribute("Property"), (string?)t.Attribute("Value")) == when && t.Elements(Wpf + "Setter").Any(s => (string?)s.Attribute("Property") == property))) return true;
            string? parent = (string?)style.Attribute("BasedOn") is { } p && p.StartsWith("{StaticResource ", StringComparison.Ordinal) ? p["{StaticResource ".Length..^1] : null;
            var home = style.Document;
            style = parent is null ? null : Library.Where(s => (string?)s.Attribute(X + "Key") == parent && s != style).OrderByDescending(s => s.Document == home).FirstOrDefault();
        }
        return false;
    }

    private void State(XElement theme, XElement trigger, XElement? template, XElement? owner = null)
    {
        var when = ((string)trigger.Attribute("Property")!, (string)trigger.Attribute("Value")!);
        if (!States.TryGetValue(when, out var state)) throw Unknown(trigger, $"Trigger {when.Item1}={when.Item2}");
        foreach (var group in trigger.Elements(Wpf + "Setter").GroupBy(s => (string?)s.Attribute("TargetName")))
        {
            string selector = "^" + state;
            if (group.Key is { } part)
            {
                var element = template!.Descendants().First(d => (string?)d.Attribute(X + "Name") == part);
                selector += $" /template/ {Target(element.Name.LocalName)}#{part}";
            }
            var style = new XElement(Ava + "Style", new XAttribute("Selector", selector));
            foreach (var setter in group)
                if ((group.Key is not null || !Outranked(owner, when, (string)setter.Attribute("Property")!)) && Setter(setter) is { } s) style.Add(s);
            if (style.HasElements) theme.Add(style);
        }
    }

    private XElement? Setter(XElement setter)
    {
        string property = (string)setter.Attribute("Property")!;
        string plain = property.StartsWith("Control.", StringComparison.Ordinal) ? property[8..] : property;
        if (Dropped.Contains(plain)) return null;
        if ((string?)setter.Attribute("Value") is { } value)
        {
            (plain, value) = Property(setter, plain, value);
            // Lebar "Auto" di gaya WPF.
            if (value == "Auto" && plain is "Width" or "Height") value = "NaN";
            return new XElement(Ava + "Setter", new XAttribute("Property", plain == "ui:Direction.Own" ? "(ui:Direction.Own)" : plain), new XAttribute("Value", value));
        }
        var made = new XElement(Ava + "Setter", new XAttribute("Property", plain));
        foreach (var child in setter.Elements().Single().Elements()) if (Element(child, null) is { } next) made.Add(next);
        return made;
    }

    private XElement Template(XElement e)
    {
        string? target = (string?)e.Attribute("TargetType") is { } type ? Target(type) : null;
        var made = new XElement(Ava + "ControlTemplate");
        if (e.Attribute(X + "Key") is { } key) made.Add(new XAttribute(X + "Key", key.Value));
        if (target is not null) made.Add(new XAttribute("TargetType", target));
        foreach (var child in e.Elements()) if (Element(child, target ?? "") is { } next) made.Add(next);
        // Thumb dan kawan-kawannya di dalam gaya lain tidak punya tempat untuk trigger; tampilannya tetap sama tanpa sorotan.
        return made;
    }
}
