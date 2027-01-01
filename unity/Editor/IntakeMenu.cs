using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trysac.UnityAssetIntake.Editor
{
    /// <summary>Menu entries.</summary>
    public static class IntakeMenu
    {
        /// <summary>Checks a manifest and changes nothing.</summary>
        [MenuItem("Tools/Asset Intake/Check Manifest...")]
        public static void Check() => Start(false);

        /// <summary>Checks a manifest and, after a confirmation, renames the proposed assets.</summary>
        [MenuItem("Tools/Asset Intake/Apply Renames...")]
        public static void Apply() => Start(true);

        private static void Start(bool apply)
        {
            var path = EditorUtility.OpenFilePanel("Asset intake manifest", string.Empty, "json");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            try
            {
                var run = IntakeRunner.Run(path, false, DateTimeOffset.UtcNow);
                var count = run.Result.Plan.Ops.Count;
                if (apply && count > 0
                    && EditorUtility.DisplayDialog("Asset Intake", $"Rename {count} asset(s)?", "Rename", "Cancel"))
                {
                    run = IntakeRunner.Run(path, true, DateTimeOffset.UtcNow);
                }

                IntakeCommand.Print(run);
            }
            catch (Exception ex) when (ex is IntakeException || ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogError(ex.Message);
            }
        }
    }
}
