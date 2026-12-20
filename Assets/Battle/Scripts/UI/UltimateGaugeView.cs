using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    public sealed class UltimateGaugeView : MonoBehaviour
    {
        [SerializeField] private RectTransform fill;
        [SerializeField] private Text value;

        public static UltimateGaugeView Create(Transform parent, Font font,
            float x, float y, float w, float h)
        {
            var root = UiFactory.Rect(parent, "UltimateGauge", x, y, w, h);
            var view = root.gameObject.AddComponent<UltimateGaugeView>();

            UiFactory.Label(root, "Title", "공용 궁극기", font, 20,
                0, 0, w, 30, UiFactory.Muted);
            var bg = UiFactory.Image(root, "Background", 0, 32, w, 29,
                new Color32(14, 23, 32, 255));
            view.fill = UiFactory.Fill(bg.transform, "Charge", UiFactory.Amber).rectTransform;
            view.value = UiFactory.Label(bg.transform, "Value", "0 / 100", font, 18,
                0, 0, w, 29, UiFactory.Ink, TextAnchor.MiddleCenter);
            return view;
        }

        public void Bind(UltimateGauge gauge)
        {
            float ratio = gauge == null ? 0f : gauge.Normalized;
            UiFactory.SetFill(fill, ratio);
            value.text = gauge == null ? "0 / 100"
                : gauge.Value.ToString("0.#", CultureInfo.InvariantCulture) + " / " +
                    gauge.Maximum.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }
}
