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
            // StbImage переворачивает картинку, так что (0,0) - это НИЗ лево.
            // Стандартный атлас майнкрафта: Трава Верх = (0, 15), Камень = (1, 15), Земля = (2, 15).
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
            // Проверь свой атлас. Обычно ряд 15 - это самый верхний.
            var grassTop = GetUVs(0, 15); // Серый верх (покрасим шейдером)
            var stone = GetUVs(1, 15);
            var dirt = GetUVs(2, 15);
            var grassSide = GetUVs(3, 15);

            // Если у тебя верх травы это камень - значит смещение по Y. 
            // Попробуй GetUVs(0, 0) если вдруг атлас не перевернут. Но пока берем стандарт.

            // DIRT
            blockTypeUVCoord[BlockType.DIRT] = FullBlock(dirt);

            // STONE
            blockTypeUVCoord[BlockType.STONE] = FullBlock(stone);

            // GRASS
            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>()
            {
                { Faces.FRONT, grassSide }, { Faces.BACK, grassSide },
                { Faces.LEFT, grassSide }, { Faces.RIGHT, grassSide },
                { Faces.TOP, grassTop },    // Вот тут был баг, теперь должно быть ок
                { Faces.BOTTOM, dirt }
            };

            // Fallback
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