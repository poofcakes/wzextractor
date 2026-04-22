using System.Drawing;
using System.Text;
using System.Text.Json;
using MapleLib.WzLib;
using MapleLib.WzLib.WzProperties;

var options = CliOptions.Parse(args);
if (!options.IsValid(out var validationError))
{
    PrintUsage(validationError);
    return 1;
}

Console.WriteLine($"Reading: {options.InputFile}");
Console.WriteLine($"Output : {options.OutputDirectory}");
Console.WriteLine($"Version: {options.Version}");
Console.WriteLine($"Export : XML={options.ExportXml}, Images={options.ExportImages}");
Console.WriteLine();

var inputName = Path.GetFileNameWithoutExtension(options.InputFile);
var inputExtension = Path.GetExtension(options.InputFile);
var outputRoot = Path.Combine(options.OutputDirectory, Sanitize(inputName));
var xmlRoot = Path.Combine(outputRoot, "xml");
var imageRoot = Path.Combine(outputRoot, "images");

Directory.CreateDirectory(outputRoot);
if (options.ExportXml)
{
    Directory.CreateDirectory(xmlRoot);
}

var imageCount = 0;
var xmlCount = 0;
var mapAssetManifestCount = 0;
var matchedImageCount = 0;
var processedImageCount = 0;
int? totalImageCount = null;
var seenImageNames = new List<string>();
if (string.Equals(inputExtension, ".img", StringComparison.OrdinalIgnoreCase))
{
    totalImageCount = 1;
    if (options.ExportImages)
    {
        Directory.CreateDirectory(imageRoot);
    }

    if (options.ExportXml)
    {
        Directory.CreateDirectory(xmlRoot);
    }

    try
    {
        using var imageStream = File.OpenRead(options.InputFile);
        var wzImage = new WzImage(Path.GetFileName(options.InputFile), imageStream, options.Version);
        ProcessImage(wzImage, [Sanitize(wzImage.Name)]);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to parse IMG file: {ex.Message}");
        return 2;
    }
}
else
{
    if (options.ExportImages)
    {
        Directory.CreateDirectory(imageRoot);
    }

    if (options.ExportXml)
    {
        Directory.CreateDirectory(xmlRoot);
    }

    using var wzFile = new WzFile(options.InputFile, options.Version);
    try
    {
        wzFile.ParseWzFile();
        if (string.IsNullOrWhiteSpace(options.ImageFilter))
        {
            totalImageCount = wzFile.WzDirectory.CountImages();
            Console.WriteLine($"Images : {totalImageCount}");
            Console.WriteLine();
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to parse WZ file: {ex.Message}");
        return 2;
    }

    TraverseDirectory(wzFile.WzDirectory, []);
}

Console.WriteLine();
Console.WriteLine("Done.");
Console.WriteLine($"- Images read : {processedImageCount}");
Console.WriteLine($"- XML files   : {xmlCount}");
Console.WriteLine($"- PNG images  : {imageCount}");
Console.WriteLine($"- Asset JSON  : {mapAssetManifestCount}");
if (!string.IsNullOrWhiteSpace(options.ImageFilter))
{
    Console.WriteLine($"- Matched IMG : {matchedImageCount} for filter '{options.ImageFilter}'");
    if (matchedImageCount == 0 && seenImageNames.Count > 0)
    {
        Console.WriteLine("- Sample IMG paths:");
        foreach (var sample in seenImageNames)
        {
            Console.WriteLine($"  - {sample}");
        }
    }
}
Console.WriteLine($"- Output root : {outputRoot}");
return 0;

void TraverseDirectory(WzDirectory directory, IReadOnlyList<string> pathSegments)
{
    foreach (var subDirectory in directory.WzDirectories)
    {
        var childSegments = pathSegments.Append(Sanitize(subDirectory.Name)).ToArray();
        TraverseDirectory(subDirectory, childSegments);
    }

    foreach (var image in directory.WzImages)
    {
        if (seenImageNames.Count < 15)
        {
            seenImageNames.Add(string.Join("/", pathSegments.Append(image.Name)));
        }

        if (!ShouldProcessImage(image.Name, pathSegments))
        {
            continue;
        }

        matchedImageCount++;
        var imageSegments = pathSegments.Append(Sanitize(image.Name)).ToArray();
        ProcessImage(image, imageSegments);
    }
}

bool ShouldProcessImage(string imageName, IReadOnlyList<string> pathSegments)
{
    if (string.IsNullOrWhiteSpace(options.ImageFilter))
    {
        return true;
    }

    var filter = options.ImageFilter!.Trim();
    var normalizedImageName = imageName.EndsWith(".img", StringComparison.OrdinalIgnoreCase)
        ? imageName[..^4]
        : imageName;
    var normalizedFilter = filter.EndsWith(".img", StringComparison.OrdinalIgnoreCase)
        ? filter[..^4]
        : filter;
    var fullPath = string.Join("/", pathSegments.Append(imageName));
    var normalizedFullPath = fullPath.EndsWith(".img", StringComparison.OrdinalIgnoreCase)
        ? fullPath[..^4]
        : fullPath;

    return normalizedImageName.Equals(normalizedFilter, StringComparison.OrdinalIgnoreCase)
        || normalizedFullPath.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase);
}

