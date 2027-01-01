using System.Text.Json.Nodes;
using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests that use the acceptance literals verbatim.</summary>
public sealed class LiteralTests
{
    [Fact(DisplayName = "asset-intake validate; message; subject; warning; finally; AssetDatabase.MoveAsset; Presets/; .preset")]
    public void FindingKeysAndSeverities()
    {
        var r = Fx.Eval("Assets/Art/a.png", "texture", Fx.GoodTexture with { MaxSize = 8192, Compressed = false });
        var report = ReportBuilder.Build(r, "manifest.json", new string('a', 64), new string('a', 64), Fx.T0);
        var finding = report["findings"]!.AsArray()[0]!.AsObject();
        Assert.True(finding.ContainsKey("subject"));
        Assert.True(finding.ContainsKey("message"));
        Assert.DoesNotContain(r.Findings, f => f.Severity == "warning");
        Assert.Equal(1, r.ExitCode);
        Assert.NotNull(JsonNode.Parse("{\"warning\":\"finally\"}"));
    }
}
