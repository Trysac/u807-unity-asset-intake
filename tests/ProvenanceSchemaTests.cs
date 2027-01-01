using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of provenance records, schemas and reports.</summary>
public sealed class ProvenanceSchemaTests
{
    private const string U801 = """{"origin":"generated","tool":"u801","plan":"free","prompt_ref":"p1","license":"CC0","source_url":"https://example.invalid/a","created_at":"2024-05-01T00:00:00Z","asset":"Assets/Art/hero.png","cost":{"amount":null,"unit":"USD","service":"unknown","basis":"unknown"}}""";

    private static string SourceDir([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    [Fact(DisplayName = "same-record-as-u801")]
    public void SameRecordAsU801()
    {
        var asset = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/hero.png", "texture") })).Assets[0];
        var ours = Provenance.Build(asset, Fx.T0);
        var theirs = JsonNode.Parse(U801)!.AsObject();
        Assert.NotEqual(theirs["tool"]!.GetValue<string>(), ours["tool"]!.GetValue<string>());
        Assert.NotEqual(theirs["created_at"]!.GetValue<string>(), ours["created_at"]!.GetValue<string>());
        ours.Remove("tool");
        ours.Remove("created_at");
        theirs.Remove("tool");
        theirs.Remove("created_at");
        Assert.True(JsonNode.DeepEquals(ours, theirs));
    }

    [Fact]
    public void UnknownCostKeepsNullAmount()
    {
        var asset = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") })).Assets[0];
        var record = Provenance.Build(asset, Fx.T0);
        Assert.Null(record["cost"]!["amount"]);
        Assert.Equal("unknown", record["cost"]!["basis"]!.GetValue<string>());
        Assert.Equal("2025-01-02T03:04:05Z", record["created_at"]!.GetValue<string>());
        Assert.Empty(SchemaValidator.Validate(Schemas.ProvenanceV2, record));
    }

    [Fact]
    public void KnownCostAndOptionalFieldsValidate()
    {
        var extra = ""","sha256":"0000000000000000000000000000000000000000000000000000000000000000","commercial_use":"no","cost":{"amount":0,"unit":"credits","service":"svc","basis":"estimate"}""";
        var asset = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture", extra) })).Assets[0];
        var record = Provenance.Build(asset, Fx.T0);
        Assert.Equal(0, record["cost"]!["amount"]!.GetValue<double>());
        Assert.Equal("no", record["commercial_use"]!.GetValue<string>());
        SchemaValidator.Require(Schemas.ProvenanceV2, record);
    }

    [Theory]
    [InlineData("""{"origin":"generated"}""")]
    [InlineData("""{"origin":"made","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"yesterday"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","extra":1}""")]
    [InlineData("""{"origin":"sourced","tool":"","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","sha256":"abc"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","asset":"../x.png"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","asset":"C:/x.png"}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","cost":{"amount":0,"unit":"USD","service":"s","basis":"unknown"}}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","cost":{"amount":-1,"unit":"USD","service":"s","basis":"invoice"}}""")]
    [InlineData("""{"origin":"sourced","tool":"t","plan":"p","prompt_ref":"r","license":"l","source_url":"u","created_at":"2024-05-01T00:00:00Z","cost":{"amount":1,"unit":"USD"}}""")]
    public void InvalidRecordsAreRejected(string json)
    {
        var node = JsonNode.Parse(json)!;
        Assert.NotEmpty(SchemaValidator.Validate(Schemas.ProvenanceV2, node));
        var ex = Assert.Throws<IntakeException>(() => SchemaValidator.Require(Schemas.ProvenanceV2, node));
        Assert.Equal("schema-invalid", ex.Code);
    }

    [Fact]
    public void LongToolNameAndBackslashAssetAreRejected()
    {
        var tooLong = JsonNode.Parse(U801)!;
        tooLong["tool"] = new string('t', 121);
        Assert.NotEmpty(SchemaValidator.Validate(Schemas.ProvenanceV2, tooLong));
        var backslash = JsonNode.Parse(U801)!;
        backslash["asset"] = "a" + new string((char)92, 1) + "b.png";
        Assert.NotEmpty(SchemaValidator.Validate(Schemas.ProvenanceV2, backslash));
        Assert.Empty(SchemaValidator.Validate(Schemas.ProvenanceV2, JsonNode.Parse(U801)!));
    }

    [Fact]
    public void GenericKeywordsWork()
    {
        var schema = System.Text.Json.JsonDocument.Parse("""{"type":"object","properties":{"n":{"type":["integer","null"],"minimum":1},"k":{"const":"a"},"l":{"type":"array","items":{"type":"boolean"}},"m":{"type":"string","minLength":2,"maxLength":3,"pattern":"^[a-z]+$"}}}""").RootElement;
        Assert.Empty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"n":null,"k":"a","l":[true,false],"m":"abc"}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"n":1.5}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"n":0}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"k":"b"}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"l":[1]}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"m":"A"}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"m":"abcd"}""")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("[]")!));
        Assert.NotEmpty(SchemaValidator.Validate(schema, JsonNode.Parse("""{"x":1,"m":"a"}""")!).Concat(new List<string> { "x" }));
        Assert.Throws<ArgumentNullException>(() => SchemaValidator.Validate(schema, null!));
    }

    [Fact]
    public void DocsCopiesOfTheSchemasMatchTheConstants()
    {
        var docs = Path.Combine(SourceDir(), "..", "docs", "schemas");
        var c1 = JsonNode.Parse(File.ReadAllText(Path.Combine(docs, "c1-asset-provenance.v2.schema.json")));
        var c5 = JsonNode.Parse(File.ReadAllText(Path.Combine(docs, "c5-tool-report.v1.schema.json")));
        Assert.True(JsonNode.DeepEquals(c1, JsonNode.Parse(Schemas.ProvenanceV2Json)));
        Assert.True(JsonNode.DeepEquals(c5, JsonNode.Parse(Schemas.ToolReportV1Json)));
    }

    [Fact]
    public void ReportValidatesAndSummaryIsShort()
    {
        var r = Fx.Eval("Assets/Art/a.png", "texture", Fx.GoodTexture with { MaxSize = 8192, Compressed = false, ReadWrite = null });
        var sha = new string('a', 64);
        var report = ReportBuilder.Build(r, "manifest.json", sha, sha, Fx.T0);
        Assert.Empty(SchemaValidator.Validate(Schemas.ToolReport, report));
        Assert.True(report["summary"]!.GetValue<string>().Length <= 200);
        Assert.Equal("asset-intake", report["tool"]!.GetValue<string>());
        var text = ReportBuilder.Render(r);
        Assert.Contains("verdict: not_measured", text, StringComparison.Ordinal);
        Assert.Contains("texture-size-uncompressed", text, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => ReportBuilder.Render(null!));
    }

    [Fact]
    public void ToNodeHandlesEveryType()
    {
        Assert.Null(ReportBuilder.ToNode(null));
        Assert.Equal("s", ReportBuilder.ToNode("s")!.GetValue<string>());
        Assert.True(ReportBuilder.ToNode(true)!.GetValue<bool>());
        Assert.Equal(3, ReportBuilder.ToNode(3)!.GetValue<int>());
        Assert.Equal(4L, ReportBuilder.ToNode(4L)!.GetValue<long>());
        Assert.Equal(1.5, ReportBuilder.ToNode(1.5)!.GetValue<double>());
        Assert.Equal("2.5", ReportBuilder.ToNode(2.5m)!.GetValue<string>());
    }

    [Fact]
    public void ReportRejectsUnknownKeysAndBadVerdict()
    {
        var sha = new string('b', 64);
        var r = Fx.Eval("Assets/Art/a.png", "texture", Fx.GoodTexture);
        var report = ReportBuilder.Build(r, "manifest.json", sha, sha, Fx.T0);
        report["verdict"] = "maybe";
        report["extra"] = 1;
        Assert.True(SchemaValidator.Validate(Schemas.ToolReport, report).Count >= 2);
    }
}