void ProcessImage(WzImage image, IReadOnlyList<string> imageSegments)
{
    processedImageCount++;
    ReportProgress(image.Name);

    var wasParsed = image.Parsed || image.Changed;
    var isDirectImgInput = string.Equals(inputExtension, ".img", StringComparison.OrdinalIgnoreCase);
    if (!wasParsed)
    {
        try
        {
            image.ParseImage();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[warn] failed to parse image '{image.Name}': {ex.Message}");
        }
    }

    try
    {
        IReadOnlyList<WzImageProperty> imageProperties;
        try
        {
            imageProperties = image.WzProperties;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[warn] unable to read properties for image '{image.Name}': {ex.Message}");
            return;
        }

        var propertyCount = imageProperties.Count;
        if (options.Verbose)
        {
            Console.WriteLine($"[debug] parsed image '{image.Name}' with {propertyCount} top-level properties");
        }
        if (isDirectImgInput && propertyCount == 0)
        {
            Console.Error.WriteLine("[warn] standalone .img resolved to zero properties; this usually means format/encryption mismatch for the source client.");
        }

        if (options.ExportXml)
        {
            var xmlPath = BuildPath(xmlRoot, imageSegments) + ".xml";
            var xmlDir = Path.GetDirectoryName(xmlPath);
            if (!string.IsNullOrEmpty(xmlDir))
            {
                Directory.CreateDirectory(xmlDir);
            }

            ExportImageXml(image, xmlPath);
            xmlCount++;
        }

        if (options.ExportImages)
        {
            foreach (var property in imageProperties)
            {
                ExportImagesFromProperty(property, imageSegments);
            }
        }

        if (options.ExportMapAssets)
        {
            var manifestPath = BuildPath(xmlRoot, imageSegments) + ".assets.json";
            var manifestDir = Path.GetDirectoryName(manifestPath);
            if (!string.IsNullOrEmpty(manifestDir))
            {
                Directory.CreateDirectory(manifestDir);
            }

            var manifest = BuildMapAssetManifest(image, imageSegments);
            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(manifestPath, json, Encoding.UTF8);
            mapAssetManifestCount++;
        }
    }
    finally
    {
        if (!wasParsed)
        {
            image.UnparseImage();
        }
    }
}

void ReportProgress(string imageName)
{
    if (!totalImageCount.HasValue || totalImageCount.Value <= 0)
    {
        return;
    }

    var total = totalImageCount.Value;
    var shouldReport =
        processedImageCount == 1 ||
        processedImageCount == total ||
        processedImageCount % 200 == 0;

    if (!shouldReport)
    {
        return;
    }

    var percent = total == 0 ? 100 : (processedImageCount * 100.0 / total);
    Console.WriteLine($"[progress] {processedImageCount}/{total} ({percent:F1}%) current='{imageName}'");
}

static void ExportImageXml(WzImage image, string xmlPath)
{
    using var writer = new StreamWriter(xmlPath, append: false, Encoding.UTF8);
    writer.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
    image.ExportXml(writer, oneFile: true, level: 0);
}

void ExportImagesFromProperty(WzImageProperty property, IReadOnlyList<string> parentSegments)
{
    var propertyPath = parentSegments.Append(Sanitize(property.Name)).ToArray();

    switch (property)
    {
        case WzCanvasProperty canvas:
            TryWriteCanvasPng(canvas, propertyPath);
            foreach (var child in canvas.WzProperties)
            {
                ExportImagesFromProperty(child, propertyPath);
            }
            break;
        case IPropertyContainer container:
            foreach (var child in container.WzProperties)
            {
                ExportImagesFromProperty(child, propertyPath);
            }
            break;
        case WzUOLProperty uol when uol.LinkValue is WzCanvasProperty linkedCanvas:
            var linkedPath = parentSegments.Append($"{Sanitize(property.Name)}_linked").ToArray();
            TryWriteCanvasPng(linkedCanvas, linkedPath);
            break;
    }
}

