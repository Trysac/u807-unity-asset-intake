using System.Globalization;
using System.Text.Json.Nodes;

namespace Trysac.UnityAssetIntake;

/// <summary>Builds provenance records of contract asset-provenance.v2.</summary>
public static class Provenance
{
    /// <summary>The tool name written in records.</summary>
    public const string ToolName = "asset-intake";

    /// <summary>Formats an ISO date-time in UTC.</summary>
    /// <param name="now">The time.</param>
    /// <returns>The text.</returns>
    public static string Timestamp(DateTimeOffset now) =>
        now.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    /// <summary>Builds the record of an asset; an unknown cost keeps amount null, never 0.</summary>
    /// <param name="asset">The asset.</param>
    /// <param name="now">The time of registration.</param>
    /// <returns>The record.</returns>
    public static JsonObject Build(AssetEntry asset, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(asset);
        var cost = new JsonObject
        {
            ["amount"] = asset.Cost.Amount.HasValue ? JsonValue.Create(asset.Cost.Amount.Value) : null,
            ["unit"] = asset.Cost.Unit,
            ["service"] = asset.Cost.Service,
            ["basis"] = asset.Cost.Basis,
        };
        var record = new JsonObject
        {
            ["origin"] = asset.Origin,
            ["tool"] = ToolName,
            ["plan"] = asset.Plan,
            ["prompt_ref"] = asset.PromptRef,
            ["license"] = asset.License,
            ["source_url"] = asset.SourceUrl,
            ["created_at"] = Timestamp(now),
            ["asset"] = asset.Path,
            ["cost"] = cost,
        };
        if (asset.Sha256 != null)
        {
            record["sha256"] = asset.Sha256;
        }
        if (asset.CommercialUse != null)
        {
            record["commercial_use"] = asset.CommercialUse;
        }
        return record;
    }
}
