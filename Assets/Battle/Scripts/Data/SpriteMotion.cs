using System;
using UnityEngine;

namespace BattleSystem
{
    // 연속 PNG를 시간 순서대로 재생합니다.
    [Serializable]
    public sealed class SpriteMotion
    {
        public Sprite[] frames = new Sprite[0];
        [Min(0.02f)] public float secondsPerFrame = 0.1f;
        public bool HasFrames => frames != null && frames.Length > 0;
        public float Step => Mathf.Max(0.02f, secondsPerFrame);
        public float Duration => HasFrames ? frames.Length * Step : 0f;

        public Sprite At(float elapsed, bool loop)
        {
            if (!HasFrames) return null;
            int index = Mathf.Max(0, Mathf.FloorToInt(elapsed / Step));
            index = loop ? index % frames.Length : Mathf.Min(index, frames.Length - 1);
            return frames[index];
        }
    }
}
