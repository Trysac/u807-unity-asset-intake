using System.Text;

namespace Trysac.UnityAssetIntake;

/// <summary>Plans renames that remove whitespace from asset names.</summary>
public static class RenamePlanner
{
    /// <summary>Gets the name an asset path should have: whitespace runs in the file name become one underscore.</summary>
    /// <param name="path">The relative path.</param>
    /// <returns>The target path; equal to the input when nothing changes.</returns>
    public static string Target(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var slash = path.LastIndexOf('/');
        var dir = slash < 0 ? string.Empty : path[..(slash + 1)];
        var file = slash < 0 ? path : path[(slash + 1)..];
        var sb = new StringBuilder(file.Length);
        var inRun = false;
        foreach (var ch in file)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!inRun)
                {
                    sb.Append('_');
                    inRun = true;
                }
            }
            else
            {
                sb.Append(ch);
                inRun = false;
            }
        }
        return dir + sb;
    }

    /// <summary>Plans the renames; two assets that would get the same name (ignoring case) are both left alone.</summary>
    /// <param name="paths">The paths of the assets in scope.</param>
    /// <returns>The plan.</returns>
    public static RenamePlan Plan(IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            var t = Target(p);
            counts.TryGetValue(t, out var c);
            counts[t] = c + 1;
        }
        var ops = new List<RenameOp>();
        var collisions = new List<string>();
        foreach (var p in paths)
        {
            var t = Target(p);
            if (counts[t] > 1)
            {
                collisions.Add(p);
            }
            else if (!string.Equals(t, p, StringComparison.Ordinal))
            {
                ops.Add(new RenameOp(p, t));
            }
        }
        return new RenamePlan(ops, collisions);
    }
}

/// <summary>Applies a rename plan inside one editing batch.</summary>
public static class RenameApplier
{
    /// <summary>Starts an editing batch, moves every asset, and always stops the batch exactly once.</summary>
    /// <param name="ops">The renames.</param>
    /// <param name="editor">The asset database.</param>
    /// <returns>The number of renamed assets.</returns>
    /// <exception cref="IntakeException">Code move-failed when a move returns an error.</exception>
    public static int Apply(IReadOnlyList<RenameOp> ops, IAssetEditor editor)
    {
        ArgumentNullException.ThrowIfNull(ops);
        ArgumentNullException.ThrowIfNull(editor);
        var done = 0;
        editor.StartAssetEditing();
        try
        {
            foreach (var op in ops)
            {
                var error = editor.MoveAsset(op.From, op.To);
                if (!string.IsNullOrEmpty(error))
                {
                    throw new IntakeException("move-failed", error);
                }
                done++;
            }
        }
        finally
        {
            editor.StopAssetEditing();
        }
        return done;
    }
}

/// <summary>Moves asset files together with their .meta file (so the GUID is kept); never overwrites or deletes.</summary>
public sealed class FileAssetEditor : IAssetEditor
{
    private readonly string _root;

    /// <summary>Creates the editor.</summary>
    /// <param name="root">The project root folder.</param>
    public FileAssetEditor(string root)
    {
        ArgumentNullException.ThrowIfNull(root);
        _root = root;
    }

    /// <inheritdoc/>
    public void StartAssetEditing()
    {
    }

    /// <inheritdoc/>
    public void StopAssetEditing()
    {
    }

    /// <inheritdoc/>
    public string MoveAsset(string from, string destination)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(destination);
        var src = Path.Combine(_root, from);
        var dst = Path.Combine(_root, destination);
        if (!File.Exists(src))
        {
            return File.Exists(dst) ? string.Empty : "source missing";
        }
        if (File.Exists(dst))
        {
            return "target exists";
        }
        File.Move(src, dst);
        if (File.Exists(src + ".meta") && !File.Exists(dst + ".meta"))
        {
            File.Move(src + ".meta", dst + ".meta");
        }
        return string.Empty;
    }
}
