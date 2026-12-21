using UnityEngine;

namespace BattleSystem
{
    public static class BattleFontUtility
    {
        public static Font BuiltIn()
        {
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // Windows에서는 맑은 고딕, 다른 OS에서는 설치된 한국어 폰트를 사용합니다.
        // 폰트 파일을 외부로 복사하거나 별도 패키지를 설치하지 않습니다.
        public static Font CreateKoreanFont()
        {
            string[] names = { "DungGeunMo", "둥근모꼴", "Malgun Gothic", "맑은 고딕",
                "Noto Sans KR", "Noto Sans CJK KR", "Apple SD Gothic Neo",
                "NanumGothic", "Arial Unicode MS" };

            foreach (string name in names)
            {
                Font candidate = null;
                try
                {
                    candidate = Font.CreateDynamicFontFromOSFont(name, 28);
                    if (candidate != null && candidate.HasCharacter('한')
                        && candidate.HasCharacter('글'))
                        return candidate;
                }
                catch (System.Exception)
                {
                    // 이 OS에서 없는 폰트이면 다음 후보를 확인합니다.
                }

                if (candidate != null)
                {
                    if (Application.isPlaying) Object.Destroy(candidate);
                    else Object.DestroyImmediate(candidate);
                }
            }

            return null;
        }

        public static void Apply(Transform root, Font font)
        {
            if (font == null) return;
            foreach (var label in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                label.font = font;
        }
    }
}
