using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using UnityEditor;

namespace Trysac.UnityAssetIntake.Editor
{
    /// <summary>Outcome of one run inside the editor.</summary>
    public sealed class IntakeRun
    {
        internal IntakeRun(IntakeResult result, JsonObject report, JsonArray records, int renamed)
        {
            Result = result;
            Report = report;
            Records = records;
            Renamed = renamed;
        }

        /// <summary>Verdict, findings and rename plan, measured before any rename.</summary>
        public IntakeResult Result { get; }

        /// <summary>Report of contract tool-report.v1.</summary>
        public JsonObject Report { get; }

        /// <summary>One asset-provenance.v2 record per asset in scope.</summary>
        public JsonArray Records { get; }

        /// <summary>Number of assets renamed; 0 unless the run was told to apply.</summary>
        public int Renamed { get; }
    }

    /// <summary>Runs a manifest against the open project.</summary>
    public static class IntakeRunner
    {
        /// <summary>Imports the declared assets, measures them and, only when told to, renames them.</summary>
        /// <param name="manifestPath">Path of the manifest file.</param>
        /// <param name="apply">Whether to carry out the rename plan.</param>
        /// <param name="now">Time written in the report and the records.</param>
        /// <returns>The outcome.</returns>
        public static IntakeRun Run(string manifestPath, bool apply, DateTimeOffset now)
        {
            if (!File.Exists(manifestPath))
            {
                throw new IntakeException("manifest-invalid", "manifest file not found");
            }

            if (new FileInfo(manifestPath).Length > ManifestParser.MaxChars * 4L)
            {
                throw new IntakeException("input-too-large", "manifest file is too large");
            }

            var text = File.ReadAllText(manifestPath);
            var manifest = ManifestParser.Parse(text);
            var platforms = new HashSet<string>(manifest.Limits.Values.SelectMany(l => l.Platforms.Keys));
            var source = new ImporterSettingsSource(platforms);
            ImportNew(Intake.Evaluate(manifest, source).Scoped);

            var result = Intake.Evaluate(manifest, source);
            var report = ReportBuilder.Build(
                result,
                Path.GetFileName(manifestPath),
                Strings.Sha256Hex(text),
                Strings.Sha256Hex(manifest.LimitsJson),
                now);
            SchemaValidator.Require(Schemas.ToolReport, report);

            var records = new JsonArray();
            foreach (var asset in result.Scoped)
            {
                var record = Provenance.Build(asset, now);
                SchemaValidator.Require(Schemas.ProvenanceV2, record);
                records.Add((JsonNode)record);
            }

            return new IntakeRun(result, report, records, apply ? Apply(result.Plan) : 0);
        }

        // Only assets in the declared folders that the database does not know yet.
        private static void ImportNew(IEnumerable<AssetEntry> scoped)
        {
            foreach (var asset in scoped)
            {
                if (File.Exists(asset.Path) && !AssetDatabase.AssetPathExists(asset.Path))
                {
                    AssetDatabase.ImportAsset(asset.Path);
                }
            }
        }

        private static int Apply(RenamePlan plan)
        {
            // A name already moved by an earlier run is skipped, so applying twice changes nothing.
            var pending = plan.Ops
                .Where(op => AssetDatabase.AssetPathExists(op.From) || !AssetDatabase.AssetPathExists(op.To))
                .ToList();

            // Every move is validated first: one refusal leaves all the assets where they were.
            foreach (var op in pending)
            {
                var refusal = AssetDatabase.ValidateMoveAsset(op.From, op.To);
                if (!string.IsNullOrEmpty(refusal))
                {
                    throw new IntakeException("move-failed", refusal);
                }
            }

            return pending.Count == 0 ? 0 : RenameApplier.Apply(pending, new DatabaseAssetEditor());
        }
    }
}
