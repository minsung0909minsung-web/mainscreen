using UnityEngine;

namespace BattleSystem
{
    public sealed class UltimateGauge
    {
        public float Maximum { get; }
        public float GainPerDamage { get; }
        public float Value { get; private set; }
        public bool IsReady => Value >= Maximum;
        public float Normalized => Value / Maximum;

        public UltimateGauge(float maximum, float gainPerDamage)
        {
            Maximum = Mathf.Max(1f, maximum);
            GainPerDamage = Mathf.Max(0f, gainPerDamage);
        }

        public void AddDamage(int actualHealthLoss)
        {
            Value = Mathf.Clamp(
                Value + Mathf.Max(0, actualHealthLoss) * GainPerDamage,
                0f, Maximum);
        }

        public void Reset()
        {
            Value = 0f;
        }
    }
}
