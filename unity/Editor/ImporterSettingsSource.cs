using System;
using System.Collections.Generic;
using UnityEditor;

namespace Trysac.UnityAssetIntake.Editor
{
    /// <summary>Reads import settings from the asset importers. Never writes one.</summary>
    public sealed class ImporterSettingsSource : IImportSettingsSource
    {
        private readonly IReadOnlyCollection<string> _platforms;

        /// <summary>Creates the source.</summary>
        /// <param name="platforms">Platform names whose texture overrides are read.</param>
        public ImporterSettingsSource(IReadOnlyCollection<string> platforms)
        {
            _platforms = platforms ?? throw new ArgumentNullException(nameof(platforms));
        }

        /// <inheritdoc/>
        public ImportSettings Read(AssetEntry asset)
        {
            var importer = AssetImporter.GetAtPath(asset.Path);
            switch (asset.Type)
            {
                case AssetType.Texture when importer is TextureImporter texture:
                    return Texture(texture);
                case AssetType.Model when importer is ModelImporter model:
                    return new ImportSettings { ReadWrite = model.isReadable, Scale = model.globalScale };
                case AssetType.Audio when importer is AudioImporter audio:
                    return new ImportSettings { AudioLoadType = audio.defaultSampleSettings.loadType.ToString() };
                default:
                    // Missing asset, or an importer of another kind: not measured.
                    return null;
            }
        }

        private ImportSettings Texture(TextureImporter texture)
        {
            var platforms = new Dictionary<string, PlatformSettings>(StringComparer.Ordinal);
            foreach (var name in _platforms)
            {
                var settings = texture.GetPlatformTextureSettings(name);
                if (settings.overridden)
                {
                    platforms[name] = new PlatformSettings(settings.maxTextureSize, IsCompressed(settings));
                }
            }

            var common = texture.GetDefaultPlatformTextureSettings();
            return new ImportSettings
            {
                MaxSize = common.maxTextureSize,
                Compressed = IsCompressed(common),
                SRgb = texture.sRGBTexture,
                IsNormalMap = texture.textureType == TextureImporterType.NormalMap,
                ReadWrite = texture.isReadable,
                Platforms = platforms,
            };
        }

        private static bool IsCompressed(TextureImporterPlatformSettings settings) =>
            settings.textureCompression != TextureImporterCompression.Uncompressed;
    }
}
