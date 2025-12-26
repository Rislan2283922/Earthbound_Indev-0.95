using System;
using System.Linq;
using System.Reflection;

namespace EarthBound.World.Blocks
{
    public static class BlocksManager
    {
        public static Block[] Blocks = new Block[256];
        public static bool Initialized = false;

        public static void Initialize()
        {
            if (Initialized) return;
            Console.WriteLine("[BLOCKS] Initializing BlocksManager...");

            // 1. Fill with generic AirBlock default to prevent nulls
            for (int i = 0; i < Blocks.Length; i++) Blocks[i] = new AirBlock();

            // 2. Register all blocks automatically
            RegisterAllBlocks();
            Initialized = true;
        }

        private static void RegisterAllBlocks()
        {
            // Register Manual Blocks (Standard Set)
            Register(new AirBlock());
            Register(new StandardCubeBlock(BlockType.DIRT, "Dirt", "grass", 0.5f));
            Register(new GrassBlock()); // Custom logic
            Register(new StandardCubeBlock(BlockType.STONE, "Stone", "stone", 1.5f));
            Register(new StandardCubeBlock(BlockType.COBBLESTONE, "Cobblestone", "stone", 2.0f));
            Register(new StandardCubeBlock(BlockType.LOG, "Log", "wood", 2.0f, true));
            Register(new StandardCubeBlock(BlockType.PLANKS, "Planks", "wood", 2.0f, true));
            Register(new StandardCubeBlock(BlockType.BEDROCK, "Bedrock", "stone", -1.0f));
            Register(new StandardCubeBlock(BlockType.SAND, "Sand", "sand", 0.5f));
            Register(new StandardCubeBlock(BlockType.GRAVEL, "Gravel", "sand", 0.6f));
            Register(new StandardCubeBlock(BlockType.GOLD_ORE, "Gold Ore", "stone", 3.0f));
            Register(new StandardCubeBlock(BlockType.IRON_ORE, "Iron Ore", "stone", 3.0f));
            Register(new StandardCubeBlock(BlockType.COAL_ORE, "Coal Ore", "stone", 3.0f));
            Register(new StandardCubeBlock(BlockType.DIAMOND_ORE, "Diamond Ore", "stone", 3.0f));
            Register(new StandardCubeBlock(BlockType.OBSIDIAN, "Obsidian", "stone", 10.0f));
            Register(new StandardCubeBlock(BlockType.TNT, "TNT", "wood", 0.0f, true));
            Register(new StandardCubeBlock(BlockType.BOOKSHELF, "Bookshelf", "wood", 1.5f, true));
            Register(new StandardCubeBlock(BlockType.WORKBENCH, "Workbench", "wood", 2.5f, true));
            Register(new StandardCubeBlock(BlockType.FURNACE, "Furnace", "stone", 3.5f));
            Register(new StandardCubeBlock(BlockType.BRICKS, "Bricks", "stone", 2.0f));
            Register(new StandardCubeBlock(BlockType.MOSSY_COBBLE, "Mossy Cobble", "stone", 2.0f));
            Register(new StandardCubeBlock(BlockType.SANDSTONE, "Sandstone", "stone", 0.8f));
            Register(new StandardCubeBlock(BlockType.SPONGE, "Sponge", "grass", 0.6f));

            // Fluids
            Register(new FluidBlock(BlockType.WATER));
            Register(new FluidBlock(BlockType.LAVA));

            // Transparents
            Register(new LeavesBlock());
            Register(new GlassBlock());
            Register(new SnowBlock());
            Register(new SnowLayerBlock());
            Register(new IceBlock());

            // Plants
            Register(new CrossPlantBlock(BlockType.FLOWER_RED, "Rose"));
            Register(new CrossPlantBlock(BlockType.FLOWER_YELLOW, "Dandelion"));
            Register(new CrossPlantBlock(BlockType.MUSHROOM_RED, "Red Mushroom"));
            Register(new CrossPlantBlock(BlockType.MUSHROOM_BROWN, "Brown Mushroom"));
            Register(new CrossPlantBlock(BlockType.DEAD_BUSH, "Dead Bush"));
            Register(new CrossPlantBlock(BlockType.FIRE, "Fire")); // Rendered as cross for now

            // Items (Tools) -> Rendered as items usually, but registered as blocks for ID safety
            Register(new ItemBlock(BlockType.STICK));
            Register(new ItemBlock(BlockType.WOOD_PICKAXE));
            Register(new ItemBlock(BlockType.WOOD_AXE));
            Register(new ItemBlock(BlockType.WOOD_SHOVEL));
            Register(new ItemBlock(BlockType.WOOD_SWORD));
            Register(new ItemBlock(BlockType.LIGHTER));
            Register(new ItemBlock(BlockType.LIGHTER_ON));

            Console.WriteLine("[BLOCKS] All blocks registered.");
        }

        private static void Register(Block block)
        {
            if (block.Index >= 0 && block.Index < Blocks.Length)
            {
                Blocks[block.Index] = block;
                block.Initialize();
            }
        }

        public static Block GetBlock(BlockType type)
        {
            return Blocks[(int)type];
        }

        public static Block GetBlock(int id)
        {
            if (id < 0 || id >= Blocks.Length) return Blocks[0];
            return Blocks[id];
        }
    }
}