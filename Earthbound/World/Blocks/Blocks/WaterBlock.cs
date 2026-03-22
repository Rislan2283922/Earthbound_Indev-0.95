using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class WaterBlock : Block
    {
        public const int Index = 12;

        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsPlant => false;
        public override string DisplayName => "Water";
        public override string SoundCategory => "water";
        public override float Hardness => 100f;
        public override int LightEmission => 0;
        public override int Opacity => 2;

        protected override bool ShouldDrawFace(Block neighbor)
        {
            if (neighbor is WaterBlock) return false;
            if (neighbor is IceBlock) return false; // не рисуем грань рядом со льдом
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }

        // Получаем высоту воды в конкретном углу, проверяя соседей
        private float GetWaterHeightAtCorner(WorldClass world, int x, int y, int z)
        {
            int waterCount = 0;
            float totalHeight = 0;

            for (int dx = 0; dx <= 1; dx++)
            {
                for (int dz = 0; dz <= 1; dz++)
                {
                    int wx = x - 1 + dx;
                    int wz = z - 1 + dz;

                    BlockType type = world.GetBlock(new Vector3(wx, y, wz));
                    BlockType typeAbove = world.GetBlock(new Vector3(wx, y + 1, wz));

                    if (typeAbove == BlockType.WATER) return 1.0f; // Сверху вода = полный блок

                    if (type == BlockType.WATER)
                    {
                        byte data = world.GetBlockData(new Vector3(wx, y, wz));
                        data = data == 0 ? (byte)8 : data;
                        totalHeight += (data / 8.0f);
                        waterCount++;
                    }
                    else if (BlocksManager.GetBlock(type).IsSolid)
                    {
                        // ФИКС ЩЕЛЕЙ: Если это стена, считаем, что вода у стены имеет максимальную высоту источника рядом
                        totalHeight += 1.0f;
                        waterCount++;
                    }
                }
            }

            if (waterCount == 0) return 0.1f;
            return totalHeight / waterCount;
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            BlockType myType = (BlockType)Index;

            // Вычисляем плавную высоту для 4-х углов блока
            float h00 = GetCornerHeight(world, worldPos, -1, -1, myType); // Лево-Зад (-X, -Z)
            float h10 = GetCornerHeight(world, worldPos, 1, -1, myType); // Право-Зад (+X, -Z)
            float h11 = GetCornerHeight(world, worldPos, 1, 1, myType); // Право-Перед (+X, +Z)
            float h01 = GetCornerHeight(world, worldPos, -1, 1, myType); // Лево-Перед (-X, +Z)

            CheckFluidFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world, h01, h11);
            CheckFluidFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world, h10, h00);
            CheckFluidFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world, h00, h01);
            CheckFluidFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world, h11, h10);

            // Для верха и низа передаем все 4 угла
            CheckFluidFaceTopBot(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world, h00, h10, h11, h01);
            CheckFluidFaceTopBot(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world, h00, h10, h11, h01);
        }

        // Вспомогательный метод для получения высоты угла
        private float GetCornerHeight(WorldClass world, Vector3 worldPos, int dx, int dz, BlockType myType)
        {
            int x = (int)MathF.Floor(worldPos.X);
            int y = (int)MathF.Floor(worldPos.Y);
            int z = (int)MathF.Floor(worldPos.Z);

            float h1 = GetFluidHeight(world, x, y, z, myType);
            float h2 = GetFluidHeight(world, x + dx, y, z, myType);
            float h3 = GetFluidHeight(world, x, y, z + dz, myType);
            float h4 = GetFluidHeight(world, x + dx, y, z + dz, myType);

            if (h1 >= 1.0f || h2 >= 1.0f || h3 >= 1.0f || h4 >= 1.0f) return 1.0f;

            float sum = 0; int count = 0;
            if (h1 >= 0) { sum += h1; count++; }
            if (h2 >= 0) { sum += h2; count++; }
            if (h3 >= 0) { sum += h3; count++; }
            if (h4 >= 0) { sum += h4; count++; }

            if (count == 0) return 0.8f;
            return sum / count;
        }

        // Вспомогательный метод для получения уровня воды блока
        private float GetFluidHeight(WorldClass world, int x, int y, int z, BlockType myType)
        {
            BlockType type = world.GetBlock(new Vector3(x, y, z));
            if (type == myType)
            {
                if (world.GetBlock(new Vector3(x, y + 1, z)) == myType) return 1.0f; // Liquid above
                byte data = world.GetBlockData(new Vector3(x, y, z));

                byte level = data;
                if (data == 8 || data == 0) level = 8;
                else if (data > 8) level = (byte)(data - 8);

                if (level == 8) return 0.85f;
                return (level / 8.0f) * 0.8f;
            }
            return -1.0f;
        }

        private int GetWaterDepth(WorldClass world, Vector3 worldPos)
        {
            int x = (int)MathF.Floor(worldPos.X);
            int y = (int)MathF.Floor(worldPos.Y);
            int z = (int)MathF.Floor(worldPos.Z);
            int depth = 0;
            for (int i = 1; i <= 8; i++)
            {
                if (world.GetBlock(new Vector3(x, y + i, z)) == BlockType.WATER)
                    depth++;
                else
                    break;
            }
            return depth;
        }

        private Vector3 GetWaterTint(WorldClass world, Vector3 worldPos)
        {
            float t = Math.Clamp(GetWaterDepth(world, worldPos) / 6.0f, 0.0f, 1.0f);
            return new Vector3(
                MathHelper.Lerp(0.35f, 0.05f, t),
                MathHelper.Lerp(0.60f, 0.15f, t),
                MathHelper.Lerp(0.95f, 0.55f, t)
            );
        }

        private void CheckFluidFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i off, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float hLeft, float hRight)
        {
            BlockType nt = world.GetBlock(worldPos + new Vector3(off.X, off.Y, off.Z));
            if (nt != (BlockType)Index && (BlocksManager.GetBlock(nt).IsTransparent || !BlocksManager.GetBlock(nt).IsSolid))
            {
                var raw = FaceDataRaw.rawVertexData[face];
                int layer = GetTextureLayer(face, 0);
                float animLayer = layer + 0.1f; // <-- ФЛАГ ДЛЯ ШЕЙДЕРА!

                Vector3 tint = (Index == 12) ? GetWaterTint(world, worldPos) : Vector3.One;
                Vector3 nw = worldPos + new Vector3(off.X, off.Y, off.Z);
                Vector2 light = new Vector2(world.GetSunLight((int)nw.X, (int)nw.Y, (int)nw.Z), LightEmission > 0 ? 15 : world.GetBlockLight((int)nw.X, (int)nw.Y, (int)nw.Z));

                verts.Add(new Vector3(raw[0].X, raw[0].Y, raw[0].Z) + worldPos);
                verts.Add(new Vector3(raw[1].X, raw[1].Y, raw[1].Z) + worldPos);
                verts.Add(new Vector3(raw[2].X, -0.5f + hRight, raw[2].Z) + worldPos);
                verts.Add(new Vector3(raw[3].X, -0.5f + hLeft, raw[3].Z) + worldPos);

                uvs.Add(new Vector3(0, 0, animLayer)); uvs.Add(new Vector3(1, 0, animLayer));
                uvs.Add(new Vector3(1, 1, animLayer)); uvs.Add(new Vector3(0, 1, animLayer));
                for (int i = 0; i < 4; i++) { colors.Add(tint); lights.Add(light); }
            }
        }

        private void CheckFluidFaceTopBot(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i off, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float h00, float h10, float h11, float h01)
        {
            BlockType nt = world.GetBlock(worldPos + new Vector3(off.X, off.Y, off.Z));
            if (nt != (BlockType)Index && (BlocksManager.GetBlock(nt).IsTransparent || !BlocksManager.GetBlock(nt).IsSolid))
            {
                var raw = FaceDataRaw.rawVertexData[face];
                int layer = GetTextureLayer(face, 0);
                float animLayer = layer + 0.1f; // <-- ФЛАГ ДЛЯ ШЕЙДЕРА!

                Vector3 tint = (Index == 12) ? GetWaterTint(world, worldPos) : Vector3.One;
                Vector3 nw = worldPos + new Vector3(off.X, off.Y, off.Z);
                Vector2 light = new Vector2(world.GetSunLight((int)nw.X, (int)nw.Y, (int)nw.Z), LightEmission > 0 ? 15 : world.GetBlockLight((int)nw.X, (int)nw.Y, (int)nw.Z));

                if (face == Faces.TOP)
                {
                    verts.Add(new Vector3(raw[0].X, -0.5f + h01, raw[0].Z) + worldPos);
                    verts.Add(new Vector3(raw[1].X, -0.5f + h11, raw[1].Z) + worldPos);
                    verts.Add(new Vector3(raw[2].X, -0.5f + h10, raw[2].Z) + worldPos);
                    verts.Add(new Vector3(raw[3].X, -0.5f + h00, raw[3].Z) + worldPos);
                }
                else
                {
                    foreach (var v in raw) verts.Add(v + worldPos);
                }

                // Фикс привязки текстуры, чтобы она текла красиво
                if (face == Faces.TOP || face == Faces.BOTTOM)
                {
                    uvs.Add(new Vector3(worldPos.X, worldPos.Z + 1, animLayer));
                    uvs.Add(new Vector3(worldPos.X + 1, worldPos.Z + 1, animLayer));
                    uvs.Add(new Vector3(worldPos.X + 1, worldPos.Z, animLayer));
                    uvs.Add(new Vector3(worldPos.X, worldPos.Z, animLayer));
                }
                else
                {
                    uvs.Add(new Vector3(0, 0, animLayer)); uvs.Add(new Vector3(1, 0, animLayer));
                    uvs.Add(new Vector3(1, 1, animLayer)); uvs.Add(new Vector3(0, 1, animLayer));
                }

                for (int i = 0; i < 4; i++) { colors.Add(tint); lights.Add(light); }
            }
        }
                public override void GenerateItemVertices(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            AddItemFaceTech(Faces.TOP, verts, uvs, colors);
            AddItemFaceTech(Faces.BOTTOM, verts, uvs, colors);
            AddItemFaceTech(Faces.FRONT, verts, uvs, colors);
            AddItemFaceTech(Faces.BACK, verts, uvs, colors);
            AddItemFaceTech(Faces.LEFT, verts, uvs, colors);
            AddItemFaceTech(Faces.RIGHT, verts, uvs, colors);
        }

        private void AddItemFaceTech(Faces face, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            var rawVertices = FaceDataRaw.rawVertexData[face];
            int layer = TextureData.TechLayer;
            Vector3 color = Vector3.One;
            if (face == Faces.BOTTOM) color *= 0.5f;
            else if (face != Faces.TOP) color *= 0.8f;

            foreach (var v in rawVertices) verts.Add(v);
            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) colors.Add(color);
        }
    }
}