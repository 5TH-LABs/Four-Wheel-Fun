using System;
using UnityEngine;

namespace FWF.Island.EditorTools
{
    /// <summary>
    /// Numbers for the generated island relief (GDD 8). Used in the editor only: the result is baked into
    /// a TerrainData asset, so changing a value does nothing until the terrain is regenerated.
    /// </summary>
    [CreateAssetMenu(menuName = "FWF/Island Terrain Settings")]
    public class IslandTerrainSettings : ScriptableObject
    {
        /// <summary>A circle kept level, for a zone or a fire.</summary>
        [Serializable]
        public struct Pad
        {
            public Vector2 centre;
            public float radius;

            public Pad(float x, float z, float radius)
            {
                centre = new Vector2(x, z);
                this.radius = radius;
            }
        }

        [Header("Noise")]
        public int seed = 7;
        [Tooltip("Metres between the large highs and lows.")]
        public float noiseScale = 48f;
        [Range(1, 5)] public int octaves = 3;
        [Tooltip("How strongly the noise is pushed towards the highest and lowest values.")]
        public float contrast = 3f;
        public float highest = 9f;
        public float lowest = -2.5f;

        [Header("Level ground (height 0)")]
        public Pad[] pads =
        {
            new Pad(0f, -105f, 24f),  // crash beach
            new Pad(-105f, 0f, 20f),  // relay ruins
            new Pad(105f, 0f, 28f),   // wreck cove
            new Pad(0f, 105f, 28f),   // drowned jungle
            new Pad(8f, -98f, 8f),    // fires
            new Pad(-72f, 6f, 8f),
            new Pad(72f, -6f, 8f),
            new Pad(7f, 72f, 8f)
        };
        [Tooltip("Ends of the level paths that start at the tower hill.")]
        public Vector2[] pathEnds = { new Vector2(0f, -105f), new Vector2(-105f, 0f), new Vector2(105f, 0f), new Vector2(0f, 105f) };
        public float pathHalfWidth = 5f;
        [Tooltip("Metres over which level ground eases into the noise.")]
        public float blend = 16f;

        [Header("Tower hill")]
        public float hillHeight = 8f;
        public float hillTopRadius = 20f;
        public float hillBaseRadius = 46f;

        [Header("Coast (square, measured from the island centre)")]
        public float coastStart = 123f;
        public float coastEnd = 142f;
        [Tooltip("How far the shoreline wanders, in metres.")]
        public float coastWander = 3f;
        public float seaBed = -6f;
        public float seaLevel = -3f;
    }
}
