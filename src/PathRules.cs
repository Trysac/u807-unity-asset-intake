namespace Trysac.UnityAssetIntake;

/// <summary>Rules for relative asset paths.</summary>
public static class PathRules
{
    /// <summary>Tells whether a path is relative, without "..", ":", backslash or control characters.</summary>
    /// <param name="path">The path.</param>
    /// <returns>True when the path is safe.</returns>
    public static bool IsSafeRelative(string path)
    {
        Guard.NotNull(path, nameof(path));
        if (path.Length == 0 || path.Length > 260 || path[0] == '/' || path.Contains('\\') || path.Contains(':') || path.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }
        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment == ".")
            {
                return false;
            }
        }
        foreach (var ch in path)
        {
            if (char.IsControl(ch))
            {
                return false;
            }
        }
        return true;
    }
}
