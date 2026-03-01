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
        public override string DisplayName => "Water";
        public override string SoundCategory => "water";
        public override float Hardness => 100f;
        public override int LightEmission => 0;
        public override int Opacity => 2;

        protected override bool ShouldDrawFace(Block neighbor)
        {
            // Не рисуем грани между двумя блоками воды
            if (neighbor is WaterBlock) return false;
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
            BlockType above = world.GetBlock(worldPos + Vector3.UnitY);
            bool isTopWater = (above != BlockType.WATER);

            // Вычисляем высоту для каждого из 4 углов (для плавных скатов)
            float h00 = isTopWater ? GetWaterHeightAtCorner(world, (int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z) : 1f;
            float h10 = isTopWater ? GetWaterHeightAtCorner(world, (int)worldPos.X + 1, (int)worldPos.Y, (int)worldPos.Z) : 1f;
            float h11 = isTopWater ? GetWaterHeightAtCorner(world, (int)worldPos.X + 1, (int)worldPos.Y, (int)worldPos.Z + 1) : 1f;
            float h01 = isTopWater ? GetWaterHeightAtCorner(world, (int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z + 1) : 1f;

            // Чтобы вода была чуть ниже полного блока
            if (isTopWater) { h00 *= 0.9f; h10 *= 0.9f; h11 *= 0.9f; h01 *= 0.9f; }

            int layer = GetTextureLayer(Faces.FRONT, 0);
            Vector3 tint = new Vector3(0.2f, 0.4f, 0.9f); // Цвет воды SC

            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);

            // FRONT
            if (ShouldDrawFace(BlocksManager.GetBlock(world.GetBlock(worldPos + Vector3.UnitZ))))
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, h11 - 0.5f, 0.5f), new Vector3(-0.5f, h01 - 0.5f, 0.5f));

            // BACK
            if (ShouldDrawFace(BlocksManager.GetBlock(world.GetBlock(worldPos - Vector3.UnitZ))))
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, h00 - 0.5f, -0.5f), new Vector3(0.5f, h10 - 0.5f, -0.5f));

            // LEFT
            if (ShouldDrawFace(BlocksManager.GetBlock(world.GetBlock(worldPos - Vector3.UnitX))))
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, h01 - 0.5f, 0.5f), new Vector3(-0.5f, h00 - 0.5f, -0.5f));

            // RIGHT
            if (ShouldDrawFace(BlocksManager.GetBlock(world.GetBlock(worldPos + Vector3.UnitX))))
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, h10 - 0.5f, -0.5f), new Vector3(0.5f, h11 - 0.5f, 0.5f));

            // TOP
            if (isTopWater)
            {
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(-0.5f, h01 - 0.5f, 0.5f), new Vector3(0.5f, h11 - 0.5f, 0.5f), new Vector3(0.5f, h10 - 0.5f, -0.5f), new Vector3(-0.5f, h00 - 0.5f, -0.5f));
            }

            // BOTTOM
            if (ShouldDrawFace(BlocksManager.GetBlock(world.GetBlock(worldPos - Vector3.UnitY))))
                AddFluidFace(verts, uvs, colors, lights, worldPos, layer, tint, sunL, blockL,
                    new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f));
        }

        private void AddFluidFace(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Vector3 wPos, int layer, Vector3 tint, int sunL, int blockL, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 v4)
        {
            verts.Add(v1 + wPos); verts.Add(v2 + wPos); verts.Add(v3 + wPos); verts.Add(v4 + wPos);
            // Хак для анимации в шейдере: передаем слой текстуры с сотыми долями!
            // Если слой 5, мы передадим 5.1 (0.1 указывает шейдеру, что это вода и её надо шевелить)
            float animLayer = layer + 0.1f;
            uvs.Add(new Vector3(0, 0, animLayer)); uvs.Add(new Vector3(1, 0, animLayer));
            uvs.Add(new Vector3(1, 1, animLayer)); uvs.Add(new Vector3(0, 1, animLayer));
            for (int i = 0; i < 4; i++) { colors.Add(tint); lights.Add(new Vector2(sunL, blockL)); }
        }
    }
}