using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World
{
    public static class TextureData
    {
        public static Dictionary<BlockType, Dictionary<Faces, List<Vector2>>> blockTypeUVCoord
            = new Dictionary<BlockType, Dictionary<Faces, List<Vector2>>>();

        public static List<Vector2> GetUVs(int x, int yFromTop)
        {
            float step = 1f / 16f;
            int y = 15 - yFromTop;
            float offset = 0.0005f;

            return new List<Vector2>()
            {
                new Vector2(x * step + offset, y * step + offset),
                new Vector2((x + 1) * step - offset, y * step + offset),
                new Vector2((x + 1) * step - offset, (y + 1) * step - offset),
                new Vector2(x * step + offset, (y + 1) * step - offset),
            };
        }

        static TextureData()
        {
            // --- КООРДИНАТЫ (СВЕРЯЕМ С АТЛАСОМ ИЗ gen_fix_final.py) ---
            var texGrassTop = GetUVs(0, 0);
            var texStone = GetUVs(1, 0);
            var texDirt = GetUVs(2, 0);
            var texGrassSide = GetUVs(3, 0);
            var texPlanks = GetUVs(4, 0);
            var texBrick = GetUVs(7, 0);

            var texTntSide = GetUVs(8, 0);
            var texTntTop = GetUVs(8, 1); // Верх ТНТ
            var texTntBot = GetUVs(8, 1);

            var texBookshelf = GetUVs(9, 0);
            var texSponge = GetUVs(10, 0);

            var texGoldOre = GetUVs(0, 1);
            var texIronOre = GetUVs(1, 1);
            var texCoalOre = GetUVs(2, 1);

            var texLogSide = GetUVs(4, 1);
            var texLogTop = GetUVs(5, 1); // Кольца

            var texGlass = GetUVs(1, 2);
            var texDiamondOre = GetUVs(2, 2);
            var texSandstoneSide = GetUVs(3, 2);
            var texSandstoneTop = GetUVs(3, 2); // (можно потом сделать отдельный верх)
            var texMossy = GetUVs(4, 2);
            var texObsidian = GetUVs(5, 2);
            var texDeadBush = GetUVs(7, 2);

            var texWorkbenchTop = GetUVs(11, 2);
            var texWorkbenchSide = GetUVs(11, 3);
            var texWorkbenchFront = GetUVs(12, 3); // Перед верстака (из последнего скрипта)

            var texFurnaceFrontOff = GetUVs(12, 2);
            var texFurnaceSide = GetUVs(13, 2);
            var texFurnaceFrontOn = GetUVs(12, 3); // Не использовал в скрипте генерации, но пусть будет
            var texFurnaceTop = GetUVs(13, 3); // Использовал для верха печки

            var texLeaves = GetUVs(4, 3);

            var texCobble = GetUVs(0, 4);
            var texBedrock = GetUVs(1, 4);

            var texSand = GetUVs(0, 5);
            var texGravel = GetUVs(1, 5);

            var texWater = GetUVs(14, 0);
            var texLava = GetUVs(15, 0);


            // --- НАЗНАЧЕНИЕ (К НОВЫМ ПРАВИЛЬНЫМ ID) ---

            blockTypeUVCoord[BlockType.DIRT] = FullBlock(texDirt);
            blockTypeUVCoord[BlockType.STONE] = FullBlock(texStone);
            blockTypeUVCoord[BlockType.SAND] = FullBlock(texSand);

            // ВОЗДУХ (Используем любую, т.к. он не рендерится, но чтобы не крашнуло)
            blockTypeUVCoord[BlockType.AIR] = FullBlock(texDirt);

            // СТАРЫЕ БЛОКИ (ID 6, 7)
            blockTypeUVCoord[BlockType.LOG] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texLogTop }, { Faces.BOTTOM, texLogTop },
                { Faces.LEFT, texLogSide }, { Faces.RIGHT, texLogSide },
                { Faces.FRONT, texLogSide }, { Faces.BACK, texLogSide }
            };
            blockTypeUVCoord[BlockType.LEAVES] = FullBlock(texLeaves);

            // СЛОЖНЫЙ GRASS (ID 1)
            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texGrassTop }, { Faces.BOTTOM, texDirt },
                { Faces.LEFT, texGrassSide }, { Faces.RIGHT, texGrassSide },
                { Faces.FRONT, texGrassSide }, { Faces.BACK, texGrassSide }
            };

            // ЖИДКОСТИ (ID 3 + NEW)
            blockTypeUVCoord[BlockType.WATER] = FullBlock(texWater);
            blockTypeUVCoord[BlockType.LAVA] = FullBlock(texLava);

            // НОВЫЕ БЛОКИ (В КОНЦЕ)
            blockTypeUVCoord[BlockType.PLANKS] = FullBlock(texPlanks);
            blockTypeUVCoord[BlockType.BRICKS] = FullBlock(texBrick);
            blockTypeUVCoord[BlockType.COBBLESTONE] = FullBlock(texCobble);
            blockTypeUVCoord[BlockType.MOSSY_COBBLE] = FullBlock(texMossy);
            blockTypeUVCoord[BlockType.BEDROCK] = FullBlock(texBedrock);
            blockTypeUVCoord[BlockType.OBSIDIAN] = FullBlock(texObsidian);
            blockTypeUVCoord[BlockType.GLASS] = FullBlock(texGlass);
            blockTypeUVCoord[BlockType.SPONGE] = FullBlock(texSponge);
            blockTypeUVCoord[BlockType.GRAVEL] = FullBlock(texGravel);
            blockTypeUVCoord[BlockType.DEAD_BUSH] = FullBlock(texDeadBush);

            blockTypeUVCoord[BlockType.GOLD_ORE] = FullBlock(texGoldOre);
            blockTypeUVCoord[BlockType.IRON_ORE] = FullBlock(texIronOre);
            blockTypeUVCoord[BlockType.COAL_ORE] = FullBlock(texCoalOre);
            blockTypeUVCoord[BlockType.DIAMOND_ORE] = FullBlock(texDiamondOre);

            blockTypeUVCoord[BlockType.SANDSTONE] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texSandstoneTop }, { Faces.BOTTOM, texSandstoneTop },
                { Faces.LEFT, texSandstoneSide }, { Faces.RIGHT, texSandstoneSide },
                { Faces.FRONT, texSandstoneSide }, { Faces.BACK, texSandstoneSide }
            };

            blockTypeUVCoord[BlockType.TNT] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texTntTop }, { Faces.BOTTOM, texTntBot },
                { Faces.LEFT, texTntSide }, { Faces.RIGHT, texTntSide },
                { Faces.FRONT, texTntSide }, { Faces.BACK, texTntSide }
            };

            blockTypeUVCoord[BlockType.BOOKSHELF] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texPlanks }, { Faces.BOTTOM, texPlanks },
                { Faces.LEFT, texBookshelf }, { Faces.RIGHT, texBookshelf },
                { Faces.FRONT, texBookshelf }, { Faces.BACK, texBookshelf }
            };

            blockTypeUVCoord[BlockType.WORKBENCH] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texWorkbenchTop }, { Faces.BOTTOM, texPlanks },
                { Faces.LEFT, texWorkbenchSide }, { Faces.RIGHT, texWorkbenchSide },
                { Faces.FRONT, texWorkbenchFront }, { Faces.BACK, texWorkbenchSide }
            };

            blockTypeUVCoord[BlockType.FURNACE] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texFurnaceTop }, { Faces.BOTTOM, texFurnaceTop },
                { Faces.LEFT, texFurnaceSide }, { Faces.RIGHT, texFurnaceSide },
                { Faces.FRONT, texFurnaceFrontOff }, { Faces.BACK, texFurnaceSide }
            };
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