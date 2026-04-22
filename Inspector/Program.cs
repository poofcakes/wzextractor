using MapleLib.WzLib;
using MapleLib.WzLib.WzProperties;

DumpType(typeof(WzFile));
DumpType(typeof(WzImage));
DumpType(typeof(WzDirectory));
DumpType(typeof(WzCanvasProperty));

var assembly = typeof(WzFile).Assembly;
Console.WriteLine();
Console.WriteLine("Types containing 'Serializer':");
foreach (var type in assembly.GetTypes().Where(t => t.FullName != null && t.FullName.Contains("Serializer", StringComparison.OrdinalIgnoreCase)).OrderBy(t => t.FullName))
{
    Console.WriteLine(type.FullName);
}

static void DumpType(Type type)
{
    Console.WriteLine();
    Console.WriteLine($"=== {type.FullName} ===");

    foreach (var ctor in type.GetConstructors())
    {
        Console.WriteLine($"CTOR: {ctor}");
    }

    foreach (var method in type.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
    {
        Console.WriteLine($"METHOD: {method.ReturnType.Name} {method.Name}({string.Join(", ", method.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
    }
}
