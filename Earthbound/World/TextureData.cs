using System.Collections.Generic;
using EarthBound.Graphics;
namespace EarthBound.World
{
    public static class TextureData
    {
        // Stores the file path for each face of a block type
        private static Dictionary<BlockType, Dictionary<Faces, string>> _blockPaths
        = new Dictionary<BlockType, Dictionary<Faces, string>>();
        // Cache for Layer Indices after TextureArray is loaded
        public static Dictionary<BlockType, Dictionary<Faces, int>> BlockLayerIndices
            = new Dictionary<BlockType, Dictionary<Faces, int>>();

        // Cache for Break Animation Layers (0-9)
        public static List<int> BreakLayerIndices = new List<int>();

        static TextureData()
        {
            // --- NATURAL BLOCKS ---
            AssignAll(BlockType.DIRT, "blocks/nature/dirt.png");
            AssignAll(BlockType.STONE, "blocks/stone/stone.png");
            AssignAll(BlockType.COBBLESTONE, "blocks/stone/cobblestone.png");
            AssignAll(BlockType.MOSSY_COBBLE, "blocks/stone/mossy_stone.png");
            AssignAll(BlockType.SAND, "blocks/stone/sand.png");
            AssignAll(BlockType.GRAVEL, "blocks/stone/gravel.png");
            AssignAll(BlockType.BEDROCK, "blocks/stone/stone.png"); // Fallback: No bedrock tex in list
            AssignAll(BlockType.OBSIDIAN, "blocks/stone/stone.png"); // Fallback: No obsidian tex in list
            AssignAll(BlockType.SPONGE, "blocks/nature/sponge.png"); // Fallback if missing, or add if present

            // Fixed Leaves & Glass based on your request
            AssignAll(BlockType.LEAVES, "blocks/nature/leaves.png");
            AssignAll(BlockType.DEAD_BUSH, "blocks/nature/dead_bush.png");
            AssignAll(BlockType.GLASS, "blocks/utility/glass_old_style.png");

            // --- MANUFACTURED BLOCKS ---
            AssignAll(BlockType.PLANKS, "blocks/wood/planks.png");
            AssignAll(BlockType.BRICKS, "blocks/stone/bricks.png");
            AssignAll(BlockType.SANDSTONE, "blocks/stone/sand.png"); // Fallback

            // --- ORES ---
            AssignAll(BlockType.GOLD_ORE, "blocks/stone/ore_gold.png");
            AssignAll(BlockType.IRON_ORE, "blocks/stone/ore_iron.png");
            AssignAll(BlockType.COAL_ORE, "blocks/stone/ore_coal.png");
            AssignAll(BlockType.DIAMOND_ORE, "blocks/stone/ore_diamond.png");

            // --- COMPLEX BLOCKS (Multi-faced) ---

            // Grass: Top=Grass, Side=GrassSide, Bottom=Dirt
            AssignSideTopBot(BlockType.GRASS, "blocks/nature/grass_side.png", "blocks/nature/grass_top.png", "blocks/nature/dirt.png");

            // Log: Side=LogSide, Top/Bot=LogTop
            AssignSideTopBot(BlockType.LOG, "blocks/wood/log_side.png", "blocks/wood/log_top.png", "blocks/wood/log_top.png");

            // TNT: Side=TNTSide, Top/Bot=TNTTop
            AssignSideTopBot(BlockType.TNT, "blocks/utility/tnt_side.png", "blocks/utility/tnt_top.png", "blocks/utility/tnt_top.png");

            // Workbench: Side, Top, Bottom (Assuming bottom is planks or specialized if available)
            // Using workbench_bottom from list if exists, otherwise planks
            AssignSideTopBot(BlockType.WORKBENCH, "blocks/utility/workbench_side.png", "blocks/utility/workbench_top.png", "blocks/utility/workbench_bottom.png");

            // Furnace
            AssignSideTopBot(BlockType.FURNACE, "blocks/utility/furnace_side.png", "blocks/utility/furnace_top.png", "blocks/utility/furnace_top.png");
            _blockPaths[BlockType.FURNACE][Faces.FRONT] = "blocks/utility/furnace_front.png";

            // Bookshelf: Side=Books, Top/Bot=Planks
            AssignAll(BlockType.BOOKSHELF, "blocks/utility/bookshelf.png");
            _blockPaths[BlockType.BOOKSHELF][Faces.TOP] = "blocks/wood/planks.png";
            _blockPaths[BlockType.BOOKSHELF][Faces.BOTTOM] = "blocks/wood/planks.png";

            // --- FLUIDS & FIRE ---
            AssignAll(BlockType.WATER, "blocks/liquids/water.png");
            AssignAll(BlockType.LAVA, "blocks/liquids/lava.png");
            AssignAll(BlockType.FIRE, "blocks/fire/fire_0.png");

            // --- ITEMS (New Paths from log) ---
            AssignAll(BlockType.STICK, "items/materials/stick.png");

            // Lighter
            AssignAll(BlockType.LIGHTER, "items/misc/lighter_closed.png");
            AssignAll(BlockType.LIGHTER_ON, "items/misc/lighter_open.png");

            // Tools
            AssignAll(BlockType.WOOD_SWORD, "items/tools/sword_wood.png");
            AssignAll(BlockType.WOOD_PICKAXE, "items/tools/pickaxe_wood.png");
            AssignAll(BlockType.WOOD_AXE, "items/tools/axe_wood.png");
            AssignAll(BlockType.WOOD_SHOVEL, "items/tools/shovel_wood.png");
        }

        private static void AssignAll(BlockType type, string path)
        {
            _blockPaths[type] = new Dictionary<Faces, string>();
            foreach (Faces f in System.Enum.GetValues(typeof(Faces)))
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

        // Helper for ItemMeshGenerator to get the file path
        public static string GetPath(BlockType type, Faces face)
        {
            if (_blockPaths.ContainsKey(type) && _blockPaths[type].ContainsKey(face))
                return _blockPaths[type][face];
            return "blocks/stone/stone.png"; // Final Fallback
        }

        public static void InitLayers(TextureArray array)
        {
            // 1. Load Blocks and Items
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

            // 2. Load Break Animation Stages
            // FIX: Added 'ui/' prefix because your logs show 'assets/ui/block_break/...'
            BreakLayerIndices.Clear();
            for (int i = 1; i <= 10; i++)
            {
                string path = $"ui/block_break/break_{i}.png";
                int layer = array.GetOrLoadLayer(path);
                BreakLayerIndices.Add(layer);
            }

            // Generate mipmaps once after all loads
            array.GenerateMipmaps();
        }
    }
}