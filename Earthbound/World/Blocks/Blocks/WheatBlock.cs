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
            return new List<AABB> { new AABB(new Vector3(-0.3f, -0.5f, -0.3f), new Vector3(0.3f, 0.2f, 0.3f)) };
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            byte data = chunk.GetBlockData(localPos.X, localPos.Y, localPos.Z);

            int growth = data & 0x07;
            int health = (data >> 3) & 0x03;

            int baseLayer = GetTextureLayer(Faces.FRONT, 0);

            // ФИКС ПЕРЕВЕРНУТОГО АТЛАСА:
            // Т.к. изображение переворачивается при загрузке, кадры идут снизу вверх.
            // Верхний кадр в PNG (health 0, growth 0) имеет самый ВЫСОКИЙ индекс слоя.
            int animLayer = baseLayer + 31 - (health * 8 + growth);

            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            Vector2 lightVec = new Vector2(sunL, blockL);
            Vector3 center = worldPos;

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
    }
}