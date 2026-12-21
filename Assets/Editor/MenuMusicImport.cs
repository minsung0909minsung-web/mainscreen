using UnityEditor;
using UnityEngine;

// Resources/Audio 아래 배경음악은 메모리를 적게 쓰도록 압축(Vorbis) + 스트리밍으로 가져온다.
public class MenuMusicImport : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Audio/")) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = .7f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
    }
}
