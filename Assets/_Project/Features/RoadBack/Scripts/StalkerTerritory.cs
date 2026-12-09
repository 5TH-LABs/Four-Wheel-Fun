using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Pure spatial rules for the single Butcher:
    /// - Bounded Ravine and Station Yard patrol territories (no wandering across the whole map).
    /// - Explicit forbidden zones for crouch-only tunnels (Drainage Culvert, Fallen Tree gap)
    ///   and locked interior rooms (latched Radio Room, locked East Exit / Tower Annex).
    /// </summary>
    public static class StalkerTerritory
    {
        public readonly struct RectXZ
        {
            public readonly float MinX, MaxX, MinZ, MaxZ;

            public RectXZ(float minX, float maxX, float minZ, float maxZ)
            {
                MinX = minX;
                MaxX = maxX;
                MinZ = minZ;
                MaxZ = maxZ;
            }

            public bool Contains(Vector3 p) => p.x >= MinX && p.x <= MaxX && p.z >= MinZ && p.z <= MaxZ;

            public Vector3 Clamp(Vector3 p) => new Vector3(
                Mathf.Clamp(p.x, MinX, MaxX),
                p.y,
                Mathf.Clamp(p.z, MinZ, MaxZ));

            public Vector3 PushOutside(Vector3 p, float margin = 0.25f)
            {
                if (!Contains(p)) return p;
                float dLeft = p.x - MinX;
                float dRight = MaxX - p.x;
                float dBottom = p.z - MinZ;
                float dTop = MaxZ - p.z;
                float min = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBottom, dTop));
                if (min == dLeft) return new Vector3(MinX - margin, p.y, p.z);
                if (min == dRight) return new Vector3(MaxX + margin, p.y, p.z);
                if (min == dBottom) return new Vector3(p.x, p.y, MinZ - margin);
                return new Vector3(p.x, p.y, MaxZ + margin);
            }
        }

        // Active patrol territories
        public static readonly RectXZ RavineBounds = new RectXZ(78.5f, 113.2f, 56.0f, 78.5f);
        public static readonly RectXZ StationYardBounds = new RectXZ(122.0f, 144.3f, 56.5f, 80.5f);

        // Crouch-only low-clearance tunnels (padded by 1.2m on entrances so the 1.9m Butcher never clips halfway in)
        public static readonly RectXZ DrainageTubeZone = new RectXZ(58.0f, 67.2f, 67.7f, 70.9f);
        public static readonly RectXZ FallenTreeGapZone = new RectXZ(41.5f, 48.5f, 40.5f, 45.5f);

        // Locked room interiors
        public static readonly RectXZ RadioRoomInterior = new RectXZ(144.5f, 154.0f, 72.5f, 81.5f);
        public static readonly RectXZ TowerAnnexZone = new RectXZ(152.5f, 175.0f, 68.0f, 92.0f);

        public static RectXZ GetBounds(bool inYardMode) => inYardMode ? StationYardBounds : RavineBounds;

        public static bool IsInsideTerritory(Vector3 pos, bool inYardMode) => GetBounds(inYardMode).Contains(pos);

        public static bool IsInLowClearanceTunnel(Vector3 pos) =>
            DrainageTubeZone.Contains(pos) || FallenTreeGapZone.Contains(pos);

        public static bool IsInLockedRoom(Vector3 pos, bool radioRoomLatched, bool inYardMode)
        {
            if (TowerAnnexZone.Contains(pos)) return true;
            // Radio Room is strictly off-limits when latched OR whenever the Butcher isn't even in Yard Mode
            if ((radioRoomLatched || !inYardMode) && RadioRoomInterior.Contains(pos)) return true;
            return false;
        }

        public static bool IsForbidden(Vector3 pos, bool radioRoomLatched, bool inYardMode) =>
            IsInLowClearanceTunnel(pos) || IsInLockedRoom(pos, radioRoomLatched, inYardMode);

        /// <summary>Clamps any target cleanly into the Butcher's allowed territory and outside tunnels/locked rooms.</summary>
        public static Vector3 ClampToAllowedArea(Vector3 target, bool inYardMode, bool radioRoomLatched)
        {
            Vector3 clamped = GetBounds(inYardMode).Clamp(target);
            if (DrainageTubeZone.Contains(clamped)) clamped = DrainageTubeZone.PushOutside(clamped, 0.4f);
            if (FallenTreeGapZone.Contains(clamped)) clamped = FallenTreeGapZone.PushOutside(clamped, 0.4f);
            if ((radioRoomLatched || !inYardMode) && RadioRoomInterior.Contains(clamped))
            {
                // Always push out toward the west yard doorway, never through the east wall
                clamped.x = RadioRoomInterior.MinX - 0.35f;
            }
            if (TowerAnnexZone.Contains(clamped))
            {
                clamped.x = TowerAnnexZone.MinX - 0.35f;
            }
            return GetBounds(inYardMode).Clamp(clamped);
        }
    }
}
