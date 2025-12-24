using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World
{
    // IMPORTANT: The order of the first blocks MUST NOT BE CHANGED to preserve saves!
    public enum BlockType
    {
        DIRT, // 0
        GRASS, // 1
        STONE, // 2
        WATER, // 3
        SAND, // 4
        AIR, // 5
        LOG, // 6
        LEAVES, // 7
        LAVA,
        PLANKS, BRICKS, COBBLESTONE, BEDROCK, GRAVEL,
        GOLD_ORE, IRON_ORE, COAL_ORE, DIAMOND_ORE,
        GLASS, SPONGE, SANDSTONE, MOSSY_COBBLE, OBSIDIAN,
        TNT, BOOKSHELF, WORKBENCH, FURNACE, DEAD_BUSH,

        // --- NEW ITEMS (TOOLS) ---
        STICK,
        WOOD_SWORD,
        WOOD_PICKAXE,
        WOOD_SHOVEL,
        WOOD_AXE
    }

    public enum Faces { FRONT, BACK, LEFT, RIGHT, TOP, BOTTOM }

    public struct FaceData { public List<Vector3> vertices; public List<Vector2> uv; }

    public struct FaceDataRaw
    {
        public static readonly Dictionary<Faces, List<Vector3>> rawVertexData = new Dictionary<Faces, List<Vector3>>
        {
            {Faces.FRONT, new List<Vector3>() { new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f) }},
            {Faces.BACK, new List<Vector3>() { new Vector3(0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f) }},
            {Faces.LEFT, new List<Vector3>() { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, -0.5f) }},
            {Faces.RIGHT, new List<Vector3>() { new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f) }},
            {Faces.TOP, new List<Vector3>() { new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f) }},
            {Faces.BOTTOM, new List<Vector3>() { new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f) }},
        };
    }

    public static class BlockStats
    {
        public static string GetSoundCategory(BlockType type)
        {
            switch (type)
            {
                case BlockType.GRASS:
                case BlockType.DIRT:
                case BlockType.LEAVES:
                case BlockType.DEAD_BUSH:
                case BlockType.SPONGE:
                    return "grass";

                case BlockType.STONE:
                case BlockType.COBBLESTONE:
                case BlockType.BRICKS:
                case BlockType.MOSSY_COBBLE:
                case BlockType.FURNACE:
                case BlockType.OBSIDIAN:
                case BlockType.BEDROCK:
                case BlockType.SANDSTONE:
                    return "tile";

                case BlockType.GRAVEL:
                case BlockType.SAND:
                    return "gravel";

                case BlockType.PLANKS:
                case BlockType.LOG:
                case BlockType.WORKBENCH:
                case BlockType.BOOKSHELF:
                case BlockType.TNT:
                    return "wood";

                case BlockType.GOLD_ORE:
                case BlockType.IRON_ORE:
                case BlockType.COAL_ORE:
                case BlockType.DIAMOND_ORE:
                case BlockType.GLASS:
                    return "metal";

                case BlockType.WATER:
                case BlockType.LAVA:
                    return "water";

                default:
                    return "grass";
            }
        }

        public static float GetHardness(BlockType type)
        {
            switch (type)
            {
                case BlockType.BEDROCK: return -1.0f;
                case BlockType.OBSIDIAN: return 10.0f;
                case BlockType.LEAVES:
                case BlockType.DEAD_BUSH: return 0.2f;
                case BlockType.GLASS: return 0.3f;
                case BlockType.GRASS: return 0.6f;
                case BlockType.DIRT:
                case BlockType.SAND:
                case BlockType.GRAVEL: return 0.5f;
                case BlockType.PLANKS:
                case BlockType.BOOKSHELF:
                case BlockType.TNT: return 2.0f;
                case BlockType.LOG:
                case BlockType.WORKBENCH: return 2.5f;
                case BlockType.STONE:
                case BlockType.COBBLESTONE:
                case BlockType.SANDSTONE:
                case BlockType.MOSSY_COBBLE:
                case BlockType.BRICKS:
                case BlockType.FURNACE: return 1.5f;
                case BlockType.IRON_ORE:
                case BlockType.DIAMOND_ORE:
                case BlockType.GOLD_ORE:
                case BlockType.COAL_ORE: return 3.0f;
                default: return 0.0f;
            }
        }

        // --- NEW: Calculate mining speed based on tool ---
        public static float GetMiningSpeed(BlockType tool, BlockType target)
        {
            float baseSpeed = 1.0f;

            // Wooden Tools Multiplier
            float woodMult = 3.0f;

            switch (tool)
            {
                case BlockType.WOOD_PICKAXE:
                    if (target == BlockType.STONE || target == BlockType.COBBLESTONE ||
                        target == BlockType.MOSSY_COBBLE || target == BlockType.BRICKS ||
                        target == BlockType.FURNACE || target == BlockType.OBSIDIAN ||
                        target == BlockType.IRON_ORE || target == BlockType.GOLD_ORE ||
                        target == BlockType.COAL_ORE || target == BlockType.DIAMOND_ORE ||
                        target == BlockType.SANDSTONE || target == BlockType.BEDROCK)
                    {
                        return woodMult;
                    }
                    break;

                case BlockType.WOOD_AXE:
                    if (target == BlockType.LOG || target == BlockType.PLANKS ||
                        target == BlockType.WORKBENCH || target == BlockType.BOOKSHELF ||
                        target == BlockType.TNT || target == BlockType.LEAVES) // Axe breaks leaves faster too
                    {
                        return woodMult;
                    }
                    break;

                case BlockType.WOOD_SHOVEL:
                    if (target == BlockType.DIRT || target == BlockType.GRASS ||
                        target == BlockType.SAND || target == BlockType.GRAVEL)
                    {
                        return woodMult;
                    }
                    break;

                case BlockType.WOOD_SWORD:
                    // Swords break leaves/webs faster (generic logic)
                    if (target == BlockType.LEAVES) return 2.0f;
                    break;
            }

            return baseSpeed;
        }

        public static bool IsItem(BlockType type)
        {
            return type == BlockType.STICK || type == BlockType.WOOD_SWORD ||
                   type == BlockType.WOOD_PICKAXE || type == BlockType.WOOD_SHOVEL ||
                   type == BlockType.WOOD_AXE;
        }
    }
}