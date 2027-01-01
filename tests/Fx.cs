using System.Text;

namespace Trysac.UnityAssetIntake.Tests;

internal sealed class DictSource : IImportSettingsSource
{
    private readonly Dictionary<string, ImportSettings> _map = new(StringComparer.Ordinal);

    public DictSource Add(string path, ImportSettings settings)
    {
        _map[path] = settings;
        return this;
    }

    public ImportSettings? Read(AssetEntry asset) => _map.TryGetValue(asset.Path, out var s) ? s : null;
}

internal sealed class FakeEditor : IAssetEditor
{
    public FakeEditor(IEnumerable<string> paths)
    {
        Paths = new List<string>(paths);
    }

    public List<string> Paths { get; }

    public int Starts { get; private set; }

    public int Stops { get; private set; }

    public string? FailOn { get; set; }

    public string? ThrowOn { get; set; }

    public void StartAssetEditing() => Starts++;

    public void StopAssetEditing() => Stops++;

    public string MoveAsset(string from, string destination)
    {
        if (from == ThrowOn)
        {
            throw new InvalidOperationException("editor crashed");
        }
        if (from == FailOn)
        {
            return "boom";
        }
        var index = Paths.IndexOf(from);
        Paths[index] = destination;
        return string.Empty;
    }
}

internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Root = Directory.CreateTempSubdirectory("intake").FullName;
    }

    public string Root { get; }

    public string Write(string relative, string content)
    {
        var full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        return full;
    }

    public void Dispose() => Directory.Delete(Root, true);
}

internal static class Fx
{
    public const string Limits = """{"texture":{"max_size":2048,"require_compression":true,"colour_space":"sRGB","read_write":false,"platforms":{"Android":{"max_size":1024}}},"model":{"scale":1,"read_write":false},"audio":{"audio_load_type":"CompressedInMemory"}}""";

    public static readonly DateTimeOffset T0 = new(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);

    public static readonly string NL = new((char)10, 1);

    public static ImportSettings GoodTexture => new() { MaxSize = 1024, Compressed = true, SRgb = true, IsNormalMap = false, ReadWrite = false };

    public static string Asset(string path, string type, string extra = "") =>
        $$"""{"path":"{{path}}","type":"{{type}}","origin":"generated","plan":"free","prompt_ref":"p1","license":"CC0","source_url":"https://example.invalid/a"{{extra}} }""";

    public static string ManifestWith(string limits, IEnumerable<string> assets) =>
        $$"""{"folders":["Assets/Art"],"limits":{{limits}},"assets":[{{string.Join(",", assets)}}] }""";

    public static string Manifest(IEnumerable<string> assets) => ManifestWith(Limits, assets);

    public static IntakeResult Eval(string path, string type, ImportSettings? settings, string extra = "")
    {
        var manifest = ManifestParser.Parse(Manifest(new List<string> { Asset(path, type, extra) }));
        var source = new DictSource();
        if (settings != null)
        {
            source.Add(path, settings);
        }
        return Intake.Evaluate(manifest, source);
    }

    public static string TexMeta(int size, int compression, int srgb, int type = 0, string android = "")
    {
        var sb = new StringBuilder();
        sb.Append("TextureImporter:").Append(NL);
        sb.Append("  isReadable: 0").Append(NL);
        sb.Append("  sRGBTexture: ").Append(srgb).Append(NL);
        sb.Append("  textureType: ").Append(type).Append(NL);
        sb.Append("  platformSettings:").Append(NL);
        sb.Append("  - serializedVersion: 3").Append(NL);
        sb.Append("    buildTarget: DefaultTexturePlatform").Append(NL);
        sb.Append("    maxTextureSize: ").Append(size).Append(NL);
        sb.Append("    textureCompression: ").Append(compression).Append(NL);
        sb.Append("    overridden: 0").Append(NL);
        sb.Append(android);
        sb.Append("  spriteSheet:").Append(NL);
        sb.Append("    maxTextureSize: 7").Append(NL);
        return sb.ToString();
    }

    public static string AndroidBlock(int size, int compression, int overridden = 1)
    {
        var sb = new StringBuilder();
        sb.Append("  - serializedVersion: 3").Append(NL);
        sb.Append("    buildTarget: Android").Append(NL);
        sb.Append("    maxTextureSize: ").Append(size).Append(NL);
        sb.Append("    textureCompression: ").Append(compression).Append(NL);
        sb.Append("    overridden: ").Append(overridden).Append(NL);
        return sb.ToString();
    }

    public static string ModelMeta() => "ModelImporter:" + NL + "  globalScale: 1" + NL + "  isReadable: 0" + NL;

    public static string AudioMeta(int loadType = 1) => "AudioImporter:" + NL + "  defaultSettings:" + NL + "    loadType: " + loadType + NL;
}
