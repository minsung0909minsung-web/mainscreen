using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// 캐릭터 대기 애니메이션 이미지를 스프라이트로 가져와 CharacterData에 넣는다.
//  - 이미지: Assets/GameFolder/Characters/<폴더>/idle_01.png, idle_02.png ... (번호 순서 = 재생 순서)
//  - 한 캐릭터의 모든 프레임을 같은 영역(모든 프레임의 그림이 들어가는 최소 사각형)으로 잘라서
//    빈 여백 없이 크게 보이고, 프레임이 바뀌어도 위치가 흔들리지 않는다.
//  - 픽셀 그림이라 필터는 Point, 압축 없음.
public static class CharacterArtInstaller
{
    private const string ArtRoot = "Assets/GameFolder/Characters";
    private const string DataFolder = "Assets/GameFolder/Data/Characters";

    // (데이터 에셋 이름 앞 번호, 그림 폴더, 이름, 분류 번호, 새 파일명, 처음부터 해금)
    private static readonly (string order, string folder, string name, string code, string fileName, bool unlocked)[] Entries =
    {
        ("01_", "YeonJihwa", "연지화", "Y-017", "01_YEON-JIHWA", true),
        ("02_", "ChaiSeol", "차이설", "C-204", "02_CHAI-SEOL", true),
        ("03_", "Todd", "토드", "T-031", "03_TODD", true),
        ("04_", "Timer", "티메르", "M-112", "04_TIMER", true),
    };

    [MenuItem("Tools/Characters/Install Character Art")]
    public static void Install()
    {
        foreach (var e in Entries)
        {
            var frames = ImportFrames($"{ArtRoot}/{e.folder}");
            var data = FindData(e.order);
            if (data == null) { Debug.LogWarning("CHARACTER_ART: data not found for " + e.order); continue; }
            data.displayName = e.name;
            data.code = e.code;
            data.idleFrames = frames;
            data.portrait = frames.Length > 0 ? frames[0] : null;
            data.idleFps = 6;
            data.unlockedByDefault = e.unlocked;
            if (data.uniqueCards == null || data.uniqueCards.Length != CharacterData.UniqueCardCount)
            {
                var cards = new CharacterData.UniqueCard[CharacterData.UniqueCardCount];
                for (int i = 0; i < cards.Length; i++)
                    cards[i] = data.uniqueCards != null && i < data.uniqueCards.Length && data.uniqueCards[i] != null ? data.uniqueCards[i] : new CharacterData.UniqueCard();
                data.uniqueCards = cards;
            }
            EditorUtility.SetDirty(data);
            string path = AssetDatabase.GetAssetPath(data);
            if (Path.GetFileNameWithoutExtension(path) != e.fileName) AssetDatabase.RenameAsset(path, e.fileName);
            Debug.Log($"CHARACTER_ART: {e.name} frames={frames.Length}");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("CHARACTER_ART_INSTALLED");
    }

    private static CharacterData FindData(string order)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:CharacterData", new[] { DataFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path).StartsWith(order)) return AssetDatabase.LoadAssetAtPath<CharacterData>(path);
        }
        return null;
    }

    private static Sprite[] ImportFrames(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return new Sprite[0];
        var paths = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort(System.StringComparer.Ordinal);

        // 모든 프레임의 그림 영역을 합친 사각형(텍스처 좌표: 아래가 0)
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, width = 0, height = 0;
        foreach (var p in paths)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(p));
            width = tex.width; height = tex.height;
            var px = tex.GetPixels32();
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                    if (px[y * tex.width + x].a > 8)
                    {
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                    }
            Object.DestroyImmediate(tex);
        }
        if (maxX < 0) { minX = minY = 0; maxX = width - 1; maxY = height - 1; }
        const int pad = 4;
        var rect = new Rect(Mathf.Max(0, minX - pad), Mathf.Max(0, minY - pad), 0, 0);
        rect.width = Mathf.Min(width, maxX + pad + 1) - rect.x;
        rect.height = Mathf.Min(height, maxY + pad + 1) - rect.y;

        var result = new List<Sprite>();
        foreach (var p in paths)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(p);
            string spriteName = Path.GetFileNameWithoutExtension(p);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
#pragma warning disable CS0618 // spritesheet: 간단한 단일 영역 지정에는 충분하다
            importer.spritesheet = new[] { new SpriteMetaData { name = spriteName, rect = rect, alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(.5f, 0) } };
#pragma warning restore CS0618
            importer.SaveAndReimport();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(p))
                if (asset is Sprite s) { result.Add(s); break; }
        }
        return result.ToArray();
    }
}