void TryWriteCanvasPng(WzCanvasProperty canvas, IReadOnlyList<string> pathSegments)
{
    try
    {
        using Bitmap bitmap = canvas.GetBitmap();
        var pngPath = BuildPath(imageRoot, pathSegments) + ".png";
        var outputDir = Path.GetDirectoryName(pngPath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        bitmap.Save(pngPath);
        imageCount++;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[warn] failed to export canvas '{string.Join("/", pathSegments)}': {ex.Message}");
    }
}

MapAssetManifest BuildMapAssetManifest(WzImage image, IReadOnlyList<string> imageSegments)
{
    var backdropRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var objectRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var tileRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var mobRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var npcRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var reactorRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    if (image["back"] is IPropertyContainer backContainer)
    {
        foreach (var prop in backContainer.WzProperties.OfType<IPropertyContainer>())
        {
            var bS = GetString(prop, "bS");
            var no = GetInt(prop, "no");
            if (!string.IsNullOrWhiteSpace(bS) && no.HasValue)
            {
                backdropRefs.Add($"Back/{bS}.img/back/{no.Value}");
            }
        }
    }

    if (image["obj"] is IPropertyContainer objContainer)
    {
        foreach (var prop in objContainer.WzProperties.OfType<IPropertyContainer>())
        {
            var oS = GetString(prop, "oS");
            var l0 = GetString(prop, "l0");
            var l1 = GetString(prop, "l1");
            var l2 = GetString(prop, "l2");
            if (!string.IsNullOrWhiteSpace(oS) && !string.IsNullOrWhiteSpace(l0) && !string.IsNullOrWhiteSpace(l1) && !string.IsNullOrWhiteSpace(l2))
            {
                objectRefs.Add($"Obj/{oS}.img/{l0}/{l1}/{l2}");
            }
        }
    }

    if (image["tile"] is IPropertyContainer tileContainer)
    {
        foreach (var prop in tileContainer.WzProperties.OfType<IPropertyContainer>())
        {
            var u = GetString(prop, "u");
            var no = GetInt(prop, "no");
            if (!string.IsNullOrWhiteSpace(u) && no.HasValue)
            {
                tileRefs.Add($"Tile/{u}.img/tile/{no.Value}");
            }
        }
    }

    if (image["life"] is IPropertyContainer lifeContainer)
    {
        foreach (var prop in lifeContainer.WzProperties.OfType<IPropertyContainer>())
        {
            var lifeType = GetString(prop, "type");
            var lifeId = GetString(prop, "id");
            if (string.IsNullOrWhiteSpace(lifeType) || string.IsNullOrWhiteSpace(lifeId))
            {
                continue;
            }

            if (lifeType.Equals("m", StringComparison.OrdinalIgnoreCase))
            {
                mobRefs.Add($"Mob/{lifeId}.img");
            }
            else if (lifeType.Equals("n", StringComparison.OrdinalIgnoreCase))
            {
                npcRefs.Add($"Npc/{lifeId}.img");
            }
        }
    }

    if (image["reactor"] is IPropertyContainer reactorContainer)
    {
        foreach (var prop in reactorContainer.WzProperties.OfType<IPropertyContainer>())
        {
            var reactorId = GetString(prop, "id");
            if (!string.IsNullOrWhiteSpace(reactorId))
            {
                reactorRefs.Add($"Reactor/{reactorId}.img");
            }
        }
    }

    return new MapAssetManifest(
        ImageName: image.Name,
        ImagePath: string.Join("/", imageSegments),
        ReferencedAssets: new MapReferencedAssets(
            Backdrops: backdropRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            Objects: objectRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            Tiles: tileRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            Mobs: mobRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            Npcs: npcRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(),
            Reactors: reactorRefs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray()));
}

static string? GetString(IPropertyContainer container, string name)
{
    var prop = container.WzProperties.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    return prop switch
    {
        WzStringProperty stringProperty => stringProperty.Value,
        WzUOLProperty uolProperty => uolProperty.Value,
        WzIntProperty intProperty => intProperty.Value.ToString(),
        WzShortProperty shortProperty => shortProperty.Value.ToString(),
        _ => prop?.WzValue?.ToString()
    };
}

static int? GetInt(IPropertyContainer container, string name)
{
    var prop = container.WzProperties.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    return prop switch
    {
        WzIntProperty intProperty => intProperty.Value,
        WzShortProperty shortProperty => shortProperty.Value,
        _ when int.TryParse(prop?.WzValue?.ToString(), out var parsed) => parsed,
        _ => null
    };
}

static string BuildPath(string root, IEnumerable<string> segments)
{
    var path = root;
    foreach (var segment in segments)
    {
        path = Path.Combine(path, segment);
    }
    return path;
}

static string Sanitize(string value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return "_";
    }

    var invalid = Path.GetInvalidFileNameChars();
    var sb = new StringBuilder(value.Length);
    foreach (var c in value)
    {
        if (invalid.Contains(c) || c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar)
        {
            sb.Append('_');
        }
        else
        {
            sb.Append(c);
        }
    }

    return sb.ToString();
}

