using UnityEngine;

namespace FWF.Island.EditorTools
{
    /// <summary>Ground height of the island at any point, in metres. Same settings, same island.</summary>
    public static class IslandHeight
    {
        public static float At(float x, float z, IslandTerrainSettings s)
        {
            var point = new Vector2(x, z);
            float height = Noise(x, z, s);

            // Level the zones, fires and paths.
            float level = 0f;
            foreach (var pad in s.pads) level = Mathf.Max(level, Weight(Vector2.Distance(point, pad.centre), pad.radius, s.blend));
            foreach (var end in s.pathEnds) level = Mathf.Max(level, Weight(DistanceToPath(point, end), s.pathHalfWidth, s.blend));
            height *= 1f - level;

            // The hub hill: flat top, even sides, and level ground around its foot.
            float fromCentre = point.magnitude;
            float hill = s.hillHeight * Mathf.InverseLerp(s.hillBaseRadius, s.hillTopRadius, fromCentre);
            height = Mathf.Lerp(height, hill, Weight(fromCentre, s.hillBaseRadius, s.blend));

            // Sink into the sea around the edge.
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float wander = (Mathf.PerlinNoise(x / 17f + 300f, z / 17f + 300f) - 0.5f) * 2f * s.coastWander;
            float coast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.coastStart, s.coastEnd, edge + wander));
            return Mathf.Lerp(height, s.seaBed, coast);
        }

        /// <summary>Several layers of Perlin noise: big shapes first, then smaller bumps.</summary>
        static float Noise(float x, float z, IslandTerrainSettings s)
        {
            var random = new System.Random(s.seed);
            float sum = 0f, total = 0f, amplitude = 1f, frequency = 1f / s.noiseScale;
            for (int i = 0; i < s.octaves; i++)
            {
                float offsetX = random.Next(1000, 9000) + 0.37f, offsetZ = random.Next(1000, 9000) + 0.61f;
                sum += Mathf.PerlinNoise(x * frequency + offsetX, z * frequency + offsetZ) * amplitude;
                total += amplitude;
                amplitude *= 0.4f;
                frequency *= 2f;
            }
            float signed = Mathf.Clamp((sum / total - 0.5f) * s.contrast, -1f, 1f);
            return signed > 0f ? signed * s.highest : -signed * s.lowest;
        }

        /// <summary>1 inside the radius, easing to 0 over the blend distance.</summary>
        static float Weight(float distance, float radius, float blend) =>
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, radius + blend, distance));

        static float DistanceToPath(Vector2 point, Vector2 end)
        {
            float along = Mathf.Clamp01(Vector2.Dot(point, end) / end.sqrMagnitude);
            return Vector2.Distance(point, end * along);
        }
    }
}
