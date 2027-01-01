using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetIntake;

/// <summary>Parses and validates the manifest.</summary>
public static class ManifestParser
{
    /// <summary>Maximum manifest size in characters.</summary>
    public const int MaxChars = 1_000_000;

    private const int MaxAssets = 10_000;
    private const int MaxFolders = 100;
    private static readonly string[] Origins = ["generated", "in_engine", "sourced"];
    private static readonly string[] Units = ["USD", "credits"];
    private static readonly string[] Bases = ["invoice", "list_price", "estimate", "unknown"];
    private static readonly string[] Commercial = ["yes", "no", "unknown"];
    private static readonly string[] Colours = ["sRGB", "linear"];
    private static readonly string[] Loads = ["DecompressOnLoad", "CompressedInMemory", "Streaming"];
    private static readonly Regex Hex64 = new(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Parses a manifest.</summary>
    /// <param name="json">The manifest text.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="IntakeException">Code manifest-invalid, or input-too-large over 1000000 characters.</exception>
    public static Manifest Parse(string json)
    {
        Guard.NotNull(json, nameof(json));
        if (json.Length > MaxChars)
        {
            throw new IntakeException("input-too-large", "manifest exceeds 1000000 characters");
        }
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (JsonException ex)
        {
            throw new IntakeException("manifest-invalid", "manifest is not valid JSON", ex);
        }
        using (doc)
        {
            return Build(doc.RootElement);
        }
    }

    internal static AssetType? ParseType(string name) => name switch
    {
        "texture" => AssetType.Texture,
        "model" => AssetType.Model,
        "audio" => AssetType.Audio,
        _ => null,
    };

    private static Manifest Build(JsonElement element)
    {
        var root = new Obj(element, "manifest");
        var folders = ReadFolders(root);
        var limits = ReadLimitsMap(root, out var limitsJson);
        var assets = ReadAssets(root);
        root.Done();
        return new Manifest(folders, limits, assets, limitsJson);
    }

    private static List<string> ReadFolders(Obj root)
    {
        if (!root.TryGet("folders", out var fe) || fe.ValueKind != JsonValueKind.Array || fe.GetArrayLength() == 0 || fe.GetArrayLength() > MaxFolders)
        {
            throw Obj.Bad("manifest.folders must be a non-empty array");
        }
        var list = new List<string>();
        foreach (var item in fe.EnumerateArray())
        {
            var p = item.ValueKind == JsonValueKind.String ? item.GetString()!.TrimEnd('/') : string.Empty;
            if (!PathRules.IsSafeRelative(p))
            {
                throw Obj.Bad("manifest.folders holds an unsafe path");
            }
            list.Add(p);
        }
        return list;
    }

    private static Dictionary<AssetType, TypeLimits> ReadLimitsMap(Obj root, out string limitsJson)
    {
        if (!root.TryGet("limits", out var le) || le.ValueKind != JsonValueKind.Object)
        {
            throw Obj.Bad("manifest.limits must be an object");
        }
        limitsJson = le.GetRawText();
        var map = new Dictionary<AssetType, TypeLimits>();
        foreach (var p in le.EnumerateObject())
        {
            var type = ParseType(p.Name) ?? throw Obj.Bad("manifest.limits has an unknown asset type");
            map[type] = ReadLimits(p.Value, "limits.type", true);
        }
        return map;
    }

    /// <summary>Unity wrote iOS as "iPhone" in older projects and writes "iOS" now; both mean one platform.</summary>
    internal static string PlatformName(string name) => name == "iPhone" ? "iOS" : name;

    private static TypeLimits ReadLimits(JsonElement element, string where, bool allowPlatforms)
    {
        var o = new Obj(element, where);
        var maxSize = o.OptInt("max_size");
        var compression = o.OptBool("require_compression");
        var colour = o.OptChoice("colour_space", Colours);
        var readWrite = o.OptBool("read_write");
        var scale = o.OptNumber("scale", false);
        var load = o.OptChoice("audio_load_type", Loads);
        var platforms = new Dictionary<string, TypeLimits>(StringComparer.Ordinal);
        if (allowPlatforms && o.TryGet("platforms", out var pe))
        {
            if (pe.ValueKind != JsonValueKind.Object)
            {
                throw Obj.Bad(where + ".platforms must be an object");
            }
            foreach (var p in pe.EnumerateObject())
            {
                if (p.Name.Length == 0 || p.Name.Length > 40)
                {
                    throw Obj.Bad(where + ".platforms has an invalid name");
                }
                var name = PlatformName(p.Name);
                if (platforms.ContainsKey(name))
                {
                    throw Obj.Bad(where + ".platforms names the same platform twice");
                }
                platforms[name] = ReadLimits(p.Value, where + ".platform", false);
            }
        }
        o.Done();
        return new TypeLimits(maxSize, compression, colour, readWrite, scale, load, platforms);
    }

    private static List<AssetEntry> ReadAssets(Obj root)
    {
        if (!root.TryGet("assets", out var ae) || ae.ValueKind != JsonValueKind.Array || ae.GetArrayLength() > MaxAssets)
        {
            throw Obj.Bad("manifest.assets must be an array of at most 10000 items");
        }
        var list = new List<AssetEntry>();
        foreach (var item in ae.EnumerateArray())
        {
            list.Add(ReadAsset(item));
        }
        return list;
    }

    private static AssetEntry ReadAsset(JsonElement item)
    {
        var o = new Obj(item, "asset");
        var path = o.Str("path", 260);
        if (!PathRules.IsSafeRelative(path))
        {
            throw Obj.Bad("asset.path must be relative without .. or backslash");
        }
        var type = ParseType(o.Str("type")) ?? throw Obj.Bad("asset.type is unknown");
        var origin = o.Choice("origin", Origins);
        var plan = o.Str("plan", 120);
        var prompt = o.Str("prompt_ref", 200);
        var license = o.Str("license", 200);
        var source = o.Str("source_url", 500);
        var cost = ReadCost(o);
        var sha = o.OptStr("sha256", 64);
        if (sha != null && !Hex64.IsMatch(sha))
        {
            throw Obj.Bad("asset.sha256 must be 64 lowercase hex characters");
        }
        var commercial = o.OptChoice("commercial_use", Commercial);
        var normal = o.OptBool("normal_map");
        o.Done();
        return new AssetEntry(path, type, origin, plan, prompt, license, source, cost, sha, commercial, normal);
    }

    private static CostInfo ReadCost(Obj asset)
    {
        if (!asset.TryGet("cost", out var ce))
        {
            return new CostInfo(null, "USD", "unknown", "unknown");
        }
        var c = new Obj(ce, "asset.cost");
        var amount = c.OptNumber("amount", true);
        var unit = c.Choice("unit", Units);
        var service = c.Str("service", 120);
        if (service.Length == 0)
        {
            throw Obj.Bad("asset.cost.service must not be empty");
        }

        var basis = c.OptChoice("basis", Bases) ?? "unknown";
        c.Done();
        if (basis == "unknown" && amount.HasValue)
        {
            throw Obj.Bad("asset.cost.basis unknown requires a null amount");
        }
        return new CostInfo(amount, unit, service, basis);
    }
}

internal sealed class Obj
{
    private readonly JsonElement _element;
    private readonly string _where;
    private readonly HashSet<string> _used = new(StringComparer.Ordinal);