static void PrintUsage(string? error = null)
{
    if (!string.IsNullOrWhiteSpace(error))
    {
        Console.Error.WriteLine($"Error: {error}");
        Console.Error.WriteLine();
    }

    Console.WriteLine("Usage:");
    Console.WriteLine("  wzextract --input <path/to/file.wz|file.img> --out <output/folder> [--version GMS] [--image <name|name.img>] [--map-assets] [--verbose] [--no-xml] [--no-images]");
    Console.WriteLine();
    Console.WriteLine("Examples:");
    Console.WriteLine("  wzextract --input Character.wz --out ./dump");
    Console.WriteLine("  wzextract --input Item.wz --out ./dump --version GMS --no-images");
    Console.WriteLine("  wzextract --input Map.wz --out ./dump --image 101000000 --version CLASSIC");
    Console.WriteLine("  wzextract --input Map.wz --out ./dump --image 101000000 --version GMS --map-assets --no-images");
    Console.WriteLine("  wzextract --input 230010200.img --out ./dump");
}

internal sealed record CliOptions(
    string InputFile,
    string OutputDirectory,
    WzMapleVersion Version,
    string? ImageFilter,
    bool ExportMapAssets,
    bool Verbose,
    bool ExportXml,
    bool ExportImages)
{
    public static CliOptions Parse(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                continue;
            }

            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                map[arg] = args[i + 1];
                i++;
            }
            else
            {
                flags.Add(arg);
            }
        }

        var input = map.TryGetValue("--input", out var inputValue) ? inputValue : string.Empty;
        var output = map.TryGetValue("--out", out var outputValue) ? outputValue : string.Empty;
        var versionValue = map.TryGetValue("--version", out var parsedVersion) ? parsedVersion : "GMS";
        var imageFilter = map.TryGetValue("--image", out var imageFilterValue) ? imageFilterValue : null;

        if (!Enum.TryParse<WzMapleVersion>(versionValue, ignoreCase: true, out var version))
        {
            version = WzMapleVersion.GMS;
        }

        var exportXml = !flags.Contains("--no-xml");
        var exportImages = !flags.Contains("--no-images");
        var exportMapAssets = flags.Contains("--map-assets");
        var verbose = flags.Contains("--verbose");

        return new CliOptions(input, output, version, imageFilter, exportMapAssets, verbose, exportXml, exportImages);
    }

    public bool IsValid(out string? error)
    {
        if (string.IsNullOrWhiteSpace(InputFile))
        {
            error = "Missing --input argument.";
            return false;
        }

        if (!File.Exists(InputFile))
        {
            error = $"Input file not found: {InputFile}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(OutputDirectory))
        {
            error = "Missing --out argument.";
            return false;
        }

        if (!ExportXml && !ExportImages)
        {
            if (!ExportMapAssets)
            {
                error = "All exports are disabled. Remove one of --no-xml / --no-images or add --map-assets.";
                return false;
            }
        }

        error = null;
        return true;
    }
}

internal sealed record MapAssetManifest(
    string ImageName,
    string ImagePath,
    MapReferencedAssets ReferencedAssets);

internal sealed record MapReferencedAssets(
    string[] Backdrops,
    string[] Objects,
    string[] Tiles,
    string[] Mobs,
    string[] Npcs,
    string[] Reactors);
