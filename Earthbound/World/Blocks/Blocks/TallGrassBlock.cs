using OpenTK.Mathematics;
using System.Collections.Generic;
using System;

namespace EarthBound.World.Blocks
{
    public class TallGrassBlock : Block
    {
        public const int Index = 53;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => "Tall Grass";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.0f;
        public override int LightEmission => 0;
        public override bool IsFlammable => true;
        public override bool IsPlant => true;

        public override List<AABB> GetBoundingBoxes(byte data)
        {
            return new List<AABB> { new AABB(new Vector3(-0.4f, -0.5f, -0.4f), new Vector3(0.4f, 0.5f, 0.4f)) };
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            Vector2 lightVec = new Vector2(sunL, blockL);

            // --- МАГИЯ ДЕТЕРМИНИЗМА ---
            // Вычисляем хэш на основе мировых X и Z. Он всегда одинаковый для этой точки.
            int wx = (int)MathF.Floor(worldPos.X);
            int wz = (int)MathF.Floor(worldPos.Z);
            int hash = (wx * 73856093) ^ (wz * 19349663);
            int variation = Math.Abs(hash) % 8; // У нас 8 текстур для низа

            int layer = TextureData.TallGrassBottomLayers[variation];

            // Берем цвет биома для тонирования (трава будет красиво сливаться с лесом/пустыней)
            Vector3 biomeTint = world.GetBiomeColor(worldPos.X, worldPos.Z);

            Vector3 center = worldPos;
            float off = 0.4f; // Чуть шире чем стандартный цветок

            // Оптимизированный рендер крестом (как у цветов, без лишних полигонов куба)
            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, -off), center + new Vector3(off, -0.5f, off),
                center + new Vector3(off, 0.5f, off), center + new Vector3(-off, 0.5f, -off),
                layer, biomeTint, lightVec);

            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, off), center + new Vector3(off, -0.5f, -off),
                center + new Vector3(off, 0.5f, -off), center + new Vector3(-off, 0.5f, off),
                layer, biomeTint, lightVec);
        }

        private void AddQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, List<Vector2> l, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer, Vector3 col, Vector2 light)
        {
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            uv.Add(new Vector3(0, 0, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }

            v.Add(p4); v.Add(p3); v.Add(p2); v.Add(p1);
            uv.Add(new Vector3(0, 1, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(0, 0, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }
        }
    }
}