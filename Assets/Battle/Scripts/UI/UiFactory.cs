using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    // 공통 UI 생성 도구. 에디터와 게임에서 같은 부품을 사용합니다.
    public static class UiFactory
    {
        // 기존 1920x1080 레이아웃 기준 글씨를 전반적으로 25% 키웁니다.
        public const float FontScale = 1.25f;
        // Project Error 화면(파란 CRT)과 어울리는 색: 짙은 남색 판, 옅은 파란 테두리, 흰 글자
        public static readonly Color32 Background = new Color32(6, 10, 38, 255);
        public static readonly Color32 PanelColor = new Color32(9, 20, 72, 236);
        public static readonly Color32 Edge = new Color32(126, 156, 232, 255);
        public static readonly Color32 Ink = new Color32(242, 246, 255, 255);
        public static readonly Color32 Muted = new Color32(168, 188, 238, 255);
        public static readonly Color32 Glow = new Color32(178, 200, 255, 150);
        public static readonly Color32 Cyan = new Color32(81, 213, 203, 255);
        public static readonly Color32 Amber = new Color32(244, 190, 94, 255);
        public static readonly Color32 Red = new Color32(211, 92, 101, 255);
        public static readonly Color32 Green = new Color32(80, 206, 132, 255);

        public static RectTransform Rect(Transform parent, string name,
            float x, float y, float width, float height)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            var rect = obj.GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Image Image(Transform parent, string name,
            float x, float y, float w, float h, Color color, bool raycast = false)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            // 창·판에는 얇은 빛 테두리
            if (name == "Window" || name.EndsWith("Panel") || name.EndsWith("Bar"))
            {
                var outline = rect.gameObject.AddComponent<Outline>();
                outline.effectColor = Glow; outline.effectDistance = new Vector2(2f, -2f);
            }
            return img;
        }

        public static Image Fill(Transform parent, string name, Color color, bool raycast = false)
        {
            var image = Image(parent, name, 0, 0, 0, 0, color, raycast);
            Stretch(image.rectTransform);
            return image;
        }

        public static Text Label(Transform parent, string name, string value,
            Font font, int size, float x, float y, float w, float h,
            Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bestFit = false)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.color = color;
            int displaySize = Mathf.Max(11, Mathf.RoundToInt(size * FontScale));
            text.fontSize = displaySize;
            text.alignment = align;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            // 큰 글씨가 긴 카드 이름이나 좁은 버튼 밖으로 잘리지 않게 합니다.
            // 기존 bestFit 매개변수는 호출 호환성을 위해 유지합니다.
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(displaySize, Mathf.Max(11, size / 2));
            text.resizeTextMaxSize = displaySize;
            return text;
        }

        public static Button Button(Transform parent, string name, string title, Font font,
            float x, float y, float w, float h, Color color)
        {
            var image = Image(parent, name, x, y, w, h, color, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
            colors.disabledColor = new Color(0.47f, 0.47f, 0.47f, 0.72f);
            colors.colorMultiplier = 1f;
            button.colors = colors;

            var label = Label(image.transform, "Label", title, font, 25,
                4, 2, w - 8, h - 4, Ink, TextAnchor.MiddleCenter, true);
            label.fontStyle = FontStyle.Bold;
            // 버튼: 옅은 파란 테두리 + 글자 그림자
            var edge = image.gameObject.AddComponent<Outline>();
            edge.effectColor = Glow; edge.effectDistance = new Vector2(2f, -2f);
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, .08f, .8f); shadow.effectDistance = new Vector2(2f, -2f);
            return button;
        }

        public static void SetFill(RectTransform fill, float ratio)
        {
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }
    }
}
