using System;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>The axe in the right hand: wind back, strike, recover. The hit lands partway through.</summary>
    public sealed class HeldAxe : MonoBehaviour
    {
        const float WindUp = 0.14f;
        const float Impact = 0.26f;
        const float Duration = 0.6f;

        private Quaternion rest;
        private float time = -1f;
        private Action onImpact;

        public bool Swinging => time >= 0f;

        private void Awake() => rest = transform.localRotation;

        public bool Play(Action impact)
        {
            if (Swinging) return false;
            onImpact = impact;
            time = 0f;
            return true;
        }

        private void Update()
        {
            if (!Swinging) return;
            time += Time.deltaTime;
            float angle = time < WindUp ? Mathf.Lerp(0f, -28f, time / WindUp)
                : time < Impact ? Mathf.Lerp(-28f, 65f, (time - WindUp) / (Impact - WindUp))
                : Mathf.Lerp(65f, 0f, (time - Impact) / (Duration - Impact));
            transform.localRotation = Quaternion.Euler(angle, 0f, 0f) * rest;

            if (onImpact != null && time >= Impact)
            {
                var hit = onImpact;
                onImpact = null;
                hit();
            }
            if (time >= Duration) Rest();
        }

        private void Rest()
        {
            time = -1f;
            onImpact = null;
            transform.localRotation = rest;
        }

        private void OnDisable()
        {
            if (Swinging) Rest();
        }
    }
}
