using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World
{
    internal class Block
    {
        public Vector3 position;
        public BlockType type;

        // Data: 8 = Полный блок/Источник, 7-1 = Течение
        public byte Data;

        public Block(Vector3 position, BlockType blockType = BlockType.AIR, byte data = 0)
        {
            this.type = blockType;
            this.position = position;
            this.Data = data;
        }

        public List<Vector3> AddTransformedVertices(List<Vector3> vertices)
        {
            List<Vector3> transformedVertices = new List<Vector3>();
            foreach (var vert in vertices)
            {
                transformedVertices.Add(vert + position);
            }
            return transformedVertices;
        }

        public FaceData GetFace(Faces face)
        {
            if (type == BlockType.AIR) return new FaceData();

            List<Vector3> rawVerts = FaceDataRaw.rawVertexData[face];
            List<Vector3> finalVerts = AddTransformedVertices(rawVerts);
            List<Vector2> finalUVs = TextureData.blockTypeUVCoord[type][face];

            // --- ФИКС ВОДЫ: Опускаем вершины ---
            if (type == BlockType.WATER && Data < 8 && Data > 0)
            {
                // Вычисляем, насколько опустить воду (8 - макс, 1 - мин)
                float drop = (8 - Data) * 0.12f;

                for (int i = 0; i < finalVerts.Count; i++)
                {
                    // finalVerts уже имеют позицию мира.
                    // Raw вершины имеют Y от -0.5 до 0.5.
                    // Мы хотим опустить только ТЕ вершины, которые находятся "сверху" блока.
                    // Узнаем это, проверив локальную координату Y (или просто сравнив с позицией центра блока).

                    if (finalVerts[i].Y > position.Y) // Если вершина выше центра блока
                    {
                        Vector3 v = finalVerts[i];
                        finalVerts[i] = new Vector3(v.X, v.Y - drop, v.Z);
                    }
                }
            }

            return new FaceData
            {
                vertices = finalVerts,
                uv = finalUVs
            };
        }
    }
}