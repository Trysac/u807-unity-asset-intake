using System.Text.Json.Nodes;
using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of the command line entry point.</summary>
public sealed class CliTests
{
    private static (int Code, string Out, string Err) Run(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = Cli.Run(args, o, e, () => Fx.T0);
        return (code, o.ToString(), e.ToString());
    }

    [Fact(DisplayName = "asset-intake import manifest.json")]
    public void ImportOfFiveAssetsWithinLimitsPasses()
    {
        using var dir = new TempDir();
        var assets = new List<string>
        {
            Fx.Asset("Assets/Art/hero.png", "texture"),
            Fx.Asset("Assets/Art/rock.png", "texture"),
            Fx.Asset("Assets/Art/hero_n.png", "texture", ""","normal_map":true"""),
            Fx.Asset("Assets/Art/tree.fbx", "model"),
            Fx.Asset("Assets/Art/boom.wav", "audio"),
        };
        var manifest = dir.Write("manifest.json", Fx.Manifest(assets));
        dir.Write("Assets/Art/hero.png.meta", Fx.TexMeta(1024, 1, 1));
        dir.Write("Assets/Art/rock.png.meta", Fx.TexMeta(512, 1, 1));
        dir.Write("Assets/Art/hero_n.png.meta", Fx.TexMeta(1024, 1, 0, 1));
        dir.Write("Assets/Art/tree.fbx.meta", Fx.ModelMeta());
        dir.Write("Assets/Art/boom.wav.meta", Fx.AudioMeta());
        var (code, output, err) = Run("import", manifest, "--json", "--records");
        Assert.Equal(0, code);
        Assert.Equal(string.Empty, err);
        var lines = output.Split(Fx.NL, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var report = JsonNode.Parse(lines.Single(l => l.StartsWith('{')))!;
        Assert.Equal("pass", report["verdict"]!.GetValue<string>());
        Assert.Empty(report["findings"]!.AsArray());
        Assert.Empty(SchemaValidator.Validate(Schemas.ToolReport, report));
        var records = JsonNode.Parse(lines.Single(l => l.StartsWith("[{", StringComparison.Ordinal)))!.AsArray();
        Assert.Equal(5, records.Count);
        foreach (var rec in records)
        {
            Assert.Empty(SchemaValidator.Validate(Schemas.ProvenanceV2, rec!));
        }
        Assert.DoesNotContain(dir.Root, output, StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedManifestExits2AndChangesNoFile()
    {
        using var dir = new TempDir();
        var manifest = dir.Write("manifest.json", "{ not json");
        var before = Directory.GetFiles(dir.Root, "*", SearchOption.AllDirectories);
        var (code, _, err) = Run("import", manifest, "--apply");
        Assert.Equal(2, code);
        Assert.Contains("manifest-invalid", err, StringComparison.Ordinal);
        Assert.Equal(before, Directory.GetFiles(dir.Root, "*", SearchOption.AllDirectories));
        Assert.Equal("{ not json", File.ReadAllText(manifest));
    }

    [Fact]
    public void ValidateWithoutMetaIsNotMeasuredExit3()
    {
        using var dir = new TempDir();
        var manifest = dir.Write("manifest.json", Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") }));
        var (code, output, _) = Run("validate", manifest);
        Assert.Equal(3, code);
        Assert.Contains("verdict: not_measured", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateReportsTheEightKTexture()
    {
        using var dir = new TempDir();
        var manifest = dir.Write("manifest.json", Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") }));
        dir.Write("Assets/Art/a.png.meta", Fx.TexMeta(8192, 0, 1));
        var (code, output, _) = Run("validate", manifest, "--root", dir.Root);
        Assert.Equal(1, code);
        Assert.Contains("texture-size-uncompressed", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ApplyRenamesKeepingTheMetaAndASecondRunChangesNothing()
    {
        using var dir = new TempDir();
        var manifest = dir.Write("manifest.json", Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/my cool mesh.fbx", "model") }));
        dir.Write("Assets/Art/my cool mesh.fbx", "mesh");
        dir.Write("Assets/Art/my cool mesh.fbx.meta", Fx.ModelMeta());
        var plan = Run("import", manifest);
        Assert.Equal(1, plan.Code);
        Assert.Contains("plan: Assets/Art/my cool mesh.fbx -> Assets/Art/my_cool_mesh.fbx", plan.Out, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "my cool mesh.fbx")));
        var applied = Run("import", manifest, "--apply");
        Assert.Contains("renamed: 1", applied.Out, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "my_cool_mesh.fbx.meta")));
        Assert.False(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "my cool mesh.fbx")));
        var before = Directory.GetFiles(dir.Root, "*", SearchOption.AllDirectories).Order().ToList();
        var second = Run("import", manifest, "--apply");
        Assert.Contains("renamed: 0", second.Out, StringComparison.Ordinal);
        Assert.Equal(before, Directory.GetFiles(dir.Root, "*", SearchOption.AllDirectories).Order().ToList());
    }

    [Fact]
    public void UsageErrorsExit2()
    {
        Assert.Equal(2, Run().Code);
        Assert.Equal(2, Run("build").Code);
        Assert.Equal(2, Run("import").Code);
        Assert.Equal(2, Run("import", "a.json", "b.json").Code);
        Assert.Equal(2, Run("import", "a.json", "--bogus").Code);
        Assert.Equal(2, Run("import", "a.json", "--root").Code);
        Assert.Equal(2, Run("validate", "a.json", "--apply").Code);
        var missing = Run("validate", "does-not-exist.json");
        Assert.Equal(2, missing.Code);
        Assert.Contains("manifest-invalid", missing.Err, StringComparison.Ordinal);
        Assert.Contains("usage", Run("import").Err, StringComparison.Ordinal);
    }

    [Fact]
    public void RunRejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Cli.Run(null!, new StringWriter(), new StringWriter()));
        Assert.Throws<ArgumentNullException>(() => Cli.Run(new List<string>(), null!, new StringWriter(), () => Fx.T0));
        Assert.Equal(2, Cli.Run(new List<string>(), new StringWriter(), new StringWriter()));
    }
}
