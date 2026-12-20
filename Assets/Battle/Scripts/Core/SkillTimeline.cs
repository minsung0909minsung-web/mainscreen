using UnityEngine;

namespace BattleSystem
{
    // 모든 시각 요소와 실제 효과가 공유하는 시간표. 시간은 히트스톱/일시정지 중 멈춥니다.
    public sealed class SkillTimeline
    {
        private const float Epsilon = 0.00001f;
        public readonly float BodyDuration, CastDuration, EffectDuration;
        public readonly float LaunchTime, FlightDuration, EffectStartTime, HitTime, EndTime;
        public readonly float PortalDepartureTime, PortalReturnTime;
        public bool HasProjectile => LaunchTime >= 0f;
        public bool HasPortal => PortalDepartureTime >= 0f;

        public SkillTimeline(SkillData skill, float fallbackWindup, bool hasTarget, bool canTeleport)
        {
            BodyDuration = skill.BodyDuration;
            CastDuration = skill.CastDuration;
            EffectDuration = skill.ImpactDuration;
            SpriteMotion reference = BodyDuration > 0f ? skill.bodyMotion : skill.castEffect;
            float windup = skill.WindupDuration > 0f
                ? skill.WindupDuration * Mathf.Clamp01(skill.impactFraction) : Mathf.Max(0f, fallbackWindup);
            // 그림이 없는 기본 공격은 짧은 전진의 정점에 맞춥니다.
            PortalDepartureTime = PortalReturnTime = LaunchTime = -1f;
            FlightDuration = 0f;
            if (skill.HasPortalTimeline && canTeleport)
            {
                PortalDepartureTime = FrameTime(skill.bodyMotion, skill.teleportDepartureFrame, windup);
                PortalReturnTime = FrameTime(skill.bodyMotion, skill.teleportReturnFrame, windup);
                HitTime = FrameTime(skill.bodyMotion, skill.teleportImpactFrame, windup);
                EffectStartTime = HitTime;
            }
            else if (skill.projectileSprite != null && hasTarget)
            {
                LaunchTime = FrameTime(reference, skill.projectileLaunchFrame, windup);
                FlightDuration = Mathf.Max(0.05f, skill.projectileSeconds);
                HitTime = LaunchTime + FlightDuration;
                EffectStartTime = HitTime;
            }
            else if (EffectDuration > 0f && hasTarget && skill.impactEffectHitFrame > 0)
            {
                EffectStartTime = FrameTime(reference, skill.effectStartFrame, windup);
                HitTime = EffectStartTime + FrameTime(skill.impactEffect, skill.impactEffectHitFrame, 0f);
            }
            else
            {
                HitTime = FrameTime(reference, skill.exactImpactFrame, windup);
                EffectStartTime = HitTime;
            }

            EndTime = Mathf.Max(Mathf.Max(BodyDuration, CastDuration),
                Mathf.Max(HitTime + 0.06f, EffectStartTime + (hasTarget ? EffectDuration : 0f)));
        }

        private static float FrameTime(SpriteMotion motion, int number, float fallback)
        {
            return motion != null && motion.HasFrames && number >= 1 && number <= motion.frames.Length
                ? (number - 1) * motion.Step : fallback;
        }

        public static int FrameIndex(SpriteMotion motion, float time)
        {
            if (motion == null || !motion.HasFrames || time < 0f || time >= motion.Duration) return -1;
            return Mathf.Clamp(Mathf.FloorToInt((time + Epsilon) / motion.Step), 0, motion.frames.Length - 1);
        }

        public static Sprite Sample(SpriteMotion motion, float time)
        {
            int index = FrameIndex(motion, time);
            return index < 0 ? null : motion.frames[index];
        }

        // 화면이 느려져도 타격, 발사, 포탈 순간이동, 효과 시작을 절대로 건너뛰지 않습니다.
        public float Advance(float elapsed, float dt)
        {
            float next = Mathf.Min(EndTime, elapsed + Mathf.Max(0f, dt));
            next = StopAt(elapsed, next, LaunchTime);
            next = StopAt(elapsed, next, EffectStartTime);
            next = StopAt(elapsed, next, HitTime);
            next = StopAt(elapsed, next, PortalDepartureTime);
            next = StopAt(elapsed, next, PortalReturnTime);
            next = StopAt(elapsed, next, BodyDuration);
            return next;
        }

        private static float StopAt(float elapsed, float next, float point)
        {
            return point > elapsed && point < next ? point : next;
        }
    }
}
