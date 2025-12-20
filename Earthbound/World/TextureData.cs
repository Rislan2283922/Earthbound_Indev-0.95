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
            int y = 15 - yFromTop; // Flip Y for OpenGL

            return new List<Vector2>()
            {
                new Vector2(x * step, y * step),                 // Bottom-Left
                new Vector2((x + 1) * step, y * step),           // Bottom-Right
                new Vector2((x + 1) * step, (y + 1) * step),     // Top-Right
                new Vector2(x * step, (y + 1) * step),           // Top-Left
            };
        }

        static TextureData()
        {
            // === TEXTURE ATLAS COORDINATES ===
            // 0,0 is usually Grass Top in standard packs (check your atlas if it's still wrong)
            var grassTop = GetUVs(0, 0);
            var stone = GetUVs(1, 0);
            var dirt = GetUVs(2, 0);
            var grassSide = GetUVs(3, 0);
            var sand = GetUVs(2, 1);

            // Water (Static for now)
            var water = GetUVs(13, 12); // Standard water location, adjust if needed

            // === BLOCK DEFINITIONS ===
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
                { Faces.TOP,    grassTop },  // Fixed: Was pointing to Brick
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