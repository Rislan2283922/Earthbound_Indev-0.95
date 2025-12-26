using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World
{
    public enum BlockType
    {
        AIR,
        DIRT, GRASS, STONE, COBBLESTONE,
        LOG, LEAVES, PLANKS,
        BEDROCK, GRAVEL, SAND, SANDSTONE,
        WATER, LAVA, ICE, SNOW, SNOW_LAYER,
        GOLD_ORE, IRON_ORE, COAL_ORE, DIAMOND_ORE,
        GLASS, SPONGE, MOSSY_COBBLE, OBSIDIAN, BRICKS,
        TNT, BOOKSHELF, WORKBENCH, FURNACE,
        DEAD_BUSH, FLOWER_RED, FLOWER_YELLOW, MUSHROOM_RED, MUSHROOM_BROWN,
        STICK, WOOD_SWORD, WOOD_PICKAXE, WOOD_SHOVEL, WOOD_AXE,
        FIRE, LIGHTER, LIGHTER_ON
    }

    public enum Faces { FRONT, BACK, LEFT, RIGHT, TOP, BOTTOM }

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

    public struct AABB
    {
        public Vector3 Min;
        public Vector3 Max;
        public AABB(Vector3 min, Vector3 max) { Min = min; Max = max; }
    }
}