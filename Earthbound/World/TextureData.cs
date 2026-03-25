using System.Collections.Generic;
using System; // Для Enum
using EarthBound.Graphics;

namespace EarthBound.World
{
    public static class TextureData
    {
        private static Dictionary<BlockType, Dictionary<Faces, string>> _blockPaths
        = new Dictionary<BlockType, Dictionary<Faces, string>>();

        public static Dictionary<BlockType, Dictionary<Faces, int>> BlockLayerIndices
            = new Dictionary<BlockType, Dictionary<Faces, int>>();

        public static List<int> BreakLayerIndices = new List<int>();
        public static int TechLayer;
        public static int TomolkaLayer;
        public static int ShadowLayer;
        public static int SackFlourLayer;
        public static int SkinLayer;
        public static int[] TallGrassBottomLayers = new int[8];
        public static int[] TallGrassTopLayers = new int[5];

        static TextureData()
        {
            // --- NATURAL BLOCKS ---
            AssignAll(BlockType.DIRT, "blocks/nature/dirt.png");
            AssignAll(BlockType.STONE, "blocks/stone/stone.png");
            AssignAll(BlockType.COBBLESTONE, "blocks/stone/cobblestone.png");
            AssignAll(BlockType.MOSSY_COBBLE, "blocks/stone/mossy_stone.png");
            AssignAll(BlockType.SAND, "blocks/stone/sand.png");
            AssignAll(BlockType.GRAVEL, "blocks/stone/gravel.png");
            AssignAll(BlockType.BEDROCK, "blocks/stone/stone.png");
            AssignAll(BlockType.OBSIDIAN, "blocks/stone/stone.png");
            AssignAll(BlockType.SPONGE, "blocks/nature/sponge.png");
            AssignAll(BlockType.SANDSTONE, "blocks/stone/sand.png");
            // --- НОВЫЕ ПРЕДМЕТЫ ---
            AssignAll(BlockType.TORCH, "blocks/fire/torch.png");
            AssignAll(BlockType.COAL, "items/materials/coal.png");
            AssignAll(BlockType.DIAMOND, "items/materials/diamond.png");
            AssignAll(BlockType.IRON_INGOT, "items/materials/iron_ingot.png");
            AssignAll(BlockType.GOLD_INGOT, "items/materials/gold_ingot.png");
            AssignAll(BlockType.FLINT, "items/materials/flint.png");

            // --- GARDEN ---
            AssignSideTopBot(BlockType.FARMLAND, "blocks/nature/dirt.png", "blocks/garden/farmland.png", "blocks/nature/dirt.png");

            // --- SNOW & ICE ---
            AssignAll(BlockType.SNOW, "blocks/nature/snow.png");
            AssignAll(BlockType.SNOW_LAYER, "blocks/nature/snow.png");
            AssignAll(BlockType.ICE, "blocks/nature/ice.png");

            // --- PLANTS ---
            AssignAll(BlockType.LEAVES, "blocks/nature/leaves.png");
            AssignAll(BlockType.DEAD_BUSH, "blocks/nature/dead_bush.png");
            AssignAll(BlockType.FLOWER_RED, "blocks/plants/flower_1.png");
            AssignAll(BlockType.FLOWER_YELLOW, "blocks/plants/flower_2.png");
            AssignAll(BlockType.MUSHROOM_RED, "blocks/plants/mushroom_red.png");
            AssignAll(BlockType.MUSHROOM_BROWN, "blocks/plants/mushroom_brown.png");
            AssignAll(BlockType.GLASS, "blocks/utility/glass_old_style.png");
            AssignSideTopBot(BlockType.SPRUCE_LOG, "blocks/wood/spruce_log_side.png", "blocks/wood/spruce_log_top.png", "blocks/wood/spruce_log_top.png");
            AssignAll(BlockType.SPRUCE_LEAVES, "blocks/wood/spruce_leaves.png");

            // --- MANUFACTURED BLOCKS ---
            AssignAll(BlockType.PLANKS, "blocks/wood/planks.png");
            AssignAll(BlockType.BRICKS, "blocks/stone/bricks.png");

            // --- ORES ---
            AssignAll(BlockType.GOLD_ORE, "blocks/stone/ore_gold.png");
            AssignAll(BlockType.IRON_ORE, "blocks/stone/ore_iron.png");
            AssignAll(BlockType.COAL_ORE, "blocks/stone/ore_coal.png");
            AssignAll(BlockType.DIAMOND_ORE, "blocks/stone/ore_diamond.png");

            // --- COMPLEX BLOCKS ---

            // Grass: Side needs tinting now
            AssignSideTopBot(BlockType.GRASS, "blocks/nature/grass_side.png", "blocks/nature/grass_top.png", "blocks/nature/dirt.png");

            // Log
            AssignSideTopBot(BlockType.LOG, "blocks/wood/log_side.png", "blocks/wood/log_top.png", "blocks/wood/log_top.png");
            AssignAll((BlockType)50, "blocks/stone/cobblestone.png");
            AssignAll((BlockType)51, "blocks/wood/planks.png");

            // --- CHRISTMAS TREE (Разные текстуры для низа и верха) ---
            _blockPaths[BlockType.CHRISTMAS_TREE] = new Dictionary<Faces, string>();
            // По умолчанию все грани - низ
            foreach (Faces f in Enum.GetValues(typeof(Faces)))
                _blockPaths[BlockType.CHRISTMAS_TREE][f] = "blocks/nature/spruce_bottom.png";
            // Верхнюю грань (которую мы используем как идентификатор для верхушки) ставим на spruce_top
            _blockPaths[BlockType.CHRISTMAS_TREE][Faces.TOP] = "blocks/nature/spruce_top.png";
            // --------------------------------------------------------

            // TNT
            AssignSideTopBot(BlockType.TNT, "blocks/utility/tnt_side.png", "blocks/utility/tnt_top.png", "blocks/utility/tnt_top.png");

            // Workbench
            AssignSideTopBot(BlockType.WORKBENCH, "blocks/utility/workbench_side.png", "blocks/utility/workbench_top.png", "blocks/utility/workbench_bottom.png");

            // Furnace
            AssignSideTopBot(BlockType.FURNACE, "blocks/utility/furnace_side.png", "blocks/utility/furnace_top.png", "blocks/utility/furnace_top.png");
            _blockPaths[BlockType.FURNACE][Faces.FRONT] = "blocks/utility/furnace_front.png";

            // Bookshelf
            AssignAll(BlockType.BOOKSHELF, "blocks/utility/bookshelf.png");
            _blockPaths[BlockType.BOOKSHELF][Faces.TOP] = "blocks/wood/planks.png";
            _blockPaths[BlockType.BOOKSHELF][Faces.BOTTOM] = "blocks/wood/planks.png";

            // --- FLUIDS & FIRE ---
            AssignAll(BlockType.WATER, "blocks/liquids/light_water.png");
            AssignAll(BlockType.FIRE, "blocks/fire/fire_0.png");

            // --- ITEMS ---
            AssignAll(BlockType.STICK, "items/materials/stick.png");
            AssignAll(BlockType.LIGHTER, "items/misc/lighter_closed.png");
            AssignAll(BlockType.LIGHTER_ON, "items/misc/lighter_open.png");

            // Дерево
            AssignAll(BlockType.WOOD_SWORD, "items/tools/wood_sword.png");
            AssignAll(BlockType.WOOD_PICKAXE, "items/tools/wood_pickaxe.png");
            AssignAll(BlockType.WOOD_AXE, "items/tools/wood_axe.png");
            AssignAll(BlockType.WOOD_SHOVEL, "items/tools/wood_shovel.png");
            // Текстуры для деревянной мотыги у тебя в списке нет! Если ее нет, нарисуй или пока закомментируй строку ниже:
            // AssignAll(BlockType.WOOD_HOE, "items/tools/wood_hoe.png"); 

            // Медь
            AssignAll(BlockType.COPPER_SWORD, "items/tools/copper_sword.png");
            AssignAll(BlockType.COPPER_PICKAXE, "items/tools/copper_pickaxe.png");
            AssignAll(BlockType.COPPER_AXE, "items/tools/copper_axe.png");
            AssignAll(BlockType.COPPER_SHOVEL, "items/tools/copper_shovel.png");
            // Медной мотыги тоже нет в списке, учти это!

            // Железо (у тебя называется metal, кроме меча)
            AssignAll(BlockType.IRON_SWORD, "items/tools/iron_sword.png");
            AssignAll(BlockType.IRON_PICKAXE, "items/tools/metal_pickaxe.png");
            AssignAll(BlockType.IRON_AXE, "items/tools/metal_axe.png");
            AssignAll(BlockType.IRON_SHOVEL, "items/tools/metal_shovel.png");
            AssignAll(BlockType.IRON_HOE, "items/tools/metal_hoe.png");
            // --- ВЕДРА ---
            AssignAll(BlockType.WOODEN_BUCKET, "items/tools/wooden_bucket.png");
            AssignAll(BlockType.WATER_WOODEN_BUCKET, "items/tools/water_wooden_bucket.png");
            AssignAll(BlockType.BURNING_WOODEN_BUCKET, "items/tools/burning_wooden_bucket.png");
            AssignAll(BlockType.METAL_BUCKET, "items/tools/metal_bucket.png");
            AssignAll(BlockType.WATER_METAL_BUCKET, "items/tools/water_metal_bucket.png");
            AssignAll(BlockType.LAVA_METAL_BUCKET, "items/tools/lava_metal_bucket.png");

            // Подгружаем атлас для лавы (он заменит обычную текстуру)
            AssignAll(BlockType.LAVA, "blocks/liquids/lava_atlas.png");

            // --- GAAAAARDEN ---
            // Пшеница грузится как атлас (TextureArray автоматически разрежет вертикальную текстуру на слои)
            AssignAll(BlockType.WHEAT_BLOCK, "blocks/garden/wheat_atlas.png");
            AssignAll(BlockType.WHEAT_SEED, "blocks/garden/wheat_seed.png");
            AssignAll(BlockType.WHEAT_EAR, "blocks/garden/wheat_ear.png");
            AssignAll(BlockType.FLOUR, "utils/garden/flour_item.png");
            AssignAll(BlockType.LEATHER_SACK, "items/tools/leather_sack.png"); // Empty texture by default
        }

