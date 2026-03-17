using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class WheatBlock : Block
    {
        public const int Index = 90;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => "Wheat Crop";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.0f;
        public override int LightEmission => 0;
        public override bool IsFlammable => true;
        public override bool IsPlant => true;

        public override List<AABB> GetBoundingBoxes(byte data)
        {
            // Ограничиваем визуальную стадию роста до 4
            int growth = data & 0x07;
            int visualGrowth = Math.Min(growth, 4);

            // Хитбокс плавно растет вместе с 5 стадиями пшеницы
            float height = -0.5f + 0.1f + (visualGrowth / 4.0f) * 0.7f;
            return new List<AABB> { new AABB(new Vector3(-0.3f, -0.5f, -0.3f), new Vector3(0.3f, height, 0.3f)) };
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            byte data = chunk.GetBlockData(localPos.X, localPos.Y, localPos.Z);

            int growth = data & 0x07;           // От 0 до 7 (по логике игры)
            int health = (data >> 3) & 0x03;    // От 0 до 3 (0 - зеленая, 3 - сухая)

            // У нас 5 стадий роста в текстуре (0, 1, 2, 3, 4)
            int visualGrowth = Math.Min(growth, 4);

            int baseLayer = GetTextureLayer(Faces.FRONT, 0);

            // ФИКС АТЛАСА НА 20 КАДРОВ:
            // 4 стадии засыхания * 5 стадий роста. Считаем индекс кадра от 0 до 19.
            int frameIndex = (health * 5) + visualGrowth;

            // OpenTK грузит картинку снизу вверх, поэтому 0-й кадр (самый верхний) будет лежать на слое 19.
            int animLayer = baseLayer + (19 - frameIndex);

            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            Vector2 lightVec = new Vector2(sunL, blockL);

            float drop = 0f;
            BlockType below = world.GetBlock(new Vector3(worldPos.X, worldPos.Y - 1, worldPos.Z));
            if (below == BlockType.FARMLAND)
            {
                byte belowData = world.GetBlockData(new Vector3(worldPos.X, worldPos.Y - 1, worldPos.Z));
                drop = (belowData < 5) ? (belowData * 0.0625f) : 0.25f;
            }

            Vector3 center = worldPos - new Vector3(0, drop, 0);

            float yBot = -0.5f - 0.125f;
            float yTop = 0.5f - 0.125f;
            float off = 0.25f;

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, yBot, -0.5f), center + new Vector3(-off, yBot, 0.5f),
                center + new Vector3(-off, yTop, 0.5f), center + new Vector3(-off, yTop, -0.5f),
                animLayer, Vector3.One, lightVec);

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(off, yBot, -0.5f), center + new Vector3(off, yBot, 0.5f),
                center + new Vector3(off, yTop, 0.5f), center + new Vector3(off, yTop, -0.5f),
                animLayer, Vector3.One, lightVec);

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-0.5f, yBot, -off), center + new Vector3(0.5f, yBot, -off),
                center + new Vector3(0.5f, yTop, -off), center + new Vector3(-0.5f, yTop, -off),
                animLayer, Vector3.One, lightVec);

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-0.5f, yBot, off), center + new Vector3(0.5f, yBot, off),
                center + new Vector3(0.5f, yTop, off), center + new Vector3(-0.5f, yTop, off),
                animLayer, Vector3.One, lightVec);
        }

        private void AddQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, List<Vector2> l, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer, Vector3 col, Vector2 light)
        {
            // Front
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            uv.Add(new Vector3(0, 0, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }

            // Back
            v.Add(p4); v.Add(p3); v.Add(p2); v.Add(p1);
            uv.Add(new Vector3(0, 1, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(0, 0, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }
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