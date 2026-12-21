using System;
using UnityEditor;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    // 패치에 포함된 독자적인 도트 임시 그림을 Sprite로 자동 설정합니다.
    internal static class BattleFieldArt
    {
        private const string Placeholder = "Assets/Battle/Art/Placeholder/";

        internal static Sprite Background()
        {
            return ImportSprite("Assets/Battle/Art/Background/LabArena.png");
        }

        internal static Sprite Shadow()
        {
            return ImportSprite(Placeholder + "FieldShadow.png");
        }

        internal static void ReplaceOldPlaceholders()
        {
            string[] ids = { "Zero", "Guard", "Lumi", "Drone", "Mutant", "Sentinel" };
            foreach (string id in ids)
            {
                var data = AssetDatabase.LoadAssetAtPath<CharacterData>(
                    "Assets/Battle/Data/Characters/" + id + ".asset");
                if (data == null) continue;

                Sprite sprite = ImportSprite(Placeholder + "Field_" + id + ".png");
                string old = Placeholder + "Unit_" + id + ".png";

                // 사용자가 교체한 캐릭터나 초상화는 건드리지 않습니다.
                if (data.battleSprite == null ||
                    AssetDatabase.GetAssetPath(data.battleSprite) == old)
                    data.battleSprite = sprite;

                if (data.portraitSprite == null ||
                    AssetDatabase.GetAssetPath(data.portraitSprite) == old)
                    data.portraitSprite = data.battleSprite;

                EditorUtility.SetDirty(data);
            }

            AssetDatabase.SaveAssets();
        }

        private static Sprite ImportSprite(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("패치 그림 파일이 없습니다: " + path);

            if (importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || importer.filterMode != FilterMode.Point
                || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.mipmapEnabled || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            Sprite result = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (result == null)
                throw new InvalidOperationException("스프라이트 변환 실패: " + path);
            return result;
        }
    }
}
