using System.Xml;
using System.Xml.Linq;
using Lekuk.Xaml;

// Pakai: Lekuk.Xaml <folder sumber> <folder hasil> <folder gaya tulisan tangan> <berkas;berkas;...>
string source = args[0], target = args[1];
var members = new System.Text.StringBuilder("// Dibuat Lekuk.Xaml.\n");
string[] files = args[3].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
var sources = files.ToDictionary(f => f, f => XDocument.Load(Path.Combine(source, f), LoadOptions.None));
XElement[] library = [.. sources.Values.SelectMany(d => d.Descendants().Where(e => e.Name.LocalName == "Style"))];
foreach (string name in files)
{
    string from = Path.Combine(source, name), to = Path.Combine(target, Path.ChangeExtension(name, ".axaml"));
    try
    {
        string own = Path.Combine(args[2], Path.GetFileNameWithoutExtension(name) + ".axaml");
        var translator = new Translator { File = name, Library = library, Handwritten = File.Exists(own) ? [.. XDocument.Load(own).Root!.Elements()] : [] };
        var made = translator.Translate(sources[name]);
        members.Append(translator.Members);
        var text = new StringWriter();
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true, NamespaceHandling = NamespaceHandling.OmitDuplicates })) made.Save(writer);
        Put(to, text.ToString());
    }
    catch (Exception ex) when (ex is NotSupportedException or XmlException or InvalidOperationException)
    {
        Console.Error.WriteLine($"{from}(1,1): error LEKUK1: {ex.Message}");
        return 1;
    }
}
Put(Path.Combine(target, "Anggota.g.cs"), members.ToString());
return 0;

// Yang tidak berubah tidak ditulis ulang, supaya build berikutnya tetap cepat.
static void Put(string file, string text)
{
    if (File.Exists(file) && File.ReadAllText(file) == text) return;
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, text);
}
