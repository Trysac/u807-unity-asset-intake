namespace Trysac.UnityAssetIntake;

/// <summary>Kind of Unity asset the intake understands.</summary>
public enum AssetType
{
    /// <summary>A texture.</summary>
    Texture,

    /// <summary>A model.</summary>
    Model,

    /// <summary>An audio clip.</summary>
    Audio,
}

/// <summary>Cost of an asset.</summary>
/// <param name="Amount">Amount, or null when unknown (never 0 for unknown).</param>
/// <param name="Unit">USD or credits.</param>
/// <param name="Service">Service name.</param>
/// <param name="Basis">invoice, list_price, estimate or unknown.</param>
public sealed record CostInfo(double? Amount, string Unit, string Service, string Basis);

/// <summary>Limits of one asset type (example values belong in the manifest, not here).</summary>
/// <param name="MaxSize">Maximum texture size.</param>
/// <param name="RequireCompression">Whether textures must be compressed.</param>
/// <param name="ColourSpace">sRGB or linear.</param>
/// <param name="ReadWrite">Expected read/write flag.</param>
/// <param name="Scale">Expected model scale.</param>
/// <param name="AudioLoadType">Expected audio load type.</param>
/// <param name="Platforms">Per-platform overrides of the limits.</param>
public sealed record TypeLimits(
    int? MaxSize,
    bool? RequireCompression,
    string? ColourSpace,
    bool? ReadWrite,
    double? Scale,
    string? AudioLoadType,
    IReadOnlyDictionary<string, TypeLimits> Platforms);

/// <summary>One asset of the manifest.</summary>
/// <param name="Path">Relative path.</param>
/// <param name="Type">Asset type.</param>
/// <param name="Origin">generated, in_engine or sourced.</param>
/// <param name="Plan">Plan of the generating service.</param>
/// <param name="PromptRef">Reference to the prompt.</param>
/// <param name="License">Licence.</param>
/// <param name="SourceUrl">Source URL.</param>
/// <param name="Cost">Cost.</param>
/// <param name="Sha256">Optional SHA-256.</param>
/// <param name="CommercialUse">Optional yes, no or unknown.</param>
/// <param name="NormalMap">Declared as normal map.</param>
public sealed record AssetEntry(
    string Path,
    AssetType Type,
    string Origin,
    string Plan,
    string PromptRef,
    string License,
    string SourceUrl,
    CostInfo Cost,
    string? Sha256,
    string? CommercialUse,
    bool? NormalMap);

/// <summary>A parsed manifest.</summary>
/// <param name="Folders">Folders in scope.</param>
/// <param name="Limits">Limits per asset type.</param>
/// <param name="Assets">Declared assets.</param>
/// <param name="LimitsJson">Raw text of the limits, hashed as config_sha256.</param>
public sealed record Manifest(
    IReadOnlyList<string> Folders,
    IReadOnlyDictionary<AssetType, TypeLimits> Limits,
    IReadOnlyList<AssetEntry> Assets,
    string LimitsJson);

/// <summary>One finding of a report.</summary>
/// <param name="Rule">Rule name.</param>
/// <param name="Severity">info, warning or error.</param>
/// <param name="Subject">Relative path, with an @Platform suffix for overrides.</param>
/// <param name="Value">Measured value or null.</param>
/// <param name="Limit">Limit or null.</param>
/// <param name="Message">Readable message.</param>
public sealed record Finding(string Rule, string Severity, string Subject, object? Value, object? Limit, string Message);

/// <summary>Import settings of one platform override.</summary>
/// <param name="MaxSize">Maximum size, null when unread.</param>
/// <param name="Compressed">Compression flag, null when unread.</param>
public sealed record PlatformSettings(int? MaxSize, bool? Compressed);

/// <summary>Import settings of an asset; null members were not measured.</summary>
public sealed record ImportSettings
{
    /// <summary>Gets the maximum texture size.</summary>
    public int? MaxSize { get; init; }

    /// <summary>Gets whether the texture is compressed.</summary>
    public bool? Compressed { get; init; }

    /// <summary>Gets whether the texture is sRGB.</summary>
    public bool? SRgb { get; init; }

    /// <summary>Gets whether the texture type is normal map.</summary>
    public bool? IsNormalMap { get; init; }

    /// <summary>Gets the read/write flag.</summary>
    public bool? ReadWrite { get; init; }

    /// <summary>Gets the model scale.</summary>
    public double? Scale { get; init; }

    /// <summary>Gets the audio load type name.</summary>
    public string? AudioLoadType { get; init; }

    /// <summary>Gets the platform overrides by platform name.</summary>
    public IReadOnlyDictionary<string, PlatformSettings> Platforms { get; init; } = new Dictionary<string, PlatformSettings>();
}

/// <summary>A rename of an asset.</summary>
/// <param name="From">Current path.</param>
/// <param name="To">New path.</param>
public sealed record RenameOp(string From, string To);

/// <summary>A rename plan.</summary>
/// <param name="Ops">Renames to perform.</param>
/// <param name="Collisions">Paths blocked because two assets would get the same name.</param>
public sealed record RenamePlan(IReadOnlyList<RenameOp> Ops, IReadOnlyList<string> Collisions);

/// <summary>Result of evaluating a manifest.</summary>
/// <param name="Scoped">Assets inside the declared folders.</param>
/// <param name="Findings">Findings.</param>
/// <param name="Plan">Rename plan.</param>
/// <param name="Verdict">pass, fail, advisory or not_measured.</param>
public sealed record IntakeResult(
    IReadOnlyList<AssetEntry> Scoped,
    IReadOnlyList<Finding> Findings,
    RenamePlan Plan,
    string Verdict)
{
    /// <summary>Gets the exit code: 0 pass or advisory, 1 error findings, 3 not measured.</summary>
    public int ExitCode => Verdict switch
    {
        "fail" => 1,
        "not_measured" => 3,
        _ => 0,
    };
}

/// <summary>Reads the import settings of an asset.</summary>
public interface IImportSettingsSource
{
    /// <summary>Reads the settings.</summary>
    /// <param name="asset">The asset.</param>
    /// <returns>The settings, or null when they cannot be read at all.</returns>
    ImportSettings? Read(AssetEntry asset);
}

/// <summary>The asset database operations a rename batch needs (the Unity Editor adapter maps them to AssetDatabase).</summary>
public interface IAssetEditor
{
    /// <summary>Opens an editing batch.</summary>
    void StartAssetEditing();

    /// <summary>Closes the editing batch.</summary>
    void StopAssetEditing();

    /// <summary>Moves an asset keeping its identity.</summary>
    /// <param name="from">Current path.</param>
    /// <param name="destination">New path.</param>
    /// <returns>An empty string on success, otherwise an error text.</returns>
    string MoveAsset(string from, string destination);
}
