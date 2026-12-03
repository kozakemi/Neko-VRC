using System.Xml.Linq;
using XbfKit;

if (args.Length != 2) throw new ArgumentException("Usage: XamlRebuild source-directory output-directory");
var source = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
int count = 0;
foreach (var path in Directory.EnumerateFiles(source, "*.xaml", SearchOption.AllDirectories))
{
    var relative = Path.GetRelativePath(source, path);
    var target = Path.Combine(output, Path.ChangeExtension(relative, ".xbf"));
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    var text = File.ReadAllText(path);
    using (var stream = File.Create(target))
        XbfCompiler.Compile(text, stream, new XbfCompilationOptions { Version = XbfVersion.Version2_1, Dialect = XbfDialect.MUX });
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
