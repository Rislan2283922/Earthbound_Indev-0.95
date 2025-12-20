using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public static class TextureData
    {
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord
            = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

        // x, y — координаты В АТЛАСЕ СВЕРХУ-ВНИЗ
        // OpenGL (0,0) снизу → переворачиваем Y
        // Атлас 16x16
        public static List<Vector2> GetUVs(int x, int yFromTop)
        {
            float step = 1f / 16f;
            int y = 15 - yFromTop;

            return new List<Vector2>()
            {
                new Vector2(x * step, y * step),
                new Vector2((x + 1) * step, y * step),
                new Vector2((x + 1) * step, (y + 1) * step),
                new Vector2(x * step, (y + 1) * step),
            };
        }

        static TextureData()
        {
            // === БАЗА ===
            var stone = GetUVs(1, 0);
            var dirt = GetUVs(2, 0);
            var grassTop = GetUVs(7, 0);
            var grassSide = GetUVs(3, 0);
            var sand = GetUVs(2, 1);

            // === ВОДА (ОДНА ТЕКСТУРА) ===
            // первый кадр воды из атласа
            var water = GetUVs(14, 16);

            // === ЗАПОЛНЕНИЕ ===
            blockTypeUVCoord[BlockType.STONE] = FullBlock(stone);
            blockTypeUVCoord[BlockType.DIRT] = FullBlock(dirt);
            blockTypeUVCoord[BlockType.SAND] = FullBlock(sand);
            blockTypeUVCoord[BlockType.WATER] = FullBlock(water);

            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT,  grassSide },
                { Faces.BACK,   grassSide },
                { Faces.LEFT,   grassSide },
                { Faces.RIGHT,  grassSide },
                { Faces.TOP,    grassTop },
                { Faces.BOTTOM, dirt }
            };

            // AIR — чтобы не падало
            blockTypeUVCoord[BlockType.AIR] = FullBlock(dirt);
        }

        private static Dictionary<Faces, List<Vector2>> FullBlock(List<Vector2> uvs)
        {
            return new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT,  uvs },
                { Faces.BACK,   uvs },
                { Faces.LEFT,   uvs },
                { Faces.RIGHT,  uvs },
                { Faces.TOP,    uvs },
                { Faces.BOTTOM, uvs }
            };
        }
    }
}
