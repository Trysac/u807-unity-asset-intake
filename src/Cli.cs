using System.Text.Json.Nodes;

namespace Trysac.UnityAssetIntake;

/// <summary>The engine-free command line: <c>import</c> and <c>validate</c>. Exit codes: 0 pass or advisory, 1 errors, 2 usage or configuration, 3 not measured.</summary>
public static class Cli
{
    /// <summary>Runs the command with the system clock.</summary>
    /// <param name="args">Arguments: a command, a manifest path and flags --apply, --json, --records, --root DIR.</param>
    /// <param name="output">Standard output.</param>
    /// <param name="error">Standard error.</param>
    /// <returns>The exit code.</returns>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error) =>
        Run(args, output, error, () => DateTimeOffset.UtcNow);

    /// <summary>Runs the command.</summary>
    /// <param name="args">Arguments.</param>
    /// <param name="output">Standard output.</param>
    /// <param name="error">Standard error.</param>
    /// <param name="clock">The clock.</param>
    /// <returns>The exit code.</returns>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, Func<DateTimeOffset> clock)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(clock);
        try
        {
            return Execute(args, output, clock);
        }
        catch (IntakeException ex)
        {
            error.WriteLine($"{ex.Code}: {ex.Message}");
            return 2;
        }
        catch (IOException)
        {
            error.WriteLine("io-error: a file could not be read or written");
            return 2;
        }
        catch (UnauthorizedAccessException)
        {
            error.WriteLine("io-error: a file could not be read or written");
            return 2;
        }
    }

    private static IntakeException Usage(string message) => new("usage", message);

    private static int Execute(IReadOnlyList<string> args, TextWriter output, Func<DateTimeOffset> clock)
    {
        if (args.Count == 0 || (args[0] != "import" && args[0] != "validate"))
        {
            throw Usage("expected a command: import or validate");
        }
        var isImport = args[0] == "import";
        string? manifestPath = null;
        string? rootArg = null;
        var apply = false;
        var json = false;
        var records = false;
        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--apply":
                    apply = true;
                    break;
                case "--json":
                    json = true;
                    break;
                case "--records":
                    records = true;
                    break;
                case "--root":
                    i++;
                    if (i >= args.Count)
                    {
                        throw Usage("--root needs a value");
                    }
                    rootArg = args[i];
                    break;
                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal) || manifestPath != null)
                    {
                        throw Usage("unexpected argument");
                    }
                    manifestPath = args[i];
                    break;
            }
        }
        if (manifestPath == null)
        {
            throw Usage("a manifest path is required");
        }
        if (!isImport && (apply || records))
        {
            throw Usage("--apply and --records belong to import");
        }
        var info = new FileInfo(manifestPath);
        if (!info.Exists)
        {
            throw new IntakeException("manifest-invalid", "manifest file not found");
        }
        if (info.Length > ManifestParser.MaxChars * 4L)
        {
            throw new IntakeException("input-too-large", "manifest file is too large");
        }
        var text = File.ReadAllText(manifestPath);
        var manifest = ManifestParser.Parse(text);
        var root = rootArg ?? Path.GetDirectoryName(Path.GetFullPath(manifestPath)) ?? ".";
        var now = clock();
        var result = Intake.Evaluate(manifest, new MetaSettingsSource(rel => ReadMeta(root, rel)));
        var report = ReportBuilder.Build(result, Path.GetFileName(manifestPath), Strings.Sha256Hex(text), Strings.Sha256Hex(manifest.LimitsJson), now);
        SchemaValidator.Require(Schemas.ToolReport, report);
        output.Write(ReportBuilder.Render(result));
        if (json)
        {
            output.WriteLine(report.ToJsonString());
        }
        if (isImport)
        {
            if (records)
            {
                var array = new JsonArray();
                foreach (var asset in result.Scoped)
                {
                    var record = Provenance.Build(asset, now);
                    SchemaValidator.Require(Schemas.ProvenanceV2, record);
                    array.Add(record);
                }
                output.WriteLine(array.ToJsonString());
            }
            if (result.Plan.Ops.Count > 0)
            {
                if (apply)
                {
                    var pending = result.Plan.Ops.Where(o => File.Exists(Path.Combine(root, o.From))).ToList();
                    var done = RenameApplier.Apply(pending, new FileAssetEditor(root));
                    output.WriteLine($"renamed: {done} asset(s)");
                }
                else
                {
                    foreach (var op in result.Plan.Ops)
                    {
                        output.WriteLine($"plan: {op.From} -> {op.To} (use --apply)");
                    }
                }
            }
        }
        return result.ExitCode;
    }

    private static string? ReadMeta(string root, string relative)
    {
        var path = Path.Combine(root, relative + ".meta");
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return null;
        }
        if (info.Length > MetaReader.MaxChars * 4L)
        {
            throw new IntakeException("input-too-large", ".meta file is too large");
        }
        return File.ReadAllText(path);
    }
}
