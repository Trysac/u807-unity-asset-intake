using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Trysac.UnityAssetIntake;

/// <summary>The contract schemas asset-provenance.v2 (C1) and tool-report.v1 (C5); docs/schemas holds copies of the same text.</summary>
public static class Schemas
{
    /// <summary>Text of the C1 schema.</summary>
    public const string ProvenanceV2Json = """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"https://portafolio.local/contratos/juegos/asset-provenance.v2.schema.json","title":"asset-provenance.v2","description":"Procedencia de un recurso de juego. v1 (los 7 campos de u801) se sigue leyendo; v2 agrega campos opcionales. Los créditos de dos servicios no se suman.","type":"object","required":["origin","tool","plan","prompt_ref","license","source_url","created_at"],"additionalProperties":false,"properties":{"origin":{"enum":["generated","in_engine","sourced"]},"tool":{"type":"string","minLength":1,"maxLength":120},"plan":{"type":"string","maxLength":120},"prompt_ref":{"type":"string","maxLength":200},"license":{"type":"string","maxLength":200},"source_url":{"type":"string","maxLength":500},"created_at":{"type":"string","format":"date-time"},"sha256":{"type":"string","pattern":"^[a-f0-9]{64}$"},"asset":{"type":"string","pattern":"^(?![/\\\\])(?!.*\\.\\.)[^\\\\:]+$","description":"Ruta relativa al proyecto, sin barra inicial, sin .. y sin unidad de Windows."},"commercial_use":{"enum":["yes","no","unknown"]},"cost":{"type":"object","required":["amount","unit","service","basis"],"additionalProperties":false,"properties":{"amount":{"type":["number","null"],"minimum":0},"unit":{"enum":["USD","credits"]},"service":{"type":"string","minLength":1,"maxLength":120},"basis":{"enum":["invoice","list_price","estimate","unknown"]}},"if":{"properties":{"basis":{"const":"unknown"}}},"then":{"properties":{"amount":{"type":"null"}}}}}}""";

    /// <summary>Text of the C5 schema.</summary>
    public const string ToolReportV1Json = """{"$schema":"https://json-schema.org/draft/2020-12/schema","$id":"https://portafolio.local/contratos/juegos/tool-report.v1.schema.json","title":"tool-report.v1","description":"Informe común de herramientas con comando. Los conjuntos MCP conservan su respuesta actual.","type":"object","required":["tool","tool_version","date","inputs","config_sha256","verdict","findings","summary"],"additionalProperties":false,"properties":{"tool":{"type":"string","minLength":1,"maxLength":120},"tool_version":{"type":"string","minLength":1,"maxLength":60},"date":{"type":"string","format":"date-time"},"inputs":{"type":"array","items":{"type":"object","required":["path","sha256"],"additionalProperties":false,"properties":{"path":{"type":"string","minLength":1,"maxLength":300},"sha256":{"type":"string","pattern":"^[a-f0-9]{64}$"}}}},"config_sha256":{"type":"string","pattern":"^[a-f0-9]{64}$"},"verdict":{"enum":["pass","fail","advisory","not_measured"]},"findings":{"type":"array","items":{"type":"object","required":["rule","severity","subject","value","limit","message"],"additionalProperties":false,"properties":{"rule":{"type":"string","minLength":1,"maxLength":120},"severity":{"enum":["info","warning","error"]},"subject":{"type":"string","minLength":1,"maxLength":300},"value":{"type":["number","string","boolean","null"]},"limit":{"type":["number","string","boolean","null"]},"message":{"type":"string","minLength":1,"maxLength":300}}}},"summary":{"type":"string","minLength":1,"maxLength":200,"pattern":"^[^\\n]+$"}}}""";

    /// <summary>Gets the parsed C1 schema.</summary>
    public static JsonElement ProvenanceV2 { get; } = JsonDocument.Parse(ProvenanceV2Json).RootElement;

    /// <summary>Gets the parsed C5 schema.</summary>
    public static JsonElement ToolReport { get; } = JsonDocument.Parse(ToolReportV1Json).RootElement;
}