    public Obj(JsonElement element, string where)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Bad(where + " must be an object");
        }
        _element = element;
        _where = where;
    }

    public static IntakeException Bad(string message) => new("manifest-invalid", message);

    public bool TryGet(string name, out JsonElement value)
    {
        _used.Add(name);
        return _element.TryGetProperty(name, out value) && value.ValueKind != JsonValueKind.Null;
    }

    public string Str(string name, int max = 2000) => OptStr(name, max) ?? throw Bad($"{_where}.{name} is required");

    public string? OptStr(string name, int max = 2000)
    {
        if (!TryGet(name, out var v))
        {
            return null;
        }
        var s = v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        if (s == null || s.Length > max)
        {
            throw Bad($"{_where}.{name} must be a string of at most {max} characters");
        }
        return s;
    }

    public string Choice(string name, string[] allowed) => OptChoice(name, allowed) ?? throw Bad($"{_where}.{name} is required");

    public string? OptChoice(string name, string[] allowed)
    {
        var s = OptStr(name);
        if (s != null && Array.IndexOf(allowed, s) < 0)
        {
            throw Bad($"{_where}.{name} is not an allowed value");
        }
        return s;
    }

    public int? OptInt(string name)
    {
        if (!TryGet(name, out var v))
        {
            return null;
        }
        if (v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var n) || n <= 0)
        {
            throw Bad($"{_where}.{name} must be a positive integer");
        }
        return n;
    }

    public bool? OptBool(string name)
    {
        if (!TryGet(name, out var v))
        {
            return null;
        }
        if (v.ValueKind == JsonValueKind.True)
        {
            return true;
        }
        if (v.ValueKind == JsonValueKind.False)
        {
            return false;
        }
        throw Bad($"{_where}.{name} must be a boolean");
    }

    public double? OptNumber(string name, bool allowZero)
    {
        if (!TryGet(name, out var v))
        {
            return null;
        }
        if (v.ValueKind != JsonValueKind.Number)
        {
            throw Bad($"{_where}.{name} must be a number");
        }
        var d = v.GetDouble();
        if (d < 0 || (d == 0 && !allowZero))
        {
            throw Bad($"{_where}.{name} is out of range");
        }
        return d;
    }

    public void Done()
    {
        foreach (var p in _element.EnumerateObject())
        {
            if (!_used.Contains(p.Name))
            {
                throw Bad($"{_where} has an unknown key");
            }
        }
    }
}
