using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public static class TextureData
    {
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

        public static List<Vector2> GetUVs(int x, int y)
        {
            // Атлас 16x16. 
            float step = 1f / 16f;
            return new List<Vector2>()
            {
                new Vector2(x * step, y * step),               // Bottom Left
                new Vector2((x + 1) * step, y * step),         // Bottom Right
                new Vector2((x + 1) * step, (y + 1) * step),   // Top Right
                new Vector2(x * step, (y + 1) * step),         // Top Left
            };
        }

        static TextureData()
        {
            // ИСПРАВЛЕНО: Координаты (7, 13) - это зеленая трава.
            // Было (8, 14) -> Алмазный блок.
            // Смещаемся: X - 1 = 7, Y - 1 = 13.
            var grassTop = GetUVs(7, 13);

            var stone = GetUVs(1, 15);
            var dirt = GetUVs(2, 15);
            var grassSide = GetUVs(3, 15);

            // На всякий случай координаты других блоков рядом, если понадобятся:
            var sand = GetUVs(2, 14);
            var water = GetUVs(13, 12);
            var logSide = GetUVs(4, 14);
            var logTop = GetUVs(5, 14);
            var leaves = GetUVs(4, 13); // Листва (обычно x=4 или x=5 на ряду 13)

            // --- DIRT ---
            blockTypeUVCoord[BlockType.DIRT] = FullBlock(dirt);

            // --- STONE ---
            blockTypeUVCoord[BlockType.STONE] = FullBlock(stone);

            // --- SAND ---
            blockTypeUVCoord[BlockType.SAND] = FullBlock(sand);

            // --- WATER ---
            blockTypeUVCoord[BlockType.WATER] = FullBlock(water);

            // --- GRASS ---
            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, grassSide }, { Faces.BACK, grassSide },
                { Faces.LEFT, grassSide }, { Faces.RIGHT, grassSide },
                { Faces.TOP, grassTop },    // Теперь тут зеленая текстура (7, 13)
                { Faces.BOTTOM, dirt }
            };

            // --- AIR / Fallback ---
            blockTypeUVCoord[BlockType.AIR] = FullBlock(dirt);
        }

        private static Dictionary<Faces, List<Vector2>> FullBlock(List<Vector2> uvs)
        {
            return new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, uvs }, { Faces.BACK, uvs },
                { Faces.LEFT, uvs }, { Faces.RIGHT, uvs },
                { Faces.TOP, uvs }, { Faces.BOTTOM, uvs }
            };
        }
    }
}