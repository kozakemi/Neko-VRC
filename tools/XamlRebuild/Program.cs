using System.Xml.Linq;
using System.Text.RegularExpressions;
using XbfKit;
using XbfKit.IO;

if (args.Length != 2) throw new ArgumentException("Usage: XamlRebuild source-directory output-directory");
var source = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
// The recovered metadata provider records the exact CLR base of every external control.
// Resolve inherited native dependency properties to trusted IDs, as the release compiler did.
var providerPath = Path.Combine(Path.GetDirectoryName(source)!, "NekoVRC/WinUI/NekoVRC_WinUI_XamlTypeInfo/XamlTypeInfoProvider.cs");
string provider = File.ReadAllText(providerPath);
var typeNames = Regex.Matches(provider, "_typeNameTable\\[(\\d+)\\] = \"([^\"]+)\";")
    .ToDictionary(match => int.Parse(match.Groups[1].Value), match => match.Groups[2].Value);
static string XmlType(string name)
{
    int separator = name.LastIndexOf('.');
    if (separator < 0) return XName.Get(name, "http://schemas.microsoft.com/winfx/2006/xaml/presentation").ToString();
    string ns = name.StartsWith("Microsoft.UI.Xaml.", StringComparison.Ordinal)
        ? "http://schemas.microsoft.com/winfx/2006/xaml/presentation" : "using:" + name[..separator];
    return XName.Get(name[(separator + 1)..], ns).ToString();
}
var bases = new Dictionary<string, string>();
foreach (Match match in Regex.Matches(provider, "case (\\d+):\\s*\\{\\s*XamlUserType \\w+ = new XamlUserType\\(this, fullName, type, GetXamlTypeByName\\(\"([^\"]+)\"\\)\\)"))
{
    if (typeNames.TryGetValue(int.Parse(match.Groups[1].Value), out string? typeName))
        bases[XmlType(typeName)] = XmlType(match.Groups[2].Value);
}
if (!bases.ContainsKey("{using:CommunityToolkit.WinUI.Controls}SettingsCard"))
    throw new InvalidDataException("External control inheritance metadata missing");
int count = 0;
foreach (var path in Directory.EnumerateFiles(source, "*.xaml", SearchOption.AllDirectories))
{
    var relative = Path.GetRelativePath(source, path);
    var target = Path.Combine(output, Path.ChangeExtension(relative, ".xbf"));
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    var text = File.ReadAllText(path);
    using (var stream = File.Create(target))
        XbfCompiler.Compile(text, stream, new XbfCompilationOptions { Version = XbfVersion.Version2_1, Dialect = XbfDialect.MUX, ExternalTypeBases = bases });
    using (var binary = File.OpenRead(target))
    {
        var document = XbfDocumentReader.Read(binary);
        var instructions = ((Xbf2NodeData)document.Nodes).Substreams[0].Decode().Instructions;
        var allInstructions = ((Xbf2NodeData)document.Nodes).Substreams.SelectMany(stream => stream.Decode().Instructions).ToArray();
        var sourceTree = XElement.Parse(text);
        int bindings = sourceTree.DescendantsAndSelf().Count(e => e.Name.LocalName == "Binding");
        if (allInstructions.Count(i => i.Opcode == Xbf2Opcode.SetValueFromMarkupExtension) < bindings)
            throw new InvalidDataException("Binding values must be provided to target properties: " + relative);
        int aliases = sourceTree.DescendantsAndSelf().Count(e => e.Name.LocalName == "StaticResource" && e.Attribute(x + "Key") is not null);
        if (allInstructions.Count(i => i.Opcode == Xbf2Opcode.ProvideStaticResourceValue) < aliases)
            throw new InvalidDataException("Static resource aliases must resolve before dictionary insertion: " + relative);
        if (relative.Replace('\\', '/') == "Views/PlaybackPage.xaml")
        {
            // These bounds previously decoded as strings and loaded Maximum=0 at runtime.
            foreach (var bound in new[] { (Property: 931u, Value: 300f), (Property: 932u, Value: 10f) })
                if (!allInstructions.Any(i => i.Opcode == Xbf2Opcode.SetValueConstant &&
                        i.PropertyReference is { IsTrusted: true } property && property.ObjectId == bound.Property &&
                        i.Constant is { Type: Xbf2ConstantType.Float, Data: float value } && value == bound.Value))
                    throw new InvalidDataException("Playlist slider must retain typed numeric bounds");
        }
        var peer = instructions.FindIndex(i => i.Opcode == Xbf2Opcode.CheckPeerType);
        var create = instructions.FindIndex(i => i.Opcode == Xbf2Opcode.CreateTypeBeginInit);
        if (peer < 0 || create <= peer) throw new InvalidDataException("Root peer order lost: " + relative);
        if (relative == "App.xaml" && !instructions.Any(i => i.Opcode == Xbf2Opcode.SetValue &&
                i.PropertyReference is { IsTrusted: true, ObjectId: 73 }))
            throw new InvalidDataException("Application.Resources must receive the dictionary object");
    }
    using var input = File.OpenRead(target);
    var roundTrip = XbfDecompiler.Decompile(input, XbfDialect.MUX, new XbfDecompilationOptions { IncludeConnectionIds = true });
    var before = XElement.Parse(text);
    var after = XElement.Parse(roundTrip);
    // Recovered C# retains the corresponding connection dispatch tables.
    // Losing any identifier would silently disconnect controls or events.
    static string[] Identifiers(XElement root, XName name) => root.DescendantsAndSelf()
        .Attributes(name).Select(a => a.Value).Order(StringComparer.Ordinal).ToArray();
    if (before.Name != after.Name || (string?)before.Attribute(x + "Class") != (string?)after.Attribute(x + "Class") ||
        !Identifiers(before, x + "ConnectionId").SequenceEqual(Identifiers(after, x + "ConnectionId")))
        throw new InvalidDataException("XAML connection contract lost: " + relative);
    Console.WriteLine("Built and checked: " + relative);
    count++;
}
if (count != 14) throw new InvalidDataException($"Expected all 14 recovered XAML resources, got {count}");