        private static void AssignAll(BlockType type, string path)
        {
            _blockPaths[type] = new Dictionary<Faces, string>();
            foreach (Faces f in Enum.GetValues(typeof(Faces)))
                _blockPaths[type][f] = path;
        }

        private static void AssignSideTopBot(BlockType type, string side, string top, string bot)
        {
            _blockPaths[type] = new Dictionary<Faces, string>
            {
                { Faces.LEFT, side }, { Faces.RIGHT, side }, { Faces.FRONT, side }, { Faces.BACK, side },
                { Faces.TOP, top }, { Faces.BOTTOM, bot }
            };
        }

        public static string GetPath(BlockType type, Faces face)
        {
            if (_blockPaths.ContainsKey(type) && _blockPaths[type].ContainsKey(face))
                return _blockPaths[type][face];
            return "blocks/stone/stone.png";
        }

        public static void InitLayers(TextureArray array)
        {
            SkinLayer = array.GetOrLoadLayer("textures/entity/player_default/skin.png");
            TechLayer = array.GetOrLoadLayer("blocks/utils/tech.png");
            TomolkaLayer = array.GetOrLoadLayer("models/tomolka.png");
            ShadowLayer = array.GetOrLoadLayer("models/shadow.png");
            // Загрузка текстур для высокой травы (8 вариаций низа, 5 вариаций верха)
            for (int i = 1; i <= 8; i++)
                TallGrassBottomLayers[i - 1] = array.GetOrLoadLayer($"blocks/plants/grass/tall_grass_D_0{i}.png");

            for (int i = 1; i <= 5; i++)
                TallGrassTopLayers[i - 1] = array.GetOrLoadLayer($"blocks/plants/grass/tall_grass_U_0{i}.png");
            // Load the filled texture so we can swap to it dynamically
            SackFlourLayer = array.GetOrLoadLayer("items/tools/leather_sack_flour.png");
            foreach (var kvp in _blockPaths)
            {
                BlockType type = kvp.Key;
                BlockLayerIndices[type] = new Dictionary<Faces, int>();

                foreach (var faceKvp in kvp.Value)
                {
                    Faces face = faceKvp.Key;
                    string path = faceKvp.Value;
                    int layer = array.GetOrLoadLayer(path);
                    BlockLayerIndices[type][face] = layer;
                }
            }

            BreakLayerIndices.Clear();
            for (int i = 1; i <= 10; i++)
            {
                string path = $"ui/block_break/break_{i}.png";
                int layer = array.GetOrLoadLayer(path);
                BreakLayerIndices.Add(layer);
            }
            array.GenerateMipmaps();
        }
    }
}