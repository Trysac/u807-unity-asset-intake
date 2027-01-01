namespace Trysac.UnityAssetIntake;

/// <summary>Evaluates a manifest against the import settings of its assets.</summary>
public static class Intake
{
    /// <summary>Evaluates the manifest; assets outside the declared folders are neither reported nor renamed.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="source">Where import settings come from.</param>
    /// <returns>The result with findings, rename plan and verdict.</returns>
    public static IntakeResult Evaluate(Manifest manifest, IImportSettingsSource source)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(source);
        var scoped = manifest.Assets.Where(a => InScope(manifest.Folders, a.Path)).ToList();
        var findings = new List<Finding>();
        var plan = RenamePlanner.Plan(scoped.Select(a => a.Path).ToList());
        var collisions = new HashSet<string>(plan.Collisions, StringComparer.Ordinal);
        var missing = new HashSet<AssetType>();
        foreach (var a in scoped)
        {
            var target = RenamePlanner.Target(a.Path);
            if (!string.Equals(target, a.Path, StringComparison.Ordinal))
            {
                Rules.Add(findings, "name-has-space", "error", a.Path, a.Path[(a.Path.LastIndexOf('/') + 1)..], "no whitespace", "rename to " + target);
            }
            if (collisions.Contains(a.Path))
            {
                Rules.Add(findings, "name-collision", "error", a.Path, target, null, "another asset would get the same name; nothing is renamed");
            }
            if (!manifest.Limits.TryGetValue(a.Type, out var limits))
            {
                if (missing.Add(a.Type))
                {
                    Rules.Add(findings, "no-limit", "error", a.Type.ToString().ToUpperInvariant(), null, null, "the limits file has no limit for this asset type");
                }
                continue;
            }
            var settings = source.Read(a);
            if (settings == null)
            {
                Rules.NotMeasured(findings, a.Path, "import settings", null);
                continue;
            }
            Rules.Check(a, limits, settings, findings);
        }
        if (scoped.Count == 0)
        {
            Rules.Add(findings, "no-assets", "info", "manifest", 0, null, "no asset in scope; empty input is never a pass");
        }
        var unmeasured = findings.Exists(f => f.Rule is "not-measured" or "no-assets");
        string verdict;
        if (unmeasured)
        {
            verdict = "not_measured";
        }
        else if (findings.Exists(f => f.Severity == "error"))
        {
            verdict = "fail";
        }
        else if (findings.Exists(f => f.Severity == "warning"))
        {
            verdict = "advisory";
        }
        else
        {
            verdict = "pass";
        }
        return new IntakeResult(scoped, findings, plan, verdict);
    }

    private static bool InScope(IReadOnlyList<string> folders, string path)
    {
        foreach (var f in folders)
        {
            if (path.StartsWith(f + "/", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }
}

internal static class Rules
{
    private const double ScaleTolerance = 1e-6;

    public static void Add(List<Finding> f, string rule, string severity, string subject, object? value, object? limit, string message)
    {
        f.Add(new Finding(rule, severity, subject, value, limit, Strings.Trunc(message)));
    }

    public static void NotMeasured(List<Finding> f, string subject, string what, object? limit)
    {
        Add(f, "not-measured", "info", subject, null, limit, what + " could not be read");
    }

    public static void Check(AssetEntry asset, TypeLimits limits, ImportSettings s, List<Finding> f)
    {
        if (asset.Type == AssetType.Texture)
        {
            Texture(asset, limits, s, f);
        }
        else if (asset.Type == AssetType.Model)
        {
            if (limits.Scale is double want)
            {
                if (s.Scale is double got)
                {
                    if (Math.Abs(got - want) > ScaleTolerance)
                    {
                        Add(f, "model-scale", "error", asset.Path, got, want, "model scale differs from the model rule");
                    }
                }
                else
                {
                    NotMeasured(f, asset.Path, "model scale", want);
                }
            }
            ReadWrite(asset.Path, limits.ReadWrite, s.ReadWrite, f);
        }
        else
        {
            Audio(asset, limits, s, f);
        }
    }

    private static void Texture(AssetEntry a, TypeLimits lim, ImportSettings s, List<Finding> f)
    {
        var requireCompression = lim.RequireCompression ?? false;
        Size(a.Path, s.MaxSize, s.Compressed, lim.MaxSize, requireCompression, true, f);
        foreach (var kv in s.Platforms.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var pl = lim.Platforms.TryGetValue(kv.Key, out var p) ? p : null;
            Size(a.Path + "@" + kv.Key, kv.Value.MaxSize, kv.Value.Compressed, pl?.MaxSize ?? lim.MaxSize, pl?.RequireCompression ?? requireCompression, false, f);
        }
        Colour(a, lim, s, f);
        ReadWrite(a.Path, lim.ReadWrite, s.ReadWrite, f);
    }

    private static void Size(string subject, int? size, bool? compressed, int? maxLimit, bool requireCompression, bool reportMissing, List<Finding> f)
    {
        if (reportMissing && maxLimit.HasValue && !size.HasValue)
        {
            NotMeasured(f, subject, "max texture size", maxLimit);
        }
        if (reportMissing && requireCompression && !compressed.HasValue)
        {
            NotMeasured(f, subject, "texture compression", true);
        }
        var tooLarge = size.HasValue && maxLimit.HasValue && size.Value > maxLimit.Value;
        var uncompressed = requireCompression && compressed == false;
        if (tooLarge && uncompressed)
        {
            Add(f, "texture-size-uncompressed", "error", subject, size, maxLimit, $"TEXTURE_TOO_LARGE and TEXTURE_UNCOMPRESSED: size {size} is over {maxLimit} and the texture is not compressed");
        }
        else if (tooLarge)
        {
            Add(f, "texture-size", "error", subject, size, maxLimit, $"TEXTURE_TOO_LARGE: size {size} is over {maxLimit}");
        }
        else if (uncompressed)
        {
            Add(f, "texture-compression", "error", subject, false, true, "TEXTURE_UNCOMPRESSED: the texture is not compressed");
        }
    }

    private static void Colour(AssetEntry a, TypeLimits lim, ImportSettings s, List<Finding> f)
    {
        var normal = a.NormalMap ?? s.IsNormalMap;
        if (normal == null)
        {
            NotMeasured(f, a.Path, "texture type", null);
            return;
        }
        if (normal == true)
        {
            if (s.SRgb == null)
            {
                NotMeasured(f, a.Path, "sRGB flag", "linear");
            }
            else if (s.SRgb == true)
            {
                Add(f, "normal-as-colour", "error", a.Path, "sRGB", "linear", "a normal map is imported as sRGB colour; it must be linear");
            }
            return;
        }
        if (lim.ColourSpace == null)
        {
            return;
        }
        if (s.SRgb == null)
        {
            NotMeasured(f, a.Path, "sRGB flag", lim.ColourSpace);
            return;
        }
        var want = string.Equals(lim.ColourSpace, "sRGB", StringComparison.Ordinal);
        if (s.SRgb != want)
        {
            Add(f, "colour-space", "error", a.Path, s.SRgb.Value ? "sRGB" : "linear", lim.ColourSpace, "colour space differs from the texture rule");
        }
    }

    private static void ReadWrite(string subject, bool? limit, bool? value, List<Finding> f)
    {
        if (limit == null)
        {
            return;
        }
        if (value == null)
        {
            NotMeasured(f, subject, "read/write flag", limit);
        }
        else if (value != limit)
        {
            Add(f, "read-write", "error", subject, value, limit, "read/write flag differs from the type rule");
        }
    }

    private static void Audio(AssetEntry a, TypeLimits lim, ImportSettings s, List<Finding> f)
    {
        if (lim.AudioLoadType == null)
        {
            return;
        }
        if (s.AudioLoadType == null)
        {
            NotMeasured(f, a.Path, "audio load setting", lim.AudioLoadType);
        }
        else if (!string.Equals(s.AudioLoadType, lim.AudioLoadType, StringComparison.Ordinal))
        {
            Add(f, "audio-settings", "error", a.Path, s.AudioLoadType, lim.AudioLoadType, "audio load setting differs from the type rule");
        }
    }
}
