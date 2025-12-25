using OpenTK.Mathematics;
using System.Collections.Generic;
namespace EarthBound.World
{
    public enum BlockType
    {
        DIRT, GRASS, STONE, WATER, SAND, AIR, LOG, LEAVES, LAVA,
        PLANKS, BRICKS, COBBLESTONE, BEDROCK, GRAVEL,
        GOLD_ORE, IRON_ORE, COAL_ORE, DIAMOND_ORE,
        GLASS, SPONGE, SANDSTONE, MOSSY_COBBLE, OBSIDIAN,
        TNT, BOOKSHELF, WORKBENCH, FURNACE, DEAD_BUSH,
        STICK, WOOD_SWORD, WOOD_PICKAXE, WOOD_SHOVEL, WOOD_AXE,
        FIRE, LIGHTER, LIGHTER_ON
    }
    public enum Faces { FRONT, BACK, LEFT, RIGHT, TOP, BOTTOM }

    // Updated FaceData to use Vector3 for UV (U, V, Layer)
    public struct FaceData { public List<Vector3> vertices; public List<Vector3> uv; }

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
        public static string GetName(BlockType type)
        {
            switch (type)
            {
                case BlockType.WOOD_PICKAXE: return "Wooden Pickaxe";
                case BlockType.WOOD_AXE: return "Wooden Axe";
                case BlockType.WOOD_SHOVEL: return "Wooden Shovel";
                case BlockType.WOOD_SWORD: return "Wooden Sword";
                case BlockType.STICK: return "Stick";
                case BlockType.WORKBENCH: return "Crafting Table";
                case BlockType.LOG: return "Oak Log";
                case BlockType.PLANKS: return "Oak Planks";
                case BlockType.COBBLESTONE: return "Cobblestone";
                case BlockType.STONE: return "Stone";
                case BlockType.GRASS: return "Grass Block";
                case BlockType.DIRT: return "Dirt";
                case BlockType.FIRE: return "Fire";
                case BlockType.LIGHTER: return "Lighter (Closed)";
                case BlockType.LIGHTER_ON: return "Lighter (Open)";
                default: return type.ToString().Replace('_', ' ');
            }
        }
        // Returns opacity (0 = transparent, 15 = solid)
        public static int GetOpacity(BlockType type)
        {
            switch (type)
            {
                case BlockType.AIR:
                case BlockType.GLASS: // Стекло пропускает свет полностью (или поставь 1 для легкой тени)
                case BlockType.DEAD_BUSH:
                case BlockType.FIRE:
                case BlockType.LIGHTER:
                case BlockType.LIGHTER_ON:
                    return 0;

                case BlockType.LEAVES: // <--- ИЗМЕНЕНО: Листья теперь задерживают свет (ТЕНИ ПОД ДЕРЕВЬЯМИ)
                    return 2;

                case BlockType.WATER: // Вода мутная, свет тухнет быстрее
                case BlockType.LAVA:
                    return 2;

                default:
                    return 15; // Твердые блоки полностью блокируют свет
            }
        }


        // Returns light emission level (0-15)
        public static int GetLightEmission(BlockType type)
        {
            switch (type)
            {
                case BlockType.LAVA: return 15;
                case BlockType.FIRE: return 15;
                case BlockType.LIGHTER_ON: return 12;
                case BlockType.FURNACE: return 13; // Example: active furnace
                default: return 0;
            }
        }
        public static string GetDescription(BlockType type)
        {
            switch (type)
            {
                // Tools
                case BlockType.WOOD_PICKAXE: return "A humble start.\nSmash rocks efficiently.";
                case BlockType.WOOD_AXE: return "Timber!\nChops wood with ease.";
                case BlockType.WOOD_SHOVEL: return "For digging holes\nand burying secrets.";
                case BlockType.WOOD_SWORD: return "Pointy end goes\ninto the bad guys.";
                case BlockType.STICK: return "Just a stick.\nNot a steak.";
                case BlockType.LIGHTER: return "Portable fire source.\nLMB to Open.";
                case BlockType.LIGHTER_ON: return "Ready to burn!\nRMB on Wood/TNT.";

                // Blocks
                case BlockType.WORKBENCH: return "Where the magic happens.\nCraft new items here.";
                case BlockType.FURNACE: return "Smelt ores and\ncook food. Hot!";
                case BlockType.TNT: return "Boom box.\nHandle with caution.";
                case BlockType.BOOKSHELF: return "Knowledge is power.\nOr decoration.";
                case BlockType.SPONGE: return "Thirsty block.\nSoaks up water.";

                // Natural
                case BlockType.LOG: return "Sturdy oak wood.\nFlammable.";
                case BlockType.LEAVES: return "Crunchy green foliage.\nDisappears without wood.";
                case BlockType.GRASS: return "The green carpet\nof the world.";
                case BlockType.DIRT: return "Just dirt.\nDon't expect much.";
                case BlockType.STONE: return "Solid as a rock.\nBecause it is one.";
                case BlockType.COBBLESTONE: return "Messy rocks stuck together.\nGood for castles.";
                case BlockType.MOSSY_COBBLE: return "Cobblestone that needs\na shave.";
                case BlockType.BEDROCK: return "The unbreakable foundation.\nDon't even try.";
                case BlockType.OBSIDIAN: return "Dark, hard, and magical.\nNeeds diamond to break.";
                case BlockType.GRAVEL: return "Annoying gritty stones.\nFalls on your head.";
                case BlockType.SAND: return "Coarse, rough, and\ngets everywhere.";
                case BlockType.SANDSTONE: return "Compressed sands of time.";

                // Ores
                case BlockType.GOLD_ORE: return "Shiny but soft.\nOooh, sparkly!";
                case BlockType.IRON_ORE: return "Industrial strength metal.\nSmelt to use.";
                case BlockType.COAL_ORE: return "Fossilized fuel.\nKeeps the lights on.";
                case BlockType.DIAMOND_ORE: return "A girl's best friend.\nAnd a miner's too.";

                // Liquids / Misc
                case BlockType.WATER: return "Stay hydrated.\nOr drown.";
                case BlockType.LAVA: return "Forbidden orange juice.\nHot hot hot!";
                case BlockType.FIRE: return "Ouch! It burns!";
                case BlockType.GLASS: return "Invisible wall.\nDon't throw stones.";
                case BlockType.DEAD_BUSH: return "It's dead, Jim.";

                default: return "A mysterious block.\nWhat does it do?";
            }
        }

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
                case BlockType.LIGHTER:
                case BlockType.LIGHTER_ON:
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
                case BlockType.DEAD_BUSH:
                case BlockType.FIRE: return 0.0f;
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

        public static float GetMiningSpeed(BlockType tool, BlockType target)
        {
            float baseSpeed = 1.0f;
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
                        target == BlockType.TNT || target == BlockType.LEAVES)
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
                    if (target == BlockType.LEAVES) return 2.0f;
                    break;
            }
            return baseSpeed;
        }

        public static bool IsFlammable(BlockType type)
        {
            return type == BlockType.LOG || type == BlockType.PLANKS ||
                   type == BlockType.LEAVES || type == BlockType.BOOKSHELF ||
                   type == BlockType.WORKBENCH || type == BlockType.TNT;
        }

        public static bool IsItem(BlockType type)
        {
            return type == BlockType.STICK || type == BlockType.WOOD_SWORD ||
                   type == BlockType.WOOD_PICKAXE || type == BlockType.WOOD_SHOVEL ||
                   type == BlockType.WOOD_AXE || type == BlockType.LIGHTER || type == BlockType.LIGHTER_ON;
        }
    }
}