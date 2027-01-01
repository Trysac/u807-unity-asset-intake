namespace Trysac.UnityAssetIntake;

/// <summary>Argument checks that compile for both targets.</summary>
internal static class Guard
{
    /// <summary>Throws when a required argument is null.</summary>
    /// <param name="value">The argument.</param>
    /// <param name="name">The argument name.</param>
    public static void NotNull(object? value, string name)
    {
        if (value is null)
        {
            throw new ArgumentNullException(name);
        }
    }
}
