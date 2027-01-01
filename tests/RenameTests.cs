using Xunit;

namespace Trysac.UnityAssetIntake.Tests;

/// <summary>Tests of the rename planner, the editing scope and the file editor.</summary>
public sealed class RenameTests
{
    private static readonly string[] Tokens = ["a", "b", "a b", "a_b", "A_B", "my cool", "my_cool", "x  y", "x_y"];

    [Fact]
    public void TargetReplacesWhitespaceRuns()
    {
        Assert.Equal("Assets/Art/my_cool_mesh", RenamePlanner.Target("Assets/Art/my cool mesh"));
        Assert.Equal("x_y.png", RenamePlanner.Target("x  y.png"));
        Assert.Equal("Assets/a b/c.png", RenamePlanner.Target("Assets/a b/c.png"));
        Assert.Throws<ArgumentNullException>(() => RenamePlanner.Target(null!));
    }

    [Fact(DisplayName = "apply-idempotent")]
    public void ApplyIdempotent()
    {
        uint seed = 12345;
        for (var round = 0; round < 300; round++)
        {
            var paths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var count = 1 + (int)(Next(ref seed) % 6);
            for (var i = 0; i < count; i++)
            {
                var p = "Assets/Art/" + Tokens[(int)(Next(ref seed) % (uint)Tokens.Length)] + ".fbx";
                if (seen.Add(p))
                {
                    paths.Add(p);
                }
            }
            var plan = RenamePlanner.Plan(paths);
            var editor = new FakeEditor(paths);
            RenameApplier.Apply(plan.Ops, editor);
            Assert.Equal(1, editor.Starts);
            Assert.Equal(1, editor.Stops);
            Assert.Equal(paths.Count, new HashSet<string>(editor.Paths, StringComparer.OrdinalIgnoreCase).Count);
            var second = RenamePlanner.Plan(editor.Paths);
            Assert.Empty(second.Ops);
            var again = new FakeEditor(editor.Paths);
            RenameApplier.Apply(second.Ops, again);
            Assert.Equal(editor.Paths, again.Paths);
        }
    }

    [Fact(DisplayName = "editing-scope-closed")]
    public void EditingScopeClosed()
    {
        var paths = new List<string> { "Assets/Art/a b.png", "Assets/Art/c d.png" };
        var plan = RenamePlanner.Plan(paths);
        var failing = new FakeEditor(paths) { FailOn = "Assets/Art/a b.png" };
        var ex = Assert.Throws<IntakeException>(() => RenameApplier.Apply(plan.Ops, failing));
        Assert.Equal("move-failed", ex.Code);
        Assert.Equal(1, failing.Starts);
        Assert.Equal(1, failing.Stops);
        var crashing = new FakeEditor(paths) { ThrowOn = "Assets/Art/c d.png" };
        Assert.Throws<InvalidOperationException>(() => RenameApplier.Apply(plan.Ops, crashing));
        Assert.Equal(1, crashing.Starts);
        Assert.Equal(1, crashing.Stops);
    }

    [Fact]
    public void FileEditorMovesAssetAndMetaAndNeverOverwrites()
    {
        using var dir = new TempDir();
        dir.Write("Assets/Art/a b.png", "x");
        dir.Write("Assets/Art/a b.png.meta", "guid: 1");
        var editor = new FileAssetEditor(dir.Root);
        editor.StartAssetEditing();
        Assert.Equal(string.Empty, editor.MoveAsset("Assets/Art/a b.png", "Assets/Art/a_b.png"));
        editor.StopAssetEditing();
        Assert.True(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "a_b.png.meta")));
        Assert.False(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "a b.png")));
        Assert.Equal(string.Empty, editor.MoveAsset("Assets/Art/a b.png", "Assets/Art/a_b.png"));
        Assert.Equal("source missing", editor.MoveAsset("Assets/Art/none.png", "Assets/Art/none2.png"));
        dir.Write("Assets/Art/c d.png", "y");
        Assert.Equal("target exists", editor.MoveAsset("Assets/Art/c d.png", "Assets/Art/a_b.png"));
        Assert.True(File.Exists(Path.Combine(dir.Root, "Assets", "Art", "c d.png")));
    }

    [Fact]
    public void ApplierRejectsNulls()
    {
        Assert.Throws<ArgumentNullException>(() => RenameApplier.Apply(null!, new FakeEditor(new List<string>())));
        Assert.Throws<ArgumentNullException>(() => RenameApplier.Apply(new List<RenameOp>(), null!));
        Assert.Throws<ArgumentNullException>(() => RenamePlanner.Plan(null!));
    }

    private static uint Next(ref uint s)
    {
        s = unchecked((s * 1103515245u) + 12345u);
        return (s >> 16) & 0x7fff;
    }
}
