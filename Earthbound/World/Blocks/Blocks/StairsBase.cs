using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    // Базовый класс для всех ступенек
    public abstract class StairsBlock : Block
    {
        public override bool IsTransparent => true; // Чтобы видеть грани соседей
        public override bool IsSolid => true;

        // Кастомная генерация меша (L-форма)
        // Для простоты здесь рисуем ступеньку, направленную всегда на СЕВЕР (пока без вращения)
        // Геометрия: Нижняя плита (полный блок по X/Z, половина по Y) + Верхняя половина (полный X, половина Y, половина Z)
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            // 1. Нижняя плита (Bottom Slab) - Y от -0.5 до 0.0
            // Рисуем 6 граней, но верхнюю грань рисуем внутри "L"
            
            // Нижняя часть
            AddBox(verts, uvs, colors, lights, chunk, localPos, worldPos, world, 
                   new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.0f, 0.5f));

            // 2. Верхняя ступенька (Top Step) - Y от 0.0 до 0.5, Z от 0.0 до 0.5 (задняя часть)
            AddBox(verts, uvs, colors, lights, chunk, localPos, worldPos, world,
                   new Vector3(-0.5f, 0.0f, 0.0f), new Vector3(0.5f, 0.5f, 0.5f));
        }

        // Хелпер для рисования коробки
        private void AddBox(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
                            Chunk chunk, Vector3i localPos, Vector3 worldPos, WorldClass world, 
                            Vector3 min, Vector3 max)
        {
            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            Vector2 lightVec = new Vector2(sunL, blockL);

            // Front
            AddQuad(verts, uvs, colors, lights, Faces.FRONT, worldPos, min, max, lightVec, 
                new Vector3(min.X, min.Y, max.Z), new Vector3(max.X, min.Y, max.Z), 
                new Vector3(max.X, max.Y, max.Z), new Vector3(min.X, max.Y, max.Z));
            
            // Back
            AddQuad(verts, uvs, colors, lights, Faces.BACK, worldPos, min, max, lightVec,
                new Vector3(max.X, min.Y, min.Z), new Vector3(min.X, min.Y, min.Z), 
                new Vector3(min.X, max.Y, min.Z), new Vector3(max.X, max.Y, min.Z));

            // Left
            AddQuad(verts, uvs, colors, lights, Faces.LEFT, worldPos, min, max, lightVec,
                new Vector3(min.X, min.Y, min.Z), new Vector3(min.X, min.Y, max.Z), 
                new Vector3(min.X, max.Y, max.Z), new Vector3(min.X, max.Y, min.Z));

            // Right
            AddQuad(verts, uvs, colors, lights, Faces.RIGHT, worldPos, min, max, lightVec,
                new Vector3(max.X, min.Y, max.Z), new Vector3(max.X, min.Y, min.Z), 
                new Vector3(max.X, max.Y, min.Z), new Vector3(max.X, max.Y, max.Z));

            // Top
            AddQuad(verts, uvs, colors, lights, Faces.TOP, worldPos, min, max, lightVec,
                new Vector3(min.X, max.Y, max.Z), new Vector3(max.X, max.Y, max.Z), 
                new Vector3(max.X, max.Y, min.Z), new Vector3(min.X, max.Y, min.Z));

            // Bottom
            AddQuad(verts, uvs, colors, lights, Faces.BOTTOM, worldPos, min, max, lightVec,
                new Vector3(min.X, min.Y, min.Z), new Vector3(max.X, min.Y, min.Z), 
                new Vector3(max.X, min.Y, max.Z), new Vector3(min.X, min.Y, max.Z));
        }

        private void AddQuad(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
                             Faces face, Vector3 worldPos, Vector3 boxMin, Vector3 boxMax, Vector2 light,
                             Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
        {
            int layer = GetTextureLayer(face, 0);
            
            verts.Add(bl + worldPos); verts.Add(br + worldPos);
            verts.Add(tr + worldPos); verts.Add(tl + worldPos);

            // Simple Box UV mapping (0-1)
            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

            Vector3 col = Vector3.One;
            if(face != Faces.TOP) col *= 0.8f;
            if(face == Faces.BOTTOM) col *= 0.6f;

            for(int i=0; i<4; i++) { colors.Add(col); lights.Add(light); }
        }
    }
}
