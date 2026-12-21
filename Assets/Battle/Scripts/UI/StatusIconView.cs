using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleSystem
{
    // 같은 종류의 중첩 상태는 한 아이콘으로 묶고, 마우스를 올리면 각각의 수치/남은 턴을 표시합니다.
    public sealed class StatusIconView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const float Size = 30f;
        [SerializeField] private EffectType type;
        [SerializeField] private Text symbol;
        [SerializeField] private Text countLabel;
        private BattleUI ui;
        private readonly List<StatusEffect> effects = new List<StatusEffect>();
        private bool hovered;

        public RectTransform Rect => (RectTransform)transform;
        public EffectType Type => type;

        public static StatusIconView Create(Transform parent, Font font, EffectType kind)
        {
            Color color;
            string glyph;
            switch (kind)
            {
                case EffectType.AttackUp: color = new Color32(30, 132, 84, 255); glyph = "↑"; break;
                case EffectType.AttackDown: color = new Color32(165, 59, 63, 255); glyph = "↓"; break;
                case EffectType.Stun: color = new Color32(167, 119, 34, 255); glyph = "!"; break;
                case EffectType.Taunt: color = new Color32(196, 70, 40, 255); glyph = "◎"; break;
                default: color = new Color32(119, 65, 155, 255); glyph = "●"; break;
            }
            var bg = UiFactory.Image(parent, "Status_" + kind, 0, 0, Size, Size, color, true);
            var icon = bg.gameObject.AddComponent<StatusIconView>();
            icon.type = kind;
            icon.symbol = UiFactory.Label(bg.transform, "Symbol", glyph, font, 23,
                0, 0, Size, Size, Color.white, TextAnchor.MiddleCenter);
            icon.symbol.fontStyle = FontStyle.Bold;
            icon.countLabel = UiFactory.Label(bg.transform, "StackCount", "", font, 11,
                14, 15, 16, 15, Color.white, TextAnchor.MiddleCenter);
            icon.gameObject.SetActive(false);
            return icon;
        }

        public bool Bind(BattleUI owner, IReadOnlyList<StatusEffect> statuses)
        {
            ui = owner;
            effects.Clear();
            if (statuses != null)
                foreach (StatusEffect status in statuses)
                    if (status.Type == type && status.RemainingTurns > 0)
                        effects.Add(status);
            bool visible = effects.Count > 0;
            gameObject.SetActive(visible);
            if (!visible) return false;
            countLabel.text = effects.Count > 1 ? effects.Count.ToString() : "";
            if (hovered) ui?.ShowStatusTooltip(this);
            return true;
        }

        public string GetDescription()
        {
            var text = new StringBuilder();
            for (int i = 0; i < effects.Count; i++)
            {
                if (i > 0) text.AppendLine();
                text.Append(effects[i].Description);
                if (effects[i].RemainingTurns == int.MaxValue) text.Append(" · 전투 종료까지");
                else text.Append(" · 남은 ").Append(effects[i].RemainingTurns).Append("턴");
            }
            return text.ToString();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            ui?.ShowStatusTooltip(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            ui?.HideStatusTooltip(this);
        }

        private void OnDisable()
        {
            hovered = false;
            ui?.HideStatusTooltip(this);
        }
    }
}
