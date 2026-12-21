using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    // 강화 쥐는 AI 시안의 자주색/빨간 주사기 색상만 원본의 각 픽셀에 적용합니다.
    // 그림·프레임 순서·투명도는 그대로 유지하며 사용자 교체 파일은 덮어쓰지 않습니다.
    internal static class MutantRatArt
    {
        private const string Source = "Assets/Battle/Art/Animations/MutantRat";
        private const string Destination = "Assets/Battle/Art/Animations/EnhancedRat";
        private static readonly string[] Folders = { "Idle", "Skill1", "Skill2", "Hit" };

        internal static void EnsureEnhancedFrames()
        {
            bool changed = false;
            foreach (string folder in Folders)
            {
                string sourceFolder = Path.Combine(Source, folder);
                if (!Directory.Exists(sourceFolder))
                    throw new InvalidOperationException("돌연변이 쥐 그림 폴더가 없습니다: " + sourceFolder);
                string[] paths = Directory.GetFiles(sourceFolder, "*.png");
                if (paths.Length == 0)
                    throw new InvalidOperationException("돌연변이 쥐 그림이 없습니다: " + sourceFolder);
                string targetFolder = Path.Combine(Destination, folder);
                Directory.CreateDirectory(targetFolder);

                foreach (string path in paths)
                {
                    string target = Path.Combine(targetFolder, Path.GetFileName(path));
                    if (File.Exists(target)) continue;

                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                            throw new InvalidOperationException("돌연변이 쥐 그림을 읽을 수 없습니다: " + path);
                        Color32[] colors = texture.GetPixels32();
                        for (int i = 0; i < colors.Length; i++) colors[i] = EnhancedColor(colors[i]);
                        texture.SetPixels32(colors);
                        texture.Apply(false, false);
                        File.WriteAllBytes(target, ImageConversion.EncodeToPNG(texture));
                        changed = true;
                    }
                    finally { UnityEngine.Object.DestroyImmediate(texture); }
                }
            }
            if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        internal static Color32 EnhancedColor(Color32 original)
        {
            if (original.a == 0) return original;
            int rgb = (original.r << 16) | (original.g << 8) | original.b;
            switch (rgb)
            {
                case 0x4B4847: return new Color32(83, 43, 93, original.a);     // 보라색 몸통
                case 0x2E2C2C: return new Color32(46, 25, 56, original.a);     // 어두운 외곽
                case 0xED8664: return new Color32(190, 110, 153, original.a);  // 귀·발·꼬리
                case 0xBE502C: return new Color32(145, 58, 103, original.a);
                case 0x944025: return new Color32(105, 36, 75, original.a);
                case 0xF87C53: return new Color32(211, 116, 158, original.a);
                case 0xFE4305: return new Color32(255, 20, 46, original.a);    // 붉은 눈
                case 0x0AB030: return new Color32(244, 22, 84, original.a);    // 붉은 약물
                case 0x035916: return new Color32(142, 10, 52, original.a);
                default: return original; // 검정 테두리, 흰 이빨 등은 보존
            }
        }
    }
}
