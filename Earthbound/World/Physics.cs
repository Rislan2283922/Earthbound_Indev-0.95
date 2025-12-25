using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public struct RaycastResult
    {
        public Vector3i BlockPos;
        public Vector3i FaceNormal;
        public bool Hit;
        public float Distance;
    }

    internal static class Physics
    {
        public static RaycastResult Raycast(Vector3 origin, Vector3 direction, float maxDistance, WorldClass world)
        {
            RaycastResult result = new RaycastResult();
            result.Hit = false;

            Vector3 dir = direction.Normalized();
            Vector3 pos = origin;

            float step = 0.05f; // Precision step

            for (float d = 0; d < maxDistance; d += step)
            {
                pos += dir * step;

                // FIX: Add 0.5f offset to align logic with centered block rendering
                int bx = (int)MathF.Floor(pos.X + 0.5f);
                int by = (int)MathF.Floor(pos.Y + 0.5f);
                int bz = (int)MathF.Floor(pos.Z + 0.5f);

                if (world.IsBlockSolid(bx, by, bz))
                {
                    result.Hit = true;
                    result.BlockPos = new Vector3i(bx, by, bz);

                    // Determine face normal relative to the block CENTER (bx, by, bz)
                    Vector3 local = pos - new Vector3(bx, by, bz);

                    Vector3 abs = new Vector3(
                        MathF.Abs(local.X),
                        MathF.Abs(local.Y),
                        MathF.Abs(local.Z)
                    );

                    if (abs.X > abs.Y && abs.X > abs.Z)
                        result.FaceNormal = new Vector3i(local.X > 0 ? 1 : -1, 0, 0);
                    else if (abs.Y > abs.X && abs.Y > abs.Z)
                        result.FaceNormal = new Vector3i(0, local.Y > 0 ? 1 : -1, 0);
                    else
                        result.FaceNormal = new Vector3i(0, 0, local.Z > 0 ? 1 : -1);

                    return result;
                }
            }

            return result;
        }
    }
}