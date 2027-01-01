using System.Globalization;

namespace Trysac.UnityAssetIntake;

/// <summary>Reads import settings from the text of a Unity .meta file, without Unity.</summary>
public static class MetaReader
{
    /// <summary>Maximum .meta size in characters.</summary>
    public const int MaxChars = 1_000_000;

    private const char Lf = (char)10;

    /// <summary>Parses a .meta text; a setting that is absent stays null (not measured).</summary>
    /// <param name="type">The asset type.</param>
    /// <param name="text">The .meta text.</param>
    /// <returns>The settings.</returns>
    /// <exception cref="IntakeException">Code input-too-large over 1000000 characters.</exception>
    public static ImportSettings Parse(AssetType type, string text)
    {
        Guard.NotNull(text, nameof(text));
        if (text.Length > MaxChars)
        {
            throw new IntakeException("input-too-large", ".meta exceeds 1000000 characters");
        }
        bool? readWrite = null;
        bool? srgb = null;
        bool? normal = null;
        double? scale = null;
        string? load = null;
        var builders = new List<PlatBuilder>();
        PlatBuilder? current = null;
        var inPlatforms = false;
        var sectionIndent = 0;
        foreach (var raw in text.Split(Lf))
        {
            var line = raw.TrimEnd();
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }
            var indent = line.Length - line.TrimStart(' ').Length;
            var isItem = trimmed.StartsWith("- ", StringComparison.Ordinal);
            if (inPlatforms && (indent < sectionIndent || (indent == sectionIndent && !isItem)))
            {
                inPlatforms = false;
                current = null;
            }
            if (isItem)
            {
                trimmed = trimmed[2..].Trim();
                if (inPlatforms)
                {
                    current = new PlatBuilder();
                    builders.Add(current);
                }
            }
            var colon = trimmed.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                continue;
            }
            var key = trimmed[..colon].Trim();
            var val = trimmed[(colon + 1)..].Trim();
            if (key == "platformSettings")
            {
                inPlatforms = true;
                sectionIndent = indent;
                current = null;
                continue;
            }
            if (inPlatforms)
            {
                current?.Set(key, val);
                continue;
            }
            switch (key)
            {
                case "isReadable":
                    readWrite = Flag(val);
                    break;
                case "sRGBTexture":
                    srgb = Flag(val);
                    break;
                case "textureType":
                    normal = Int(val) is int t ? t == 1 : null;
                    break;
                case "globalScale":
                    scale = double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
                    break;
                case "loadType":
                    load ??= LoadName(Int(val));
                    break;
                default:
                    break;
            }
        }
        int? maxSize = null;
        bool? compressed = null;
        var platforms = new Dictionary<string, PlatformSettings>(StringComparer.Ordinal);
        foreach (var b in builders)
        {
            if (b.Target == null)
            {
                continue;
            }
            if (b.Target is "Default" or "DefaultTexturePlatform")
            {
                maxSize = b.Max;
                compressed = b.Comp;
            }
            else if (b.Overridden)
            {
                platforms[b.Target] = new PlatformSettings(b.Max, b.Comp);
            }
        }
        return new ImportSettings
        {
            MaxSize = type == AssetType.Texture ? maxSize : null,
            Compressed = type == AssetType.Texture ? compressed : null,
            SRgb = srgb,
            IsNormalMap = normal,
            ReadWrite = readWrite,
            Scale = scale,
            AudioLoadType = load,
            Platforms = platforms,
        };
    }

    private static bool? Flag(string v) => v switch
    {
        "1" => true,
        "0" => false,
        _ => null,
    };

    private static int? Int(string v) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? LoadName(int? v) => v switch
    {
        0 => "DecompressOnLoad",
        1 => "CompressedInMemory",
        2 => "Streaming",
        _ => null,
    };

    private sealed class PlatBuilder
    {
        public string? Target { get; private set; }

        public int? Max { get; private set; }

        public bool? Comp { get; private set; }

        public bool Overridden { get; private set; }

        public void Set(string key, string val)
        {
            switch (key)
            {
                case "buildTarget":
                    Target = ManifestParser.PlatformName(val);
                    break;
                case "maxTextureSize":
                    Max = Int(val);
                    break;
                case "textureCompression":
                    var c = Int(val);
                    Comp = c.HasValue ? c.Value != 0 : null;
                    break;
                case "overridden":
                    Overridden = val == "1";
                    break;
                default:
                    break;
            }
        }
    }
}

/// <summary>An <see cref="IImportSettingsSource"/> that reads .meta text through a callback (files only, no Unity).</summary>
public sealed class MetaSettingsSource : IImportSettingsSource
{
    private readonly Func<string, string?> _readMeta;

    /// <summary>Creates the source.</summary>
    /// <param name="readMeta">Returns the .meta text of an asset path, or null when there is none.</param>
    public MetaSettingsSource(Func<string, string?> readMeta)
    {
        Guard.NotNull(readMeta, nameof(readMeta));
        _readMeta = readMeta;
    }

    /// <inheritdoc/>
    public ImportSettings? Read(AssetEntry asset)
    {
        Guard.NotNull(asset, nameof(asset));
        var text = _readMeta(asset.Path);
        return text == null ? null : MetaReader.Parse(asset.Type, text);
    }
}
