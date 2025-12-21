using OpenTK.Mathematics;
using System;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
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
        public static RaycastResult Raycast(Vector3 origin, Vector3 direction, float reach, WorldClass world)
        {
            // Небольшой сдвиг, чтобы не начинать внутри грани
            Vector3 start = origin;

            Vector3i mapPos = new Vector3i((int)MathF.Floor(start.X), (int)MathF.Floor(start.Y), (int)MathF.Floor(start.Z));

            Vector3 deltaDist = new Vector3(
                MathF.Abs(1.0f / direction.X),
                MathF.Abs(1.0f / direction.Y),
                MathF.Abs(1.0f / direction.Z)
            );

            Vector3i step = new Vector3i(
                direction.X < 0 ? -1 : 1,
                direction.Y < 0 ? -1 : 1,
                direction.Z < 0 ? -1 : 1
            );

            Vector3 sideDist = new Vector3(
                (direction.X < 0) ? (start.X - mapPos.X) * deltaDist.X : (mapPos.X + 1.0f - start.X) * deltaDist.X,
                (direction.Y < 0) ? (start.Y - mapPos.Y) * deltaDist.Y : (mapPos.Y + 1.0f - start.Y) * deltaDist.Y,
                (direction.Z < 0) ? (start.Z - mapPos.Z) * deltaDist.Z : (mapPos.Z + 1.0f - start.Z) * deltaDist.Z
            );

            RaycastResult result = new RaycastResult();
            result.Hit = false;
            float dist = 0.0f;

            int side = 0;

            // Максимальное количество шагов = reach * (примерно 2)
            int maxSteps = (int)(reach * 3);

            for (int i = 0; i < maxSteps; i++)
            {
                if (sideDist.X < sideDist.Y)
                {
                    if (sideDist.X < sideDist.Z)
                    {
                        dist = sideDist.X;
                        sideDist.X += deltaDist.X;
                        mapPos.X += step.X;
                        side = 0;
                    }
                    else
                    {
                        dist = sideDist.Z;
                        sideDist.Z += deltaDist.Z;
                        mapPos.Z += step.Z;
                        side = 2;
                    }
                }
                else
                {
                    if (sideDist.Y < sideDist.Z)
                    {
                        dist = sideDist.Y;
                        sideDist.Y += deltaDist.Y;
                        mapPos.Y += step.Y;
                        side = 1;
                    }
                    else
                    {
                        dist = sideDist.Z;
                        sideDist.Z += deltaDist.Z;
                        mapPos.Z += step.Z;
                        side = 2;
                    }
                }

                if (dist > reach) break;

                if (world.IsBlockSolid(mapPos.X, mapPos.Y, mapPos.Z))
                {
                    result.Hit = true;
                    result.BlockPos = mapPos;
                    result.Distance = dist;

                    if (side == 0) result.FaceNormal = new Vector3i(-step.X, 0, 0);
                    else if (side == 1) result.FaceNormal = new Vector3i(0, -step.Y, 0);
                    else result.FaceNormal = new Vector3i(0, 0, -step.Z);

                    return result;
                }
            }

            return result;
        }
    }
}