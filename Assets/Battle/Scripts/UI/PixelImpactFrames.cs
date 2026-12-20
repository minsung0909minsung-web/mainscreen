using UnityEngine;

namespace BattleSystem
{
    // 원본 캐릭터 파일과 무관한 투명 배경 도트 타격 이펙트.
    // 픽셀을 직접 찍어 만든 5프레임 스프라이트이며 외부 패키지가 필요 없습니다.
    public sealed class PixelImpactFrames
    {
        public const int Count = 5;
        public const float FrameSeconds = 0.046f;
        private const int Size = 40;
        private readonly Sprite[] frames = new Sprite[Count];

        public Sprite Get(int index)
        {
            index = Mathf.Clamp(index, 0, Count - 1);
            if (frames[index] != null) return frames[index];

            var pixels = new Color32[Size * Size];
            var amber = new Color32(255, 179, 73, 255);
            var pale = new Color32(255, 238, 158, 255);
            var white = new Color32(255, 255, 246, 255);
            int center = Size / 2;
            int reach = 7 + index * 3;
            int gap = index == 0 ? 0 : index * 2;

            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int dx = Mathf.Abs(x - center), dy = Mathf.Abs(y - center);
                    int radius = Mathf.Max(dx, dy);
                    bool ray = Mathf.Min(dx, dy) <= (index < 2 ? 1 : 0)
                        || Mathf.Abs(dx - dy) <= (index == 0 ? 1 : 0);
                    if (radius >= gap && radius <= reach && ray)
                        pixels[y * Size + x] = radius < reach * 0.55f ? white : amber;
                    if (index < 2 && dx + dy <= 4 - index)
                        pixels[y * Size + x] = pale;
                }
            for (int j = 0; j < 8; j++)
            {
                float angle = (j * 45f + 22.5f) * Mathf.Deg2Rad;
                int distance = 6 + index * 3;
                int x = center + Mathf.RoundToInt(Mathf.Cos(angle) * distance);
                int y = center + Mathf.RoundToInt(Mathf.Sin(angle) * distance);
                if (x >= 0 && y >= 0 && x < Size && y < Size)
                    pixels[y * Size + x] = j % 2 == 0 ? pale : amber;
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.name = "BattleImpact_" + index;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            frames[index] = Sprite.Create(texture, new Rect(0, 0, Size, Size),
                new Vector2(0.5f, 0.5f), Size, 0, SpriteMeshType.FullRect);
            return frames[index];
        }

        public void Dispose()
        {
            foreach (Sprite sprite in frames)
            {
                if (sprite == null) continue;
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
        }
    }
}
