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
            // Вернул маленький оффсет, чтобы не было швов, но текстуры остались четкими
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
            // --- ВЕРНУЛ СТАРЫЕ КООРДИНАТЫ ---
            var texGrassTop = GetUVs(0, 0);
            var texStone = GetUVs(1, 0);
            var texDirt = GetUVs(2, 0);
            var texGrassSide = GetUVs(3, 0);
            var texPlanks = GetUVs(4, 0);
            var texBrick = GetUVs(7, 0);

            var texTntSide = GetUVs(8, 0);
            var texTntTop = GetUVs(9, 0); // Поправил ТНТ (было 8,1 - это бок)
            var texTntBot = GetUVs(10, 0); // Поправил ТНТ
            var texBookshelf = GetUVs(3, 2); // Вернул на место (по старому было 9,0 - похоже на дерево)
            // Если bookshelf был 9,0 - верни 9,0. Я ставлю 9,0 как было в старом коде
            var texBookshelfOld = GetUVs(9, 0);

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
            var texWorkbenchTop = GetUVs(11, 2);
            var texWorkbenchSide = GetUVs(11, 3);
            var texFurnaceFrontOff = GetUVs(12, 2);
            var texFurnaceSide = GetUVs(13, 2);
            var texFurnaceTop = GetUVs(13, 3);
            var texLeaves = GetUVs(4, 3);
            var texCobble = GetUVs(0, 4);
            var texBedrock = GetUVs(1, 4);

            // ВОТ ТУТ СТАРЫЕ (ПРАВИЛЬНЫЕ ДЛЯ ТЕБЯ) КООРДИНАТЫ
            var texSand = GetUVs(0, 5);
            var texGravel = GetUVs(1, 5);
            var texWater = GetUVs(14, 0); // Вернул старую воду
            var texLava = GetUVs(15, 0);  // Вернул старую лаву

            // --- TOOLS ---
            var texWoodShovel = GetUVs(0, 12);
            var texWoodPick = GetUVs(0, 13);
            var texWoodSword = GetUVs(0, 14);
            var texWoodAxe = GetUVs(0, 15);

            // === ФИКСЫ ТОЛЬКО ЭТИХ ПРЕДМЕТОВ ===

            // 1. ПАЛКА (Было 5, 11 - это стейк. Ставлю стандартную палку 5, 12 или 15, 11)
            // Попробуй 5, 3 (часто палка там) или 5, 12. Ставлю 5, 3 (так в старом майне).
            var texStick = GetUVs(5, 3);

            // 2. ЗАЖИГАЛКА (Было 0, 15 - это анимация ломания)
            // Ставлю стандартный Flint&Steel: Колонка 3, Строка 9
            var texLighterClosed = GetUVs(3, 9);
            var texLighterOpen = GetUVs(3, 9);

            // 3. ОГОНЬ (Было 2, 15 - анимация ломания)
            // Ставлю стандартный огонь: Колонка 15, Строка 1
            var texFire1 = GetUVs(15, 1);

            // --- ASSIGNMENTS ---
            void Simple(BlockType t, List<Vector2> uv) => blockTypeUVCoord[t] = FullBlock(uv);

            Simple(BlockType.DIRT, texDirt);
            Simple(BlockType.STONE, texStone);
            Simple(BlockType.SAND, texSand);
            Simple(BlockType.AIR, texDirt);
            Simple(BlockType.LEAVES, texLeaves);
            Simple(BlockType.WATER, texWater);
            Simple(BlockType.LAVA, texLava);
            Simple(BlockType.PLANKS, texPlanks);
            Simple(BlockType.BRICKS, texBrick);
            Simple(BlockType.COBBLESTONE, texCobble);
            Simple(BlockType.MOSSY_COBBLE, texMossy);
            Simple(BlockType.BEDROCK, texBedrock);
            Simple(BlockType.OBSIDIAN, texObsidian);
            Simple(BlockType.GLASS, texGlass);
            Simple(BlockType.SPONGE, texSponge);
            Simple(BlockType.GRAVEL, texGravel);
            Simple(BlockType.DEAD_BUSH, texDeadBush);
            Simple(BlockType.GOLD_ORE, texGoldOre);
            Simple(BlockType.IRON_ORE, texIronOre);
            Simple(BlockType.COAL_ORE, texCoalOre);
            Simple(BlockType.DIAMOND_ORE, texDiamondOre);

            // --- ITEMS MAPPING ---
            Simple(BlockType.STICK, texStick);
            Simple(BlockType.WOOD_SWORD, texWoodSword);
            Simple(BlockType.WOOD_PICKAXE, texWoodPick);
            Simple(BlockType.WOOD_SHOVEL, texWoodShovel);
            Simple(BlockType.WOOD_AXE, texWoodAxe);

            // --- NEW MAPPINGS ---
            Simple(BlockType.LIGHTER, texLighterClosed);
            Simple(BlockType.LIGHTER_ON, texLighterOpen);
            // Default fire texture
            Simple(BlockType.FIRE, texFire1);

            // Complex blocks
            blockTypeUVCoord[BlockType.LOG] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texLogTop }, { Faces.BOTTOM, texLogTop },
                { Faces.LEFT, texLogSide }, { Faces.RIGHT, texLogSide },
                { Faces.FRONT, texLogSide }, { Faces.BACK, texLogSide }
            };
            blockTypeUVCoord[BlockType.GRASS] = new Dictionary<Faces, List<Vector2>>() {
                { Faces.TOP, texGrassTop }, { Faces.BOTTOM, texDirt },
                { Faces.LEFT, texGrassSide }, { Faces.RIGHT, texGrassSide },
                { Faces.FRONT, texGrassSide }, { Faces.BACK, texGrassSide }
            };
            blockTypeUVCoord[BlockType.SANDSTONE] = FullBlock(texSandstoneSide);
            blockTypeUVCoord[BlockType.SANDSTONE][Faces.TOP] = texSandstoneTop;
            blockTypeUVCoord[BlockType.SANDSTONE][Faces.BOTTOM] = texSandstoneTop;

            blockTypeUVCoord[BlockType.TNT] = FullBlock(texTntSide);
            blockTypeUVCoord[BlockType.TNT][Faces.TOP] = texTntTop;
            blockTypeUVCoord[BlockType.TNT][Faces.BOTTOM] = texTntBot;

            blockTypeUVCoord[BlockType.BOOKSHELF] = FullBlock(texBookshelfOld);
            blockTypeUVCoord[BlockType.BOOKSHELF][Faces.TOP] = texPlanks;
            blockTypeUVCoord[BlockType.BOOKSHELF][Faces.BOTTOM] = texPlanks;

            blockTypeUVCoord[BlockType.WORKBENCH] = FullBlock(texWorkbenchSide);
            blockTypeUVCoord[BlockType.WORKBENCH][Faces.TOP] = texWorkbenchTop;
            blockTypeUVCoord[BlockType.WORKBENCH][Faces.BOTTOM] = texPlanks;

            blockTypeUVCoord[BlockType.FURNACE] = FullBlock(texFurnaceSide);
            blockTypeUVCoord[BlockType.FURNACE][Faces.TOP] = texFurnaceTop;
            blockTypeUVCoord[BlockType.FURNACE][Faces.BOTTOM] = texFurnaceTop;
            blockTypeUVCoord[BlockType.FURNACE][Faces.FRONT] = texFurnaceFrontOff;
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