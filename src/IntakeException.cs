namespace Trysac.UnityAssetIntake;

/// <summary>The single error type of the library; <see cref="Code"/> is stable and machine-readable.</summary>
public sealed class IntakeException : Exception
{
    /// <summary>Creates an error with the generic code.</summary>
    public IntakeException()
        : this("intake-error", "intake error")
    {
    }

    /// <summary>Creates an error with the generic code and a message.</summary>
    /// <param name="message">The message (cut to 200 characters).</param>
    public IntakeException(string message)
        : this("intake-error", message)
    {
    }

    /// <summary>Creates an error with the generic code, a message and a cause.</summary>
    /// <param name="message">The message (cut to 200 characters).</param>
    /// <param name="innerException">The cause.</param>
    public IntakeException(string message, Exception innerException)
        : base(Strings.Trunc(message), innerException)
    {
        Code = "intake-error";
    }

    /// <summary>Creates an error with a stable code.</summary>
    /// <param name="code">The machine-readable code, for example manifest-invalid.</param>
    /// <param name="message">The message (cut to 200 characters).</param>
    public IntakeException(string code, string message)
        : base(Strings.Trunc(message))
    {
        Code = code;
    }

    /// <summary>Creates an error with a stable code and a cause.</summary>
    /// <param name="code">The machine-readable code.</param>
    /// <param name="message">The message (cut to 200 characters).</param>
    /// <param name="innerException">The cause.</param>
    public IntakeException(string code, string message, Exception innerException)
        : base(Strings.Trunc(message), innerException)
    {
        Code = code;
    }

    /// <summary>Gets the stable machine-readable code.</summary>
    public string Code { get; }
}
