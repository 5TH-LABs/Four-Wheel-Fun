using UnityEngine;

namespace FWF.Core
{
    /// <summary>A sound that creatures within Radius metres of Position can hear.</summary>
    public readonly struct NoiseEvent
    {
        public Vector3 Position { get; }
        public float Radius { get; }

        public NoiseEvent(Vector3 position, float radius)
        {
            Position = position;
            Radius = radius;
        }
    }
}
