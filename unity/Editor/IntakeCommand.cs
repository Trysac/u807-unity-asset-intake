using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trysac.UnityAssetIntake.Editor
{
    /// <summary>Batch mode entry point.</summary>
    public static class IntakeCommand
    {
        /// <summary>
        /// Call with <c>-executeMethod Trysac.UnityAssetIntake.Editor.IntakeCommand.Run -intakeManifest FILE</c>
        /// and optionally <c>-intakeReport FILE</c>, <c>-intakeRecords FILE</c> and <c>-intakeApply</c>.
        /// </summary>
        public static void Run()
        {
            var code = Execute(Environment.GetCommandLineArgs(), DateTimeOffset.UtcNow);
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }

        /// <summary>Runs with the given arguments.</summary>
        /// <param name="args">Command line; arguments of Unity itself are ignored.</param>
        /// <param name="now">Time written in the report and the records.</param>
        /// <returns>0 pass or advisory, 1 error findings, 2 usage or configuration, 3 not measured.</returns>
        public static int Execute(string[] args, DateTimeOffset now)
        {
            try
            {
                var manifest = Value(args, "-intakeManifest") ?? throw new IntakeException("usage", "-intakeManifest FILE is required");
                var report = Value(args, "-intakeReport");
                var records = Value(args, "-intakeRecords");
                var run = IntakeRunner.Run(manifest, Array.IndexOf(args, "-intakeApply") >= 0, now);
                if (report != null)
                {
                    File.WriteAllText(report, run.Report.ToJsonString());
                }

                if (records != null)
                {
                    File.WriteAllText(records, run.Records.ToJsonString());
                }

                Print(run);
                return run.Result.ExitCode;
            }
            catch (IntakeException ex)
            {
                Debug.LogError($"{ex.Code}: {ex.Message}");
                return 2;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogError("io-error: a file could not be read or written");
                return 2;
            }
        }

        internal static void Print(IntakeRun run)
        {
            Debug.Log(ReportBuilder.Render(run.Result));
            foreach (var op in run.Result.Plan.Ops)
            {
                Debug.Log($"plan: {op.From} -> {op.To}");
            }

            if (run.Renamed > 0)
            {
                Debug.Log($"renamed {run.Renamed}; update the paths in the manifest");
            }
        }

        private static string Value(string[] args, string name)
        {
            var at = Array.IndexOf(args, name);
            if (at < 0)
            {
                return null;
            }

            if (at + 1 >= args.Length || args[at + 1].StartsWith("-", StringComparison.Ordinal))
            {
                throw new IntakeException("usage", $"{name} needs a value");
            }

            return args[at + 1];
        }
    }
}
