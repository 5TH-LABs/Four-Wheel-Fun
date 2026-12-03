using UnityEngine;

namespace FWF.Radio
{
    // Radio-side charge store. Pickups and safe fires call the methods below.
    public sealed class RadioPower : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float secondsPerBattery = 45f;
        [SerializeField, Min(1)] private int capacity = 5;
        [SerializeField, Min(0)] private int startingBatteries = 3;

        public float RemainingSeconds { get; private set; }

        private void Awake() => ResetCharge();

        public void ResetCharge() => RemainingSeconds = Mathf.Min(startingBatteries, capacity) * secondsPerBattery;

        public float Consume(float seconds)
        {
            float used = Mathf.Clamp(seconds, 0f, RemainingSeconds);
            RemainingSeconds -= used;
            return used;
        }

        public bool TryAddBattery()
        {
            if (RemainingSeconds > (capacity - 1) * secondsPerBattery) return false;
            RemainingSeconds += secondsPerBattery;
            return true;
        }

        public bool TryCrank() => RemainingSeconds == 0f && TryAddBattery();
    }
}
