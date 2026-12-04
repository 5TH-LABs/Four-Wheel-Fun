using System.Collections.Generic;
using UnityEngine;

namespace FWF.Core
{
    /// <summary>
    /// A fire (GDD 7.3): while lit it is safe within SafeRadius, and the player wakes beside the last one
    /// visited. The creature asks IsSafe before stepping somewhere.
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        static readonly List<Checkpoint> active = new List<Checkpoint>();

        [SerializeField, Min(0f)] private float safeRadius = 12f;
        [SerializeField] private bool lit = true;
        [Tooltip("Where the player wakes up, relative to the fire.")]
        [SerializeField] private Vector3 wakeOffset = new Vector3(0f, 1.1f, -2f);
        [Tooltip("Switched off while the fire is out: flames, light.")]
        [SerializeField] private GameObject[] litOnly = new GameObject[0];

        public float SafeRadius => safeRadius;
        public bool IsLit => lit;
        public Vector3 WakePosition => transform.TransformPoint(wakeOffset);

        public void SetLit(bool value)
        {
            lit = value;
            foreach (var item in litOnly)
                if (item != null) item.SetActive(value);
        }

        /// <summary>The lit fire whose safe circle holds this point, or null.</summary>
        public static Checkpoint LitAt(Vector3 point)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var fire = active[i];
                if (fire.lit && (fire.transform.position - point).sqrMagnitude <= fire.safeRadius * fire.safeRadius) return fire;
            }
            return null;
        }

        public static bool IsSafe(Vector3 point) => LitAt(point) != null;

        void OnEnable()
        {
            active.Add(this);
            SetLit(lit);
        }

        void OnDisable() => active.Remove(this);
    }
}
