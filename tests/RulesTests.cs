using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of the rules, verdicts and scope.</summary>
public sealed class RulesTests
{
    private const string P = "Assets/Art/a.png";

    [Fact]
    public void WithinLimitsPasses()
    {
        var r = Fx.Eval(P, "texture", Fx.GoodTexture);
        Assert.Equal("pass", r.Verdict);
        Assert.Equal(0, r.ExitCode);
        Assert.Empty(r.Findings);
    }

    [Fact]
    public void TextureOf8192x8192ImportedUncompressedIsAnError()
    {
        var r = Fx.Eval(P, "texture", Fx.GoodTexture with { MaxSize = 8192, Compressed = false });
        var f = Assert.Single(r.Findings);
        Assert.Equal("texture-size-uncompressed", f.Rule);
        Assert.Equal("error", f.Severity);
        Assert.Equal(1, r.ExitCode);
    }

    [Fact(DisplayName = "u512-parity")]
    public void U512Parity()
    {
        var large = Assert.Single(Fx.Eval(P, "texture", Fx.GoodTexture with { MaxSize = 4096 }).Findings);
        Assert.Equal("texture-size", large.Rule);
        Assert.Contains("TEXTURE_TOO_LARGE", large.Message, StringComparison.Ordinal);
        var plain = Assert.Single(Fx.Eval(P, "texture", Fx.GoodTexture with { Compressed = false }).Findings);
        Assert.Equal("texture-compression", plain.Rule);
        Assert.Contains("TEXTURE_UNCOMPRESSED", plain.Message, StringComparison.Ordinal);
        Assert.Empty(Fx.Eval(P, "texture", Fx.GoodTexture with { MaxSize = 2048 }).Findings);
        var both = Assert.Single(Fx.Eval(P, "texture", Fx.GoodTexture with { MaxSize = 4096, Compressed = false }).Findings);
        Assert.Contains("TEXTURE_TOO_LARGE", both.Message, StringComparison.Ordinal);
        Assert.Contains("TEXTURE_UNCOMPRESSED", both.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NormalMapSetToSrgbIsAnErrorAndNothingChanges()
    {
        var settings = Fx.GoodTexture with { IsNormalMap = true, SRgb = true };
        var before = settings with { };
        var r = Fx.Eval(P, "texture", settings, ""","normal_map":true""");
        var f = Assert.Single(r.Findings);
        Assert.Equal("normal-as-colour", f.Rule);
        Assert.Equal("error", f.Severity);
        Assert.Equal(before, settings);
        Assert.Empty(r.Plan.Ops);
        Assert.Empty(Fx.Eval(P, "texture", Fx.GoodTexture with { SRgb = false }, ""","normal_map":true""").Findings);
    }

    [Fact]
    public void AndroidOverrideSubjectEndsWithPlatform()
    {
        var settings = Fx.GoodTexture with { Platforms = new Dictionary<string, PlatformSettings> { ["Android"] = new PlatformSettings(4096, true) } };
        var f = Assert.Single(Fx.Eval(P, "texture", settings).Findings);
        Assert.EndsWith("@Android", f.Subject, StringComparison.Ordinal);
        var uncompressed = Fx.GoodTexture with { Platforms = new Dictionary<string, PlatformSettings> { ["Switch"] = new PlatformSettings(512, false) } };
        Assert.EndsWith("@Switch", Assert.Single(Fx.Eval(P, "texture", uncompressed).Findings).Subject, StringComparison.Ordinal);
    }

    [Fact]
    public void TypeRulesGiveOneErrorEach()
    {
        Assert.Equal("colour-space", Assert.Single(Fx.Eval(P, "texture", Fx.GoodTexture with { SRgb = false }).Findings).Rule);
        Assert.Equal("read-write", Assert.Single(Fx.Eval(P, "texture", Fx.GoodTexture with { ReadWrite = true }).Findings).Rule);
        var model = new ImportSettings { Scale = 100, ReadWrite = false };
        Assert.Equal("model-scale", Assert.Single(Fx.Eval("Assets/Art/m.fbx", "model", model).Findings).Rule);
        var rw = new ImportSettings { Scale = 1, ReadWrite = true };
        Assert.Equal("read-write", Assert.Single(Fx.Eval("Assets/Art/m.fbx", "model", rw).Findings).Rule);
        var audio = new ImportSettings { AudioLoadType = "Streaming" };
        Assert.Equal("audio-settings", Assert.Single(Fx.Eval("Assets/Art/s.wav", "audio", audio).Findings).Rule);
        Assert.Empty(Fx.Eval("Assets/Art/s.wav", "audio", new ImportSettings { AudioLoadType = "CompressedInMemory" }).Findings);
    }

    [Fact]
    public void UnreadSettingsAreNotMeasuredWithExit3()
    {
        var none = Fx.Eval(P, "texture", null);
        Assert.Equal("not_measured", none.Verdict);
        Assert.Equal(3, none.ExitCode);
        Assert.Null(Assert.Single(none.Findings).Value);
        var partial = Fx.Eval(P, "texture", new ImportSettings());
        Assert.Equal(3, partial.ExitCode);
        Assert.Contains(partial.Findings, f => f.Rule == "not-measured");
        Assert.Equal(3, Fx.Eval("Assets/Art/m.fbx", "model", new ImportSettings()).ExitCode);
        Assert.Equal(3, Fx.Eval("Assets/Art/s.wav", "audio", new ImportSettings()).ExitCode);
        var normalUnread = Fx.Eval(P, "texture", Fx.GoodTexture with { IsNormalMap = true, SRgb = null }, ""","normal_map":true""");
        Assert.Equal(3, normalUnread.ExitCode);
        var colourUnread = Fx.Eval(P, "texture", Fx.GoodTexture with { SRgb = null });
        Assert.Equal(3, colourUnread.ExitCode);
        var rwUnread = Fx.Eval(P, "texture", Fx.GoodTexture with { ReadWrite = null });
        Assert.Equal(3, rwUnread.ExitCode);
    }

    [Fact]
    public void MissingLimitIsNoLimitAndFails()
    {
        var m = ManifestParser.Parse(Fx.ManifestWith("{}", new List<string> { Fx.Asset(P, "texture"), Fx.Asset("Assets/Art/b.png", "texture") }));
        var r = Intake.Evaluate(m, new DictSource());
        var f = Assert.Single(r.Findings);
        Assert.Equal("no-limit", f.Rule);
        Assert.Equal("error", f.Severity);
        Assert.Equal("fail", r.Verdict);
    }

    [Fact]
    public void EmptyInputIsNeverAPass()
    {
        var r = Intake.Evaluate(ManifestParser.Parse(Fx.Manifest(new List<string>())), new DictSource());
        Assert.Equal("not_measured", r.Verdict);
        Assert.Equal(3, r.ExitCode);
        Assert.Equal("no-assets", Assert.Single(r.Findings).Rule);
    }

    [Fact(DisplayName = "manifest-scope")]
    public void ManifestScope()
    {
        var inside = "Assets/Art/ok.png";
        var outside = "Other/my file.png";
        var m = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset(inside, "texture"), Fx.Asset(outside, "texture") }));
        var r = Intake.Evaluate(m, new DictSource().Add(inside, Fx.GoodTexture).Add(outside, Fx.GoodTexture with { MaxSize = 8192 }));
        Assert.Equal(inside, Assert.Single(r.Scoped).Path);
        Assert.Empty(r.Findings);
        Assert.Empty(r.Plan.Ops);
        Assert.Empty(r.Plan.Collisions);
    }

    [Fact]
    public void NameWithSpacesProposesUnderscores()
    {
        var path = "Assets/Art/my cool mesh";
        var r = Fx.Eval(path, "model", new ImportSettings { Scale = 1, ReadWrite = false });
        var f = Assert.Single(r.Findings);
        Assert.Equal("name-has-space", f.Rule);
        Assert.Contains("my_cool_mesh", f.Message, StringComparison.Ordinal);
        var op = Assert.Single(r.Plan.Ops);
        Assert.Equal("Assets/Art/my_cool_mesh", op.To);
    }

    [Fact]
    public void CollidingNamesAreNotRenamed()
    {
        var a = "Assets/Art/a b.png";
        var b = "Assets/Art/a_b.png";
        var m = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset(a, "texture"), Fx.Asset(b, "texture") }));
        var r = Intake.Evaluate(m, new DictSource().Add(a, Fx.GoodTexture).Add(b, Fx.GoodTexture));
        Assert.Equal(2, r.Findings.Count(f => f.Rule == "name-collision"));
        Assert.Empty(r.Plan.Ops);
        Assert.Equal(2, r.Plan.Collisions.Count);
    }
}
