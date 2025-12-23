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
            // --- КООРДИНАТЫ ---
            var texGrassTop = GetUVs(0, 0);
            var texStone = GetUVs(1, 0);
            var texDirt = GetUVs(2, 0);
            var texGrassSide = GetUVs(3, 0);
            var texPlanks = GetUVs(4, 0);
            var texBrick = GetUVs(7, 0);

            var texTntSide = GetUVs(8, 0);
            var texTntTop = GetUVs(8, 1);
            var texTntBot = GetUVs(8, 1);

            var texBookshelf = GetUVs(9, 0);
            var texSponge = GetUVs(10, 0);

            var texGoldOre = GetUVs(0, 1);
            var texIronOre = GetUVs(1, 1);
            var texCoalOre = GetUVs(2, 1);

            var texLogSide = GetUVs(4, 1);
            var texLogTop = GetUVs(5, 1);

            var texGlass = GetUVs(1, 2);
            var texDiamondOre = GetUVs(2, 2);
            var texSandstoneSide = GetUVs(3, 2);
            var texSandstoneTop = GetUVs(3, 2);
            var texMossy = GetUVs(4, 2);
            var texObsidian = GetUVs(5, 2);
            var texDeadBush = GetUVs(7, 2);

            // --- ИСПРАВЛЕНИЕ ВЕРСТАКА ---
            var texWorkbenchTop = GetUVs(11, 2);
            // Передняя часть верстака была затерта печкой. 
            // Используем боковую текстуру для переда (11, 3), там нарисованы инструменты, выглядит ок.
            var texWorkbenchSide = GetUVs(11, 3);

            // --- ИСПРАВЛЕНИЕ ПЕЧКИ ---
            // Печка занимает квадрат 2x2 начиная с (12, 2)
            var texFurnaceFrontOff = GetUVs(12, 2); // Выкл
            var texFurnaceSide = GetUVs(13, 2);     // Бок
            var texFurnaceFrontOn = GetUVs(12, 3);  // Вкл (Огонь)
            var texFurnaceTop = GetUVs(13, 3);      // Верх

            var texLeaves = GetUVs(4, 3);

            var texCobble = GetUVs(0, 4);
            var texBedrock = GetUVs(1, 4);

            var texSand = GetUVs(0, 5);
            var texGravel = GetUVs(1, 5);

            var texWater = GetUVs(14, 0);
            var texLava = GetUVs(15, 0);

            // ДВЕРИ (Добавляем переменные для удобства)
            var texDoorWoodTop = GetUVs(8, 2);
            var texDoorWoodBot = GetUVs(8, 3);
            var texDoorIronTop = GetUVs(9, 2);
            var texDoorIronBot = GetUVs(9, 3);
            var texTrapdoor = GetUVs(3, 2);


            // --- НАЗНАЧЕНИЕ ---

            blockTypeUVCoord[BlockType.DIRT] = FullBlock(texDirt);
            blockTypeUVCoord[BlockType.STONE] = FullBlock(texStone);
            blockTypeUVCoord[BlockType.SAND] = FullBlock(texSand);
            blockTypeUVCoord[BlockType.AIR] = FullBlock(texDirt);

            blockTypeUVCoord[BlockType.LOG] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texLogTop }, { Faces.BOTTOM, texLogTop },
                { Faces.LEFT, texLogSide }, { Faces.RIGHT, texLogSide },
                { Faces.FRONT, texLogSide }, { Faces.BACK, texLogSide }
            };
            blockTypeUVCoord[BlockType.LEAVES] = FullBlock(texLeaves);

            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texGrassTop }, { Faces.BOTTOM, texDirt },
                { Faces.LEFT, texGrassSide }, { Faces.RIGHT, texGrassSide },
                { Faces.FRONT, texGrassSide }, { Faces.BACK, texGrassSide }
            };

            blockTypeUVCoord[BlockType.WATER] = FullBlock(texWater);
            blockTypeUVCoord[BlockType.LAVA] = FullBlock(texLava);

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

            // ВЕРСТАК (Исправлено)
            blockTypeUVCoord[BlockType.WORKBENCH] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texWorkbenchTop }, { Faces.BOTTOM, texPlanks },
                { Faces.LEFT, texWorkbenchSide }, { Faces.RIGHT, texWorkbenchSide },
                { Faces.FRONT, texWorkbenchSide }, { Faces.BACK, texWorkbenchSide } // Перед = Бок (инструменты)
            };

            // ПЕЧКА (Исправлено)
            blockTypeUVCoord[BlockType.FURNACE] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texFurnaceTop }, { Faces.BOTTOM, texFurnaceTop },
                { Faces.LEFT, texFurnaceSide }, { Faces.RIGHT, texFurnaceSide },
                { Faces.FRONT, texFurnaceFrontOff }, { Faces.BACK, texFurnaceSide } 
                // FrontOn можно использовать, если блок активен (нужна доп. логика в BlockData, но текстура есть)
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