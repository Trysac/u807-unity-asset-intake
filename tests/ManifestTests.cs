using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of the manifest parser and the error type.</summary>
public sealed class ManifestTests
{
    [Fact]
    public void ParsesAValidManifest()
    {
        var extra = ""","sha256":"0000000000000000000000000000000000000000000000000000000000000000","commercial_use":"yes","normal_map":true,"cost":{"amount":12.5,"unit":"USD","service":"svc","basis":"invoice"}""";
        var m = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture", extra) }));
        Assert.Equal("Assets/Art", Assert.Single(m.Folders));
        var a = Assert.Single(m.Assets);
        Assert.Equal(12.5, a.Cost.Amount);
        Assert.True(a.NormalMap);
        Assert.Equal("yes", a.CommercialUse);
        Assert.Equal(1024, m.Limits[AssetType.Texture].Platforms["Android"].MaxSize);
        Assert.Equal(1.0, m.Limits[AssetType.Model].Scale);
        Assert.Contains("max_size", m.LimitsJson, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingCostIsUnknownNotZero()
    {
        var m = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") }));
        var cost = m.Assets[0].Cost;
        Assert.Null(cost.Amount);
        Assert.Equal("unknown", cost.Basis);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"limits":{},"assets":[]}""")]
    [InlineData("""{"folders":[],"limits":{},"assets":[]}""")]
    [InlineData("""{"folders":[5],"limits":{},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{},"assets":{}}""")]
    [InlineData("""{"folders":["Assets"],"limits":{},"assets":[],"x":1}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"audio":5},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"video":{}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"max_size":0}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"colour_space":"x"}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"read_write":1}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"model":{"scale":0}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"model":{"scale":"big"}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"platforms":[]}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"platforms":{"":{}}}},"assets":[]}""")]
    [InlineData("""{"folders":["Assets"],"limits":{"texture":{"platforms":{"Android":{"platforms":{}}}}},"assets":[]}""")]
    public void MalformedManifestsAreRejected(string json)
    {
        var ex = Assert.Throws<IntakeException>(() => ManifestParser.Parse(json));
        Assert.Equal("manifest-invalid", ex.Code);
    }

    [Theory]
    [InlineData(""","bogus":1""")]
    [InlineData(",\"sha256\":\"zz\"")]
    [InlineData(",\"commercial_use\":\"maybe\"")]
    [InlineData(",\"normal_map\":\"yes\"")]
    [InlineData(""","cost":5""")]
    [InlineData(""","cost":{"unit":"EUR","service":"s"}""")]
    [InlineData(""","cost":{"unit":"USD","service":"s","amount":-1}""")]
    [InlineData(""","cost":{"unit":"USD","service":"s","amount":"x"}""")]
    [InlineData(""","cost":{"unit":"USD","service":"s","basis":"unknown","amount":3}""")]
    [InlineData(""","plan":5""")]
    public void BadAssetFieldsAreRejected(string extra)
    {
        var json = Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture", extra) });
        var ex = Assert.Throws<IntakeException>(() => ManifestParser.Parse(json));
        Assert.Equal("manifest-invalid", ex.Code);
    }

    [Theory]
    [InlineData("../evil.png", "texture")]
    [InlineData("C:/x.png", "texture")]
    [InlineData("/abs.png", "texture")]
    [InlineData("a//b.png", "texture")]
    [InlineData("Assets/Art/a.png", "video")]
    public void BadPathsAndTypesAreRejected(string path, string type)
    {
        var json = Fx.Manifest(new List<string> { Fx.Asset(path, type) });
        Assert.Throws<IntakeException>(() => ManifestParser.Parse(json));
    }

    [Fact]
    public void BackslashPathIsRejected()
    {
        var path = "a" + new string((char)92, 1) + "b.png";
        Assert.False(PathRules.IsSafeRelative(path));
        Assert.False(PathRules.IsSafeRelative(string.Empty));
        Assert.False(PathRules.IsSafeRelative("a/./b"));
        Assert.False(PathRules.IsSafeRelative("a" + (char)7 + "b"));
        Assert.True(PathRules.IsSafeRelative("Assets/my cool mesh.fbx"));
    }

    [Fact]
    public void OversizedAndDeepInputsAreRejected()
    {
        var big = Assert.Throws<IntakeException>(() => ManifestParser.Parse(new string('x', 1_000_001)));
        Assert.Equal("input-too-large", big.Code);
        var deep = new string('[', 40) + new string(']', 40);
        Assert.Equal("manifest-invalid", Assert.Throws<IntakeException>(() => ManifestParser.Parse(deep)).Code);
        Assert.Throws<ArgumentNullException>(() => ManifestParser.Parse(null!));
    }

    [Fact]
    public void ExceptionKeepsCodeMessageAndCause()
    {
        var cause = new InvalidOperationException("cause");
        Assert.Equal("intake-error", new IntakeException().Code);
        Assert.Equal("custom", new IntakeException("custom").Message);
        Assert.Same(cause, new IntakeException("custom", cause).InnerException);
        Assert.Equal("c", new IntakeException("c", "m", cause).Code);
        Assert.Equal(200, new IntakeException("c", new string('y', 500)).Message.Length);
    }
}
