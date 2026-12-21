using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    // 저해상도 도트 임시 이미지를 PNG 파일로 만들어 등록합니다.
    internal static class BattlePlaceholderArt
    {
        internal static Sprite Create(string fileName, string label, Color32 color,
            bool card, Font font)
        {
            string path = "Assets/Battle/Art/Placeholder/" + fileName + ".png";
            Sprite current = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (current != null) return current;

            int width = card ? 160 : 160;
            int height = card ? 96 : 160;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;

            try
            {
                Color32 dark = (Color32)Color.Lerp((Color)color, new Color(0.05f, 0.08f, 0.13f), 0.73f);
                Color32 middle = (Color32)Color.Lerp((Color)color, new Color(0.1f, 0.15f, 0.22f), 0.4f);
                Color32 light = (Color32)Color.Lerp((Color)color, Color.white, 0.23f);
                Block(texture, 0, 0, width, height, dark);
                Block(texture, 3, 3, width - 6, height - 6, middle);
                Block(texture, 6, 6, width - 12, height - 12, dark);

                // 카드와 캐릭터에 서로 다른 도트 실루엣을 넣습니다.
                if (card)
                {
                    Block(texture, 57, 37, 46, 43, light);
                    Block(texture, 64, 43, 32, 28, color);
                    Block(texture, 75, 48, 10, 18, dark);
                    Block(texture, 71, 52, 18, 10, dark);
                    Block(texture, 20, 41, 22, 4, middle);
                    Block(texture, 118, 41, 22, 4, middle);
                }
                else
                {
                    Block(texture, 54, 84, 52, 54, color);
                    Block(texture, 61, 126, 38, 12, light);
                    Block(texture, 66, 108, 12, 8, dark);
                    Block(texture, 83, 108, 12, 8, dark);
                    Block(texture, 40, 40, 80, 44, color);
                    Block(texture, 53, 32, 23, 13, light);
                    Block(texture, 84, 32, 23, 13, light);
                    Block(texture, 31, 49, 12, 25, middle);
                    Block(texture, 117, 49, 12, 25, middle);
                }

                Block(texture, 9, 8, width-18, 22, new Color32(12, 20, 29, 255));

                // OS에 한국어 Font가 있으면 실제 글자도 PNG에 넣습니다.
                // 글꼴 렌더링을 지원하지 않는 환경에서도 그림 생성은 계속됩니다.
                if (font != null)
                {
                    try { DrawLabel(texture, label, font); }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("[Battle] 임시 이미지 글자 렌더링 생략: " + exception.Message);
                    }
                }

                texture.Apply();
                byte[] png = texture.EncodeToPNG();
                File.WriteAllBytes(path, png);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("이미지 가져오기에 실패했습니다: " + path);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            Sprite result = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (result == null)
                throw new InvalidOperationException("스프라이트 등록에 실패했습니다: " + path);
            return result;
        }

        private static void Block(Texture2D tex, int x, int y, int w, int h, Color32 c)
        {
            for (int py = Mathf.Max(0, y); py < Mathf.Min(tex.height, y + h); py++)
                for (int px = Mathf.Max(0, x); px < Mathf.Min(tex.width, x + w); px++)
                    tex.SetPixel(px, py, c);
        }

        private static void DrawLabel(Texture2D output, string label, Font font)
        {
            if (string.IsNullOrEmpty(label) || !font.dynamic) return;
            int size = 17;
            font.RequestCharactersInTexture(label, size, FontStyle.Normal);

            CharacterInfo[] glyphs = new CharacterInfo[label.Length];
            int total = 0;

            for (int i = 0; i < label.Length; i++)
            {
                if (!font.GetCharacterInfo(label[i], out glyphs[i], size, FontStyle.Normal))
                    return;
                total += glyphs[i].advance;
            }

            if (total <= 0 || total > output.width - 10) return;
            Texture atlas = font.material == null ? null : font.material.mainTexture;
            if (atlas == null) return;

            RenderTexture previous = RenderTexture.active;
            RenderTexture temp = RenderTexture.GetTemporary(
                atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = null;

            try
            {
                Graphics.Blit(atlas, temp);
                RenderTexture.active = temp;
                copy = new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, atlas.width, atlas.height), 0, 0);
                copy.Apply();

                int pen = (output.width - total) / 2;
                const int baseline = 13;

                foreach (var glyph in glyphs)
                {
                    int width = glyph.maxX - glyph.minX;
                    int height = glyph.maxY - glyph.minY;

                    for (int y = 0; y < height; y++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            int ox = pen + glyph.minX + x;
                            int oy = baseline + glyph.minY + y;
                            if (ox < 0 || ox >= output.width || oy < 8 || oy >= 30)
                                continue;

                            float u = (x + 0.5f) / Mathf.Max(1, width);
                            float v = (y + 0.5f) / Mathf.Max(1, height);
                            Vector2 lo = Vector2.Lerp(glyph.uvBottomLeft, glyph.uvBottomRight, u);
                            Vector2 hi = Vector2.Lerp(glyph.uvTopLeft, glyph.uvTopRight, u);
                            Vector2 uv = Vector2.Lerp(lo, hi, v);
                            float alpha = copy.GetPixelBilinear(uv.x, uv.y).a;

                            if (alpha > 0.06f)
                                output.SetPixel(ox, oy,
                                    Color.Lerp(output.GetPixel(ox, oy), Color.white, alpha));
                        }
                    }

                    pen += glyph.advance;
                }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temp);
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
            }
        }
    }
}
