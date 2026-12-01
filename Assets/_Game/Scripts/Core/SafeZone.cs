using UnityEngine;

namespace Survival2D.Core
{
    /// <summary>
    /// Defines the central medieval courtyard safe zone where monsters cannot spawn, enter, or aggro.
    /// CentralPlazaFloor is 20x20 (-10..+10) with courtyard walls at +-10.2m.
    /// </summary>
    public static class SafeZone
    {
        public const float PlazaHalfExtent = 10.4f;
        public const float MapPatrolHalfBounds = 24.5f;

        /// <summary>
        /// Returns true if the horizontal (X, Z) position is inside the central plaza safe square.
        /// </summary>
        public static bool IsInsideSafePlaza(Vector3 worldPos, float extraMargin = 0f)
        {
            float limit = PlazaHalfExtent + extraMargin;
            return Mathf.Abs(worldPos.x) <= limit && Mathf.Abs(worldPos.z) <= limit;
        }

        /// <summary>
        /// Pushes a position outside the central plaza safe square along the nearest edge.
        /// </summary>
        public static Vector3 ClampOutsideSafePlaza(Vector3 worldPos, float outerBuffer = 0.75f)
        {
            float limit = PlazaHalfExtent + outerBuffer;
            if (Mathf.Abs(worldPos.x) > limit || Mathf.Abs(worldPos.z) > limit)
            {
                return worldPos;
            }

            float dx = limit - Mathf.Abs(worldPos.x);
            float dz = limit - Mathf.Abs(worldPos.z);

            if (dx < dz)
            {
                worldPos.x = (worldPos.x >= 0f ? 1f : -1f) * limit;
            }
            else
            {
                worldPos.z = (worldPos.z >= 0f ? 1f : -1f) * limit;
            }

            return worldPos;
        }

        /// <summary>
        /// Returns the outward horizontal normal from the safe plaza square at the given position.
        /// </summary>
        public static Vector3 GetOutwardNormal(Vector3 worldPos)
        {
            if (Mathf.Abs(worldPos.x) >= Mathf.Abs(worldPos.z))
            {
                return new Vector3(worldPos.x >= 0f ? 1f : -1f, 0f, 0f);
            }
            return new Vector3(0f, 0f, worldPos.z >= 0f ? 1f : -1f);
        }
    }
}
