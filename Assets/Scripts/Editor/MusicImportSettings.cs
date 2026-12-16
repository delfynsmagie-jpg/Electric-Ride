using UnityEditor;
using UnityEngine;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Import settings for the radio tracks in Resources/ElectricRide/Music: streamed from
    /// the package (a track decoded in memory would take about 35 MB), Vorbis at a quality
    /// that keeps the APK small and still sounds clean on a phone or headphones.
    /// </summary>
    public sealed class MusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/ElectricRide/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.45f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = s;
        }
    }
}
