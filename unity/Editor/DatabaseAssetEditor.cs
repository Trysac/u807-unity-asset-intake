using UnityEditor;

namespace Trysac.UnityAssetIntake.Editor
{
    /// <summary>Renames through the asset database, so the GUID of each asset is kept.</summary>
    public sealed class DatabaseAssetEditor : IAssetEditor
    {
        /// <inheritdoc/>
        public void StartAssetEditing() => AssetDatabase.StartAssetEditing();

        /// <inheritdoc/>
        public void StopAssetEditing() => AssetDatabase.StopAssetEditing();

        /// <inheritdoc/>
        public string MoveAsset(string from, string to) => AssetDatabase.MoveAsset(from, to);
    }
}
