using System.Collections.Generic;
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
        public const float CityGateHalfExtent = 29.4f;
        public const float OuterWildernessHalfBounds = 47.0f;
        public const float MapPatrolHalfBounds = 47.0f;

        /// <summary>
        /// Returns true if the horizontal (X, Z) position is inside the central plaza safe square.
        /// </summary>
        public static bool IsInsideSafePlaza(Vector3 worldPos, float extraMargin = 0f)
        {
            float limit = PlazaHalfExtent + extraMargin;
            if (Mathf.Abs(worldPos.x) <= limit && Mathf.Abs(worldPos.z) <= limit)
                return true;

            return Survival2D.World.WorldZoneRegistry.IsPositionInExtraSafeZone(worldPos, extraMargin);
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
        /// Returns true if the straight line segment from A to B passes through the safe plaza square.
        /// </summary>
        public static bool SegmentIntersectsSafePlaza(Vector3 a, Vector3 b, float extraMargin = 0.8f)
        {
            const int samples = 8;
            for (int i = 1; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (IsInsideSafePlaza(p, extraMargin)) return true;
            }
            return false;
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

        /// <summary>
        /// Returns true if the horizontal (X, Z) position is inside the city perimeter walls and gates.
        /// </summary>
        public static bool IsInsideCityWalls(Vector3 worldPos, float extraMargin = 0f)
        {
            float limit = CityGateHalfExtent + extraMargin;
            return Mathf.Abs(worldPos.x) <= limit && Mathf.Abs(worldPos.z) <= limit;
        }

        /// <summary>
        /// Pushes a position outside the city perimeter walls and gates along the nearest edge.
        /// </summary>
        public static Vector3 ClampOutsideCityWalls(Vector3 worldPos, float outerBuffer = 0.85f)
        {
            float limit = CityGateHalfExtent + outerBuffer;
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
        /// Returns true if the straight line segment from A to B passes inside the city perimeter walls/gates.
        /// </summary>
        public static bool SegmentIntersectsCityWalls(Vector3 a, Vector3 b, float extraMargin = 0.8f)
        {
            const int samples = 10;
            for (int i = 1; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (IsInsideCityWalls(p, extraMargin)) return true;
            }
            return false;
        }

        /// <summary>
        /// Returns true when the position is inside the moat water ring (28.8..34.8m) and not on one of the 4 bridges.
        /// </summary>
        public static bool IsInMoatWater(Vector3 worldPos)
        {
            float ax = Mathf.Abs(worldPos.x);
            float az = Mathf.Abs(worldPos.z);
            const float inner = 28.8f;
            const float outer = 34.8f;
            const float bridgeHalfWidth = 2.65f;

            bool inNSStrip = az >= inner && az <= outer && ax <= outer && ax > bridgeHalfWidth;
            bool inEWStrip = ax >= inner && ax <= outer && az <= outer && az > bridgeHalfWidth;
            return inNSStrip || inEWStrip;
        }

        private static readonly List<Collider> BridgeSurfaceColliders = new List<Collider>();

        public static void RegisterBridgeSurface(Collider col)
        {
            if (col == null) return;
            BridgeSurfaceColliders.RemoveAll(c => c == null);
            if (!BridgeSurfaceColliders.Contains(col))
            {
                BridgeSurfaceColliders.Add(col);
            }
        }

        public static int BridgeSurfaceCount => BridgeSurfaceColliders.Count;

        public static void IgnoreBridgeSurfaceCollisions(Collider actorCollider)
        {
            if (actorCollider == null) return;
            for (int i = BridgeSurfaceColliders.Count - 1; i >= 0; i--)
            {
                Collider bc = BridgeSurfaceColliders[i];
                if (bc == null)
                {
                    BridgeSurfaceColliders.RemoveAt(i);
                    continue;
                }
                Physics.IgnoreCollision(actorCollider, bc, true);
            }
        }

        public static bool TrySampleBridgeHeight(Vector3 worldPos, out float surfaceY)
        {
            Ray ray = new Ray(new Vector3(worldPos.x, 4.5f, worldPos.z), Vector3.down);
            bool found = false;
            float bestY = 0f;

            for (int i = BridgeSurfaceColliders.Count - 1; i >= 0; i--)
            {
                Collider bc = BridgeSurfaceColliders[i];
                if (bc == null)
                {
                    BridgeSurfaceColliders.RemoveAt(i);
                    continue;
                }
                if (bc.Raycast(ray, out RaycastHit hit, 7.0f))
                {
                    if (hit.point.y >= -0.2f && hit.point.y <= 3.8f && (!found || hit.point.y > bestY))
                    {
                        bestY = hit.point.y;
                        found = true;
                    }
                }
            }

            surfaceY = bestY;
            return found;
        }
    }
}