/// <summary>A small JSON-schema validator for the keywords the contract schemas use.</summary>
public static class SchemaValidator
{
    private static readonly Regex DateTime = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}([.][0-9]+)?(Z|[+-][0-9]{2}:[0-9]{2})$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>Validates an instance.</summary>
    /// <param name="schema">The schema.</param>
    /// <param name="instance">The instance.</param>
    /// <returns>The error messages; empty when valid.</returns>
    public static IReadOnlyList<string> Validate(JsonElement schema, JsonNode instance)
    {
        Guard.NotNull(instance, nameof(instance));
        using var doc = JsonDocument.Parse(instance.ToJsonString());
        var errors = new List<string>();
        Check(schema, doc.RootElement, "$", errors);
        return errors;
    }

    /// <summary>Validates an instance and throws on the first error.</summary>
    /// <param name="schema">The schema.</param>
    /// <param name="instance">The instance.</param>
    /// <exception cref="IntakeException">Code schema-invalid.</exception>
    public static void Require(JsonElement schema, JsonNode instance)
    {
        var errors = Validate(schema, instance);
        if (errors.Count > 0)
        {
            throw new IntakeException("schema-invalid", errors[0]);
        }
    }

    private static bool TypeIs(JsonElement v, string? name) => name switch
    {
        "object" => v.ValueKind == JsonValueKind.Object,
        "array" => v.ValueKind == JsonValueKind.Array,
        "string" => v.ValueKind == JsonValueKind.String,
        "number" => v.ValueKind == JsonValueKind.Number,
        "integer" => v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out _),
        "boolean" => v.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "null" => v.ValueKind == JsonValueKind.Null,
        _ => false,
    };

    private static void Check(JsonElement s, JsonElement v, string path, List<string> errs)
    {
        if (s.TryGetProperty("type", out var t))
        {
            var ok = false;
            if (t.ValueKind == JsonValueKind.Array)
            {
                foreach (var n in t.EnumerateArray())
                {
                    ok |= TypeIs(v, n.GetString());
                }
            }
            else
            {
                ok = TypeIs(v, t.GetString());
            }
            if (!ok)
            {
                errs.Add(path + ": wrong type");
                return;
            }
        }
        if (s.TryGetProperty("const", out var c) && c.GetRawText() != v.GetRawText())
        {
            errs.Add(path + ": not the constant value");
        }
        if (s.TryGetProperty("enum", out var en))
        {
            var found = false;
            foreach (var x in en.EnumerateArray())
            {
                found |= x.GetRawText() == v.GetRawText();
            }
            if (!found)
            {
                errs.Add(path + ": not an allowed value");
            }
        }
        if (s.TryGetProperty("anyOf", out var any))
        {
            var matched = false;
            foreach (var branch in any.EnumerateArray())
            {
                var sub = new List<string>();
                Check(branch, v, path, sub);
                matched |= sub.Count == 0;
            }
            if (!matched)
            {
                errs.Add(path + ": matches no alternative");
            }
        }
        if (s.TryGetProperty("if", out var condition) && s.TryGetProperty("then", out var consequence))
        {
            var unmet = new List<string>();
            Check(condition, v, path, unmet);
            if (unmet.Count == 0)
            {
                Check(consequence, v, path, errs);
            }
        }

        switch (v.ValueKind)
        {
            case JsonValueKind.String:
                CheckString(s, v.GetString()!, path, errs);
                break;
            case JsonValueKind.Number:
                if (s.TryGetProperty("minimum", out var min) && v.GetDouble() < min.GetDouble())
                {
                    errs.Add(path + ": below the minimum");
                }
                break;
            case JsonValueKind.Object:
                CheckObject(s, v, path, errs);
                break;
            case JsonValueKind.Array:
                if (s.TryGetProperty("items", out var items))
                {
                    var i = 0;
                    foreach (var el in v.EnumerateArray())
                    {
                        Check(items, el, $"{path}[{i}]", errs);
                        i++;
                    }
                }
                break;
            default:
                break;
        }
    }

    private static void CheckString(JsonElement s, string str, string path, List<string> errs)
    {
        if (s.TryGetProperty("minLength", out var minLen) && str.Length < minLen.GetInt32())
        {
            errs.Add(path + ": too short");
        }
        if (s.TryGetProperty("maxLength", out var maxLen) && str.Length > maxLen.GetInt32())
        {
            errs.Add(path + ": too long");
        }
        if (s.TryGetProperty("pattern", out var pat) && !Regex.IsMatch(str, pat.GetString()!, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
        {
            errs.Add(path + ": does not match the pattern");
        }
        if (s.TryGetProperty("format", out var fmt))
        {
            var format = fmt.GetString();
            if (format == "date-time" && !(DateTime.IsMatch(str) && DateTimeOffset.TryParse(str, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            {
                errs.Add(path + ": not an ISO date-time");
            }
            else if (format == "relative-path" && !PathRules.IsSafeRelative(str))
            {
                errs.Add(path + ": not a safe relative path");
            }
        }
    }

    private static void CheckObject(JsonElement s, JsonElement v, string path, List<string> errs)
    {
        if (s.TryGetProperty("required", out var req))
        {
            foreach (var r in req.EnumerateArray())
            {
                if (!v.TryGetProperty(r.GetString()!, out _))
                {
                    errs.Add(path + ": missing a required key");
                }
            }
        }
        var hasProps = s.TryGetProperty("properties", out var props);
        if (hasProps)
        {
            foreach (var p in props.EnumerateObject())
            {
                if (v.TryGetProperty(p.Name, out var child))
                {
                    Check(p.Value, child, path + "." + p.Name, errs);
                }
            }
        }
        if (s.TryGetProperty("additionalProperties", out var ap) && ap.ValueKind == JsonValueKind.False)
        {
            foreach (var vp in v.EnumerateObject())
            {
                if (!hasProps || !props.TryGetProperty(vp.Name, out _))
                {
                    errs.Add(path + ": has an unknown key");
                }
            }
        }
    }
}
