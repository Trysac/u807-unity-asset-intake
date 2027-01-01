using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of the .meta reader.</summary>
public sealed class MetaTests
{
    [Fact]
    public void ReadsTextureSettings()
    {
        var s = MetaReader.Parse(AssetType.Texture, Fx.TexMeta(8192, 0, 1, 1, Fx.AndroidBlock(4096, 1)));
        Assert.Equal(8192, s.MaxSize);
        Assert.False(s.Compressed);
        Assert.True(s.SRgb);
        Assert.True(s.IsNormalMap);
        Assert.False(s.ReadWrite);
        var android = s.Platforms["Android"];
        Assert.Equal(4096, android.MaxSize);
        Assert.True(android.Compressed);
    }

    [Fact]
    public void TheOldNameOfIosIsTheSamePlatform()
    {
        var block = Fx.AndroidBlock(4096, 1).Replace("Android", "iPhone", StringComparison.Ordinal);
        Assert.Equal(4096, MetaReader.Parse(AssetType.Texture, Fx.TexMeta(1024, 1, 1, 0, block)).Platforms["iOS"].MaxSize);

        const string Limits = """{"folders":["Assets/A"],"limits":{"texture":{"platforms":{"iPhone":{"max_size":512}ALSO}}},"assets":[]}""";
        var manifest = ManifestParser.Parse(Limits.Replace("ALSO", "", StringComparison.Ordinal));
        Assert.Equal(512, manifest.Limits[AssetType.Texture].Platforms["iOS"].MaxSize);
        Assert.ThrowsAny<Exception>(() => ManifestParser.Parse(Limits.Replace("ALSO", ""","iOS":{"max_size":256}""", StringComparison.Ordinal)));
    }

    [Fact]
    public void IgnoresPlatformsThatAreNotOverridden()
    {
        var s = MetaReader.Parse(AssetType.Texture, Fx.TexMeta(1024, 1, 1, 0, Fx.AndroidBlock(4096, 1, 0)));
        Assert.Empty(s.Platforms);
        Assert.Equal(1024, s.MaxSize);
    }

    [Fact]
    public void ReadsModelAndAudio()
    {
        var m = MetaReader.Parse(AssetType.Model, "globalScale: 0.01" + Fx.NL + "isReadable: 1");
        Assert.Equal(0.01, m.Scale);
        Assert.True(m.ReadWrite);
        Assert.Equal("Streaming", MetaReader.Parse(AssetType.Audio, Fx.AudioMeta(2)).AudioLoadType);
        Assert.Equal("DecompressOnLoad", MetaReader.Parse(AssetType.Audio, Fx.AudioMeta(0)).AudioLoadType);
        Assert.Null(MetaReader.Parse(AssetType.Audio, Fx.AudioMeta(9)).AudioLoadType);
    }

    [Fact]
    public void UnreadableSettingsStayNull()
    {
        var s = MetaReader.Parse(AssetType.Texture, "garbage line" + Fx.NL + Fx.NL + "isReadable: x" + Fx.NL + "globalScale: y" + Fx.NL + "textureType: z" + Fx.NL + "platformSettings: []" + Fx.NL + "other: 1" + Fx.NL + "  - stray: 1");
        Assert.Null(s.ReadWrite);
        Assert.Null(s.Scale);
        Assert.Null(s.IsNormalMap);
        Assert.Null(s.MaxSize);
        Assert.Null(s.SRgb);
    }

    [Fact]
    public void PlatformEntryWithoutTargetIsSkippedAndCompressionParses()
    {
        var text = "platformSettings:" + Fx.NL + "- maxTextureSize: 5" + Fx.NL + "- buildTarget: Android" + Fx.NL + "  textureCompression: x" + Fx.NL + "  overridden: 1" + Fx.NL;
        var s = MetaReader.Parse(AssetType.Texture, text);
        Assert.Null(s.Platforms["Android"].Compressed);
        Assert.Single(s.Platforms);
    }

    [Fact]
    public void RejectsOversizedAndNullInput()
    {
        var ex = Assert.Throws<IntakeException>(() => MetaReader.Parse(AssetType.Texture, new string('x', 1_000_001)));
        Assert.Equal("input-too-large", ex.Code);
        Assert.Throws<ArgumentNullException>(() => MetaReader.Parse(AssetType.Texture, null!));
    }

    [Fact]
    public void SourceReadsThroughTheCallback()
    {
        var asset = ManifestParser.Parse(Fx.Manifest(new List<string> { Fx.Asset("Assets/Art/a.png", "texture") })).Assets[0];
        var found = new MetaSettingsSource(_ => Fx.TexMeta(512, 1, 1)).Read(asset);
        Assert.Equal(512, found!.MaxSize);
        Assert.Null(new MetaSettingsSource(_ => null).Read(asset));
        Assert.Throws<ArgumentNullException>(() => new MetaSettingsSource(null!));
    }
}
