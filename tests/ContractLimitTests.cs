using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>The contract copies are the originals and the core refuses what the contracts refuse.</summary>
public sealed class ContractLimitTests
{
    [Theory]
    [InlineData("c1-asset-provenance.v2", "bc2a6f0acf6c548bf921c1b38fde69f9fbb719ae6b9011c7070aed4d5ad43204")]
    [InlineData("c5-tool-report.v1", "f02112787ac614e62a795cd60e159a6399c6a4866e74eb1d4458455fc00cd3a2")]
    public void SchemaCopiesAreTheOriginalContracts(string name, string sha)
    {
        var text = File.ReadAllText(Path.Combine(ProvenanceSchemaTests.SourceDir(), "..", "docs", "schemas", name + ".schema.json"));
        var bytes = Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Equal(sha, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [Fact]
    public void AnAmountWithAnUnknownBasisIsRejected()
    {
        var record = Provenance.Build(ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") })).Assets[0], Fx.T0);
        record["cost"] = JsonNode.Parse("""{"amount":1.5,"unit":"USD","service":"shop","basis":"unknown"}""");
        Assert.NotEmpty(SchemaValidator.Validate(Schemas.ProvenanceV2, record));
        record["cost"]!["amount"] = null;
        Assert.Empty(SchemaValidator.Validate(Schemas.ProvenanceV2, record));
        record["cost"] = JsonNode.Parse("""{"amount":1.5,"unit":"USD","service":"shop","basis":"invoice"}""");
        Assert.Empty(SchemaValidator.Validate(Schemas.ProvenanceV2, record));
    }

    [Theory]
    [InlineData("plan", 120)]
    [InlineData("prompt_ref", 200)]
    [InlineData("license", 200)]
    [InlineData("source_url", 500)]
    public void TextsLongerThanTheContractAreRefusedWhenRead(string key, int max)
    {
        string With(int length)
        {
            var root = JsonNode.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") }))!;
            root["assets"]![0]![key] = new string('x', length);
            return root.ToJsonString();
        }

        Assert.Single(ManifestParser.Parse(With(max)).Assets);
        Assert.Throws<IntakeException>(() => ManifestParser.Parse(With(max + 1)));
    }

    [Theory]
    [InlineData("Assets/a:b.png")]
    [InlineData("Assets/a..b.png")]
    public void PathsTheContractRefusesAreUnsafe(string path) => Assert.False(PathRules.IsSafeRelative(path));

    [Fact]
    public void AnErrorWinsOverAMissingMeasure()
    {
        var r = Fx.Eval("Assets/Art/a.png", "texture", Fx.GoodTexture with { MaxSize = 8192, Compressed = false, ReadWrite = null });
        Assert.Contains(r.Findings, f => f.Rule == "not-measured");
        Assert.Equal("fail", r.Verdict);
        Assert.Equal(1, r.ExitCode);
    }
}
