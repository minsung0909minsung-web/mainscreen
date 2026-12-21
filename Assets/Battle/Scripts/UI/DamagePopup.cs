using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    public sealed class DamagePopup : MonoBehaviour
    {
        private Text label;
        private RectTransform rect;
        private Vector2 origin;
        private BattleUI ui;
        private bool damage;
        private CharacterView anchorView;
        private CharacterUnit anchorUnit;
        private float rise;

        public static void Spawn(Transform parent, Font font,
            Vector2 position, CombatFeedback feedback, BattleUI owner = null, CharacterView targetView = null)
        {
            string caption;
            Color color;
            switch (feedback.Kind)
            {
                case FeedbackKind.Heal: caption = "+" + feedback.Amount; color = UiFactory.Green; break;
                case FeedbackKind.Shield: caption = "방어막 +" + feedback.Amount; color = UiFactory.Cyan; break;
                case FeedbackKind.ShieldAbsorb: caption = "방어막 -" + feedback.Amount; color = UiFactory.Cyan; break;
                case FeedbackKind.Buff: caption = "강화"; color = UiFactory.Amber; break;
                case FeedbackKind.Debuff: caption = "상태 효과"; color = UiFactory.Amber; break;
                case FeedbackKind.DamageOverTime: caption = "-" + feedback.Amount; color = new Color32(255, 68, 68, 255); break;
                default: caption = "-" + feedback.Amount; color = new Color32(255, 68, 68, 255); break;
            }

            bool isDamage = feedback.Kind == FeedbackKind.Damage || feedback.Kind == FeedbackKind.DamageOverTime;
            var text = UiFactory.Label(parent, "DamagePopup", caption, font, isDamage ? 48 : 30,
                position.x, -position.y, 210, 62, color, TextAnchor.MiddleCenter, true);
            text.fontStyle = FontStyle.Bold;
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
            var popup = text.gameObject.AddComponent<DamagePopup>();
            popup.label = text;
            popup.rect = text.rectTransform;
            popup.rect.pivot = new Vector2(0.5f, 0.5f);
            popup.rect.anchoredPosition += new Vector2(105f, -31f);
            popup.origin = popup.rect.anchoredPosition;
            popup.ui = owner;
            popup.damage = isDamage;
            popup.anchorView = targetView;
            popup.anchorUnit = targetView != null ? targetView.Unit : null;
            popup.StartCoroutine(popup.Animate());
        }

        private void LateUpdate()
        {
            FollowAnchor();
        }

        private void FollowAnchor()
        {
            if (rect == null) return;
            if (anchorView != null && anchorView.Unit == anchorUnit && rect.parent != null)
            {
                Vector3 point = rect.parent.InverseTransformPoint(anchorView.DamageNumberWorld);
                origin = new Vector2(Mathf.Clamp(point.x, 105f, 1815f),
                    Mathf.Clamp(point.y + (damage ? 70f : 110f), -1010f, -65f) - 31f);
            }
            rect.anchoredPosition = origin + new Vector2(0f, rise);
        }

        private IEnumerator Animate()
        {
            float elapsed = 0f;
            Color original = label.color;

            while (elapsed < 1.05f)
            {
                elapsed += ui != null ? ui.PresentationDeltaTime : Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / 1.05f);
                rise = 54f * t;
                FollowAnchor();
                float pop = damage ? Mathf.Lerp(1.22f, 1f, Mathf.Clamp01(elapsed / 0.18f)) : 1f;
                rect.localScale = Vector3.one * pop;
                Color color = original;
                color.a *= 1f - t * t;
                label.color = color;
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
