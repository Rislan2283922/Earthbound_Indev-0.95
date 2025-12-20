using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class Block
    {
        public Vector3 position;
        public BlockType type;

        // Конструктор, как ты просил, но без тяжелого словаря, чтобы не крашнулось
        public Block(Vector3 position, BlockType blockType = BlockType.AIR)
        {
            this.type = blockType;
            this.position = position;
        }

        // ТВОЙ МЕТОД: Трансформация вершин
        public List<Vector3> AddTransformedVertices(List<Vector3> vertices)
        {
            List<Vector3> transformedVertices = new List<Vector3>();
            foreach (var vert in vertices)
            {
                transformedVertices.Add(vert + position);
            }
            return transformedVertices;
        }

        // ТВОЙ МЕТОД: Получение данных грани
        // Я использую здесь твою логику, но беру данные из TextureData, чтобы было быстрее
        public FaceData GetFace(Faces face)
        {
            if (type == BlockType.AIR) return new FaceData();

            // 1. Берем сырые вершины и трансформируем твоим методом
            List<Vector3> rawVerts = FaceDataRaw.rawVertexData[face];
            List<Vector3> finalVerts = AddTransformedVertices(rawVerts);

            // 2. Берем UV координаты (теперь они правильно загружены в TextureData)
            List<Vector2> finalUVs = TextureData.blockTypeUVCoord[type][face];

            return new FaceData
            {
                vertices = finalVerts,
                uv = finalUVs
            };
        }
    }
}