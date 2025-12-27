using OpenTK.Mathematics;
using System;
using EarthBound.World.Blocks; // Важно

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
            result.Distance = maxDistance;

            Vector3 dir = direction.Normalized();
            Vector3 pos = origin;

            // Уменьшил шаг для точности (чтобы не проскакивать тонкие части ступенек)
            float step = 0.01f;

            for (float d = 0; d < maxDistance; d += step)
            {
                pos += dir * step;

                // Получаем координату центра ближайшего блока
                int bx = (int)MathF.Floor(pos.X + 0.5f);
                int by = (int)MathF.Floor(pos.Y + 0.5f);
                int bz = (int)MathF.Floor(pos.Z + 0.5f);

                BlockType type = world.GetBlock(new Vector3(bx, by, bz));

                if (type != BlockType.AIR)
                {
                    byte data = world.GetBlockData(new Vector3(bx, by, bz));
                    var boxes = EarthBound.World.Blocks.BlocksManager.GetBlock(type).GetBoundingBoxes(data);

                    if (boxes.Count == 0) continue;

                    Vector3 blockCenter = new Vector3(bx, by, bz);
                    Vector3 localPos = pos - blockCenter; // Позиция внутри блока (-0.5 до 0.5)

                    foreach (var box in boxes)
                    {
                        // Проверяем, попал ли луч в эту часть блока
                        if (localPos.X >= box.Min.X && localPos.X <= box.Max.X &&
                            localPos.Y >= box.Min.Y && localPos.Y <= box.Max.Y &&
                            localPos.Z >= box.Min.Z && localPos.Z <= box.Max.Z)
                        {
                            result.Hit = true;
                            result.BlockPos = new Vector3i(bx, by, bz);
                            result.Distance = d;

                            // Определяем нормаль (в какую сторону смотрит грань, в которую попали)
                            float dx1 = MathF.Abs(localPos.X - box.Min.X);
                            float dx2 = MathF.Abs(localPos.X - box.Max.X);
                            float dy1 = MathF.Abs(localPos.Y - box.Min.Y);
                            float dy2 = MathF.Abs(localPos.Y - box.Max.Y);
                            float dz1 = MathF.Abs(localPos.Z - box.Min.Z);
                            float dz2 = MathF.Abs(localPos.Z - box.Max.Z);

                            float minD = MathUtils.Min(dx1, dx2, dy1, dy2);
                            minD = Math.Min(minD, Math.Min(dz1, dz2));

                            if (MathF.Abs(minD - dx1) < 0.001f) result.FaceNormal = new Vector3i(-1, 0, 0);
                            else if (MathF.Abs(minD - dx2) < 0.001f) result.FaceNormal = new Vector3i(1, 0, 0);
                            else if (MathF.Abs(minD - dy1) < 0.001f) result.FaceNormal = new Vector3i(0, -1, 0);
                            else if (MathF.Abs(minD - dy2) < 0.001f) result.FaceNormal = new Vector3i(0, 1, 0);
                            else if (MathF.Abs(minD - dz1) < 0.001f) result.FaceNormal = new Vector3i(0, 0, -1);
                            else result.FaceNormal = new Vector3i(0, 0, 1);

                            return result;
                        }
                    }
                }
            }
            return result;
        }
    }
}