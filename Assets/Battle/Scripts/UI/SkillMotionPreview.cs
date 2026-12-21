using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    // 카드 설명을 보는 동안만 실제 스킬 프레임을 반복합니다.
    // 전투 상태나 궁극기 게이지에는 영향을 주지 않습니다.
    public sealed class SkillMotionPreview : MonoBehaviour
    {
        [SerializeField] private Image actor;
        [SerializeField] private Image cast;
        [SerializeField] private Image impact;
        [SerializeField] private Image projectile;
        [SerializeField] private Text hint;
        private CharacterData character;
        private SkillData skill;
        private float elapsed;

        public static SkillMotionPreview Create(Transform parent, Font font)
        {
            var panel = UiFactory.Image(parent, "MotionPreview", 12, 12, 338, 326,
                new Color32(10, 17, 25, 255));
            panel.gameObject.AddComponent<RectMask2D>();
            var result = panel.gameObject.AddComponent<SkillMotionPreview>();
            UiFactory.Label(panel.transform, "Title", "스킬 모션", font, 20,
                10, 8, 318, 28, UiFactory.Cyan, TextAnchor.MiddleCenter);
            UiFactory.Image(panel.transform, "Ground", 20, 273, 298, 2,
                new Color32(76, 96, 110, 255));
            result.actor = MakeImage(panel.transform, "Actor");
            result.cast = MakeImage(panel.transform, "CastEffect");
            result.impact = MakeImage(panel.transform, "ImpactEffect");
            result.projectile = MakeImage(panel.transform, "Projectile");
            result.hint = UiFactory.Label(panel.transform, "Hint", "반복 재생", font, 16,
                10, 292, 318, 24, UiFactory.Muted, TextAnchor.MiddleCenter);
            return result;
        }

        private static Image MakeImage(Transform parent, string name)
        {
            var image = UiFactory.Image(parent, name, 0, 0, 100, 100, Color.white);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public void Bind(CharacterData data, SkillData ability)
        {
            character = data;
            skill = ability;
            elapsed = 0f;
            if (hint != null)
                hint.text = skill != null && (skill.WindupDuration > 0f ||
                    skill.ImpactDuration > 0f || skill.projectileSprite != null)
                    ? "반복 재생" : "연결된 스킬 모션 없음";
            Render();
        }

        private void Update()
        {
            if (skill == null || character == null) return;
            elapsed += Time.unscaledDeltaTime;
            Render();
        }

        private static Sprite Frame(SpriteMotion motion, float t, bool loop)
        {
            return motion == null ? null : motion.At(Mathf.Max(0f, t), loop);
        }

        private void Render()
        {
            if (skill == null || character == null)
            {
                actor.enabled = cast.enabled = impact.enabled = projectile.enabled = false;
                return;
            }

            float move = skill.moveToTarget && !skill.HasPortalTimeline ? Mathf.Max(0.05f, skill.moveSeconds) : 0f;
            // 동일한 스킬 시간표를 사용하여 실제 전투와 미리보기의 타이밍을 맞춥니다.
            var timeline = new SkillTimeline(skill, 0.15f, true, true);
            float launch = timeline.LaunchTime;
            float flight = timeline.FlightDuration;
            float actionEnd = timeline.EndTime;
            float total = move * 2f + actionEnd + 0.42f;
            float t = elapsed % Mathf.Max(0.42f, total);
            float actionTime = t - move;
            bool action = actionTime >= 0f && actionTime < actionEnd;

            bool showTwoPositions = skill.HasPortalTimeline || skill.moveToTarget || skill.projectileSprite != null ||
                (skill.impactEffect != null && skill.impactEffect.HasFrames);
            float x = showTwoPositions ? 112f : 169f;
            if (skill.HasPortalTimeline && actionTime >= 0f && actionTime < skill.BodyDuration)
            {
                int frame = SkillTimeline.FrameIndex(skill.bodyMotion, actionTime) + 1;
                x = frame >= skill.teleportDepartureFrame && frame < skill.teleportReturnFrame ? 215f : 112f;
            }
            else if (move > 0f)
            {
                float motionFraction = t < move ? Mathf.Clamp01(t / move)
                    : action ? 1f : 1f - Mathf.Clamp01((actionTime - actionEnd) / move);
                x = Mathf.Lerp(112f, 215f, motionFraction);
            }

            Sprite body = action && actionTime < skill.BodyDuration
                ? SkillTimeline.Sample(skill.bodyMotion, actionTime) : null;
            int number = skill.HasPortalTimeline && actionTime >= 0f && actionTime < skill.BodyDuration
                ? SkillTimeline.FrameIndex(skill.bodyMotion, actionTime) + 1 : 0;
            bool blank = skill.HasPortalTimeline &&
                (number == skill.teleportDepartureFrame || number == skill.teleportReturnFrame);
            if (!blank && body == null) body = Frame(character.idleMotion, t, true);
            if (!blank && body == null) body = character.battleSprite != null ? character.battleSprite : character.portraitSprite;
            actor.enabled = body != null && !blank;
            actor.sprite = body;
            if (body != null)
            {
                bool calibrated = character.idleMotion != null && character.idleMotion.HasFrames;
                float h = calibrated ? 160f * character.displayBodyScale /
                    Mathf.Max(0.1f, character.idleHeightFraction) : 185f;
                float w = h * body.rect.width / Mathf.Max(1f, body.rect.height);
                Vector2 anchor = calibrated ? character.poseAnchor : new Vector2(0.5f, 1f);
                // 큰 스킬 프레임도 미리보기 영역 밖은 마스크로 가립니다.
                UiFactory.Place(actor.rectTransform, x - anchor.x * w,
                    273f - anchor.y * h, w, h);
            }

            ShowEffect(cast, actionTime >= 0f && actionTime < skill.CastDuration
                ? SkillTimeline.Sample(skill.castEffect, actionTime) : null, x, 164f, 208f);
            bool offensive = skill.target == SkillTarget.SingleEnemy || skill.target == SkillTarget.AllEnemies;
            float impactX = offensive && showTwoPositions ? 265f : x;
            float effectTime = actionTime - timeline.EffectStartTime;
            ShowEffect(impact, effectTime >= 0f && effectTime < skill.ImpactDuration
                ? SkillTimeline.Sample(skill.impactEffect, effectTime) : null, impactX, 165f, 155f);
            float projectileTime = actionTime - launch;
            float flightX = Mathf.Lerp(x, 268f, Mathf.Clamp01(projectileTime / Mathf.Max(0.05f, flight)));
            ShowEffect(projectile, timeline.HasProjectile && projectileTime >= 0f && projectileTime <= flight
                ? skill.projectileSprite : null, flightX, 165f, 86f);
        }

        private static void ShowEffect(Image image, Sprite sprite, float x, float y, float size)
        {
            image.enabled = sprite != null;
            image.sprite = sprite;
            if (sprite != null)
                UiFactory.Place(image.rectTransform, x - size / 2f, y - size / 2f, size, size);
        }
    }
}
