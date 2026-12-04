using System;
using UnityEditor;
using UnityEngine;

namespace TipsyXR.Editor
{
    sealed class UpstreamAudioImporter : AssetPostprocessor
    {
        const string Music = "Assets/TipsyXR/Resources/Upstream/Audio/Music/";
        const string Effects = "Assets/TipsyXR/Resources/Upstream/Audio/SFX/";

        void OnPreprocessAudio()
        {
            bool isMusic = assetPath.StartsWith(Music, StringComparison.Ordinal);
            if (!isMusic && !assetPath.StartsWith(Effects, StringComparison.Ordinal)) return;

            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = isMusic ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !isMusic;
        }
    }
}
