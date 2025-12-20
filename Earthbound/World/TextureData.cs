using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public static class TextureData
    {
        // Храним координаты для каждого типа блока и грани
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

        // Хелпер для расчета UV координат из атласа (как у тебя в оригинале почти)
        public static List<Vector2> GetUVs(int x, int y)
        {
            return new List<Vector2>()
            {
                new Vector2((x + 1f) / 16f, (y + 1f) / 16f), // Top Right
                new Vector2(x / 16f, (y + 1f) / 16f),        // Top Left
                new Vector2(x / 16f, y / 16f),               // Bottom Left
                new Vector2((x + 1f) / 16f, y / 16f),        // Bottom Right
            };
        }

        static TextureData()
        {
            // DIRT (Грязь: 2, 15)
            var dirt = GetUVs(2, 15);
            blockTypeUVCoord[BlockType.DIRT] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, dirt }, { Faces.BACK, dirt },
                { Faces.LEFT, dirt }, { Faces.RIGHT, dirt },
                { Faces.TOP, dirt }, { Faces.BOTTOM, dirt }
            };

            // STONE (Камень: 1, 15)
            var stone = GetUVs(1, 15);
            blockTypeUVCoord[BlockType.STONE] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, stone }, { Faces.BACK, stone },
                { Faces.LEFT, stone }, { Faces.RIGHT, stone },
                { Faces.TOP, stone }, { Faces.BOTTOM, stone }
            };

            // GRASS (Трава: Верх 0,15, Бок 3,15, Низ 2,15)
            var grassTop = GetUVs(0, 15);
            var grassSide = GetUVs(3, 15);
            var grassBot = GetUVs(2, 15);

            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, grassSide }, { Faces.BACK, grassSide },
                { Faces.LEFT, grassSide }, { Faces.RIGHT, grassSide },
                { Faces.TOP, grassTop }, { Faces.BOTTOM, grassBot }
            };

            // WATER (Вода: 13, 3)
            var water = GetUVs(13, 12);
            blockTypeUVCoord[BlockType.WATER] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, water }, { Faces.BACK, water },
                { Faces.LEFT, water }, { Faces.RIGHT, water },
                { Faces.TOP, water }, { Faces.BOTTOM, water }
            };
        }
    }
}