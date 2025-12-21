using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public static class TextureData
    {
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord
            = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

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
            var grassTop = GetUVs(0, 0);
            var stone = GetUVs(1, 0);
            var dirt = GetUVs(2, 0);
            var grassSide = GetUVs(3, 0);
            var sand = GetUVs(2, 1);

            // НОВЫЕ ТЕКСТУРЫ (Координаты из твоего атласа)
            var logSide = GetUVs(4, 1);  // Бревно сбоку
            var logTop = GetUVs(5, 1);   // Бревно сверху (кольца)
            var leaves = GetUVs(4, 3);   // Листва (серая)

            var water = GetUVs(13, 12);

            blockTypeUVCoord[BlockType.STONE] = FullBlock(stone);
            blockTypeUVCoord[BlockType.DIRT] = FullBlock(dirt);
            blockTypeUVCoord[BlockType.SAND] = FullBlock(sand);
            blockTypeUVCoord[BlockType.WATER] = FullBlock(water);
            blockTypeUVCoord[BlockType.LEAVES] = FullBlock(leaves);

            blockTypeUVCoord[BlockType.LOG] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT,  logSide }, { Faces.BACK,   logSide },
                { Faces.LEFT,   logSide }, { Faces.RIGHT,  logSide },
                { Faces.TOP,    logTop },  { Faces.BOTTOM, logTop }
            };

            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT,  grassSide },
                { Faces.BACK,   grassSide },
                { Faces.LEFT,   grassSide },
                { Faces.RIGHT,  grassSide },
                { Faces.TOP,    grassTop },
                { Faces.BOTTOM, dirt }
            };

            blockTypeUVCoord[BlockType.AIR] = FullBlock(dirt);
        }

        private static Dictionary<Faces, List<Vector2>> FullBlock(List<Vector2> uvs)
        {
            return new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT,  uvs }, { Faces.BACK,   uvs },
                { Faces.LEFT,   uvs }, { Faces.RIGHT,  uvs },
                { Faces.TOP,    uvs }, { Faces.BOTTOM, uvs }
            };
        }
    }
}