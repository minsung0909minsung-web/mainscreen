using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    public sealed class HealthBar : MonoBehaviour
    {
        [SerializeField] private RectTransform currentFill;
        [SerializeField] private Text valueLabel;
        [SerializeField] private GameObject shieldRoot;
        [SerializeField] private RectTransform shieldFill;
        [SerializeField] private Text shieldLabel;

        private static readonly Color32 ShieldBlue = new Color32(91, 205, 247, 255);

        public static HealthBar Create(Transform parent, Font font,
            float x, float y, float w, float h)
        {
            var root = UiFactory.Rect(parent, "HealthBar", x, y, w, h);
            var bar = root.gameObject.AddComponent<HealthBar>();
            var background = UiFactory.Image(root, "LostHealth", 0, 0, w, 31f,
                new Color32(155, 50, 65, 255));
            bar.currentFill = UiFactory.Fill(background.transform, "CurrentHealth", UiFactory.Green).rectTransform;
            bar.valueLabel = UiFactory.Label(root, "HP", "0 / 0", font, 23,
                0, 0, w, 31f, Color.white, TextAnchor.MiddleCenter, true);
            AddValueOutline(bar.valueLabel, 2.2f);

            // 방어막은 체력과 섞지 않고 별도의 하늘색 막대로 표시합니다.
            var shield = UiFactory.Image(root, "ShieldBar", 0, 33, w, 22f,
                new Color32(25, 59, 80, 240));
            bar.shieldRoot = shield.gameObject;
            bar.shieldFill = UiFactory.Fill(shield.transform, "ShieldFill", ShieldBlue).rectTransform;
            bar.shieldLabel = UiFactory.Label(shield.transform, "ShieldValue", "", font, 16,
                0, 0, w, 22, Color.white, TextAnchor.MiddleCenter, true);
            AddValueOutline(bar.shieldLabel, 1.6f);
            bar.shieldRoot.SetActive(false);
            return bar;
        }

        private static void AddValueOutline(Text label, float size)
        {
            label.fontStyle = FontStyle.Bold;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(size, -size);
            outline.useGraphicAlpha = true;
        }

        public void Bind(CharacterUnit unit)
        {
            if (unit == null) return;
            UiFactory.SetFill(currentFill, (float)unit.CurrentHealth / unit.MaxHealth);
            valueLabel.text = unit.CurrentHealth + " / " + unit.MaxHealth;
            if (shieldRoot != null)
            {
                shieldRoot.SetActive(unit.Shield > 0);
                UiFactory.SetFill(shieldFill, Mathf.Clamp01((float)unit.Shield / unit.MaxHealth));
                shieldLabel.text = "방어막 " + unit.Shield;
            }
        }
    }
}
