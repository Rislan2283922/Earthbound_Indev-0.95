using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public static class TextureData
    {
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

        // Helpers based on 16x16 grid.
        // x,y are grid coordinates (0-15). 
        // With stbi_flip(1): (0,0) is Bottom-Left, (0,15) is Top-Left.
        public static List<Vector2> GetUVs(int x, int y)
        {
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
            // Assuming Standard Atlas Layout (from image):
            // Row 15 (Top): GrassTop(0), Stone(1), Dirt(2), GrassSide(3), Planks(4)...

            var grassTop = GetUVs(0, 15);
            var stone = GetUVs(1, 15);
            var dirt = GetUVs(2, 15);
            var grassSide = GetUVs(3, 15);
            var water = GetUVs(13, 3); // Example

            // DIRT
            blockTypeUVCoord[BlockType.DIRT] = FullBlock(dirt);

            // STONE
            blockTypeUVCoord[BlockType.STONE] = FullBlock(stone);

            // GRASS
            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, grassSide }, { Faces.BACK, grassSide },
                { Faces.LEFT, grassSide }, { Faces.RIGHT, grassSide },
                { Faces.TOP, grassTop },    { Faces.BOTTOM, dirt }
            };

            // Default others
            blockTypeUVCoord[BlockType.WATER] = FullBlock(water);
            blockTypeUVCoord[BlockType.AIR] = FullBlock(dirt); // Fallback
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