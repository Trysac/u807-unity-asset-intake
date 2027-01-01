namespace Trysac.UnityAssetIntake;

/// <summary>Rules for relative asset paths.</summary>
public static class PathRules
{
    /// <summary>Tells whether a path is relative, without .., drive, backslash or control characters.</summary>
    /// <param name="path">The path.</param>
    /// <returns>True when the path is safe.</returns>
    public static bool IsSafeRelative(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length == 0 || path.Length > 260 || path[0] == '/' || path.Contains('\\'))
        {
            return false;
        }
        if (path.Length >= 2 && ((path[0] >= 'a' && path[0] <= 'z') || (path[0] >= 'A' && path[0] <= 'Z')) && path[1] == ':')
        {
            return false;
        }
        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment == ".." || segment == ".")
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
