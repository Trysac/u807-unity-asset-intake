using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Trysac.UnityAssetIntake;

/// <summary>Builds reports of contract tool-report.v1.</summary>
public static class ReportBuilder
{
    /// <summary>The tool name.</summary>
    public const string ToolName = "asset-intake";

    /// <summary>The tool version.</summary>
    public const string ToolVersion = "0.1.0";

    /// <summary>Builds the one-line summary (at most 200 characters).</summary>
    /// <param name="result">The result.</param>
    /// <returns>The summary.</returns>
    public static string Summary(IntakeResult result)
    {
        Guard.NotNull(result, nameof(result));
        var errors = result.Findings.Count(f => f.Severity == "error");
        var warnings = result.Findings.Count(f => f.Severity == "warning");
        var unmeasured = result.Findings.Count(f => f.Rule is "not-measured" or "no-assets");
        return $"{result.Verdict}: {result.Scoped.Count} asset(s), {errors} error(s), {warnings} warning(s), {unmeasured} not measured";
    }

    /// <summary>Builds the report.</summary>
    /// <param name="result">The result.</param>
    /// <param name="manifestName">File name of the manifest (never an absolute path).</param>
    /// <param name="manifestSha">SHA-256 of the manifest.</param>
    /// <param name="configSha">SHA-256 of the limits.</param>
    /// <param name="now">The report time.</param>
    /// <returns>The report.</returns>
    public static JsonObject Build(IntakeResult result, string manifestName, string manifestSha, string configSha, DateTimeOffset now)
    {
        Guard.NotNull(result, nameof(result));
        var findings = new JsonArray();
        foreach (var f in result.Findings)
        {
            findings.Add(new JsonObject
            {
                ["rule"] = f.Rule,
                ["severity"] = f.Severity,
                ["subject"] = Strings.Trunc(f.Subject, 300),
                ["value"] = ToNode(f.Value),
                ["limit"] = ToNode(f.Limit),
                ["message"] = Strings.Trunc(f.Message, 300),
            });
        }
        var inputs = new JsonArray
        {
            new JsonObject { ["path"] = Strings.Trunc(manifestName, 300), ["sha256"] = manifestSha },
        };
        return new JsonObject
        {
            ["tool"] = ToolName,
            ["tool_version"] = ToolVersion,
            ["date"] = Provenance.Timestamp(now),
            ["inputs"] = inputs,
            ["config_sha256"] = configSha,
            ["verdict"] = result.Verdict,
            ["findings"] = findings,
            ["summary"] = Summary(result),
        };
    }

    /// <summary>Converts a finding value to JSON (number, string, boolean or null).</summary>
    /// <param name="value">The value.</param>
    /// <returns>The node, or null.</returns>
    public static JsonNode? ToNode(object? value)
    {
        if (value == null)
        {
            return null;
        }
        if (value is string s)
        {
            return JsonValue.Create(s);
        }
        if (value is bool b)
        {
            return JsonValue.Create(b);
        }
        if (value is int i)
        {
            return JsonValue.Create(i);
        }
        if (value is long l)
        {
            return JsonValue.Create(l);
        }
        if (value is double d)
        {
            return JsonValue.Create(d);
        }
        return JsonValue.Create(Convert.ToString(value, CultureInfo.InvariantCulture));
    }

    /// <summary>Renders the readable summary every command prints.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The text.</returns>
    public static string Render(IntakeResult result)
    {
        Guard.NotNull(result, nameof(result));
        var sb = new StringBuilder();
        sb.AppendLine(FormattableString.Invariant($"verdict: {result.Verdict}"));
        foreach (var f in result.Findings)
        {
            sb.AppendLine(FormattableString.Invariant($"[{f.Severity}] {f.Rule} {f.Subject}: {f.Message}"));
        }
        sb.AppendLine(Summary(result));
        return sb.ToString();
    }
}
