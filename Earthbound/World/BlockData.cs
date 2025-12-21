using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    // ИСПРАВЛЕНИЕ: Вернули AIR на место (5-й индекс), новые блоки добавили В КОНЕЦ.
    // DIRT=0, GRASS=1, STONE=2, WATER=3, SAND=4, AIR=5, LOG=6, LEAVES=7
    public enum BlockType { DIRT, GRASS, STONE, WATER, SAND, AIR, LOG, LEAVES }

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
        public static float GetHardness(BlockType type)
        {
            switch (type)
            {
                case BlockType.GRASS: return 0.6f;
                case BlockType.DIRT: return 0.5f;
                case BlockType.SAND: return 0.5f;
                case BlockType.STONE: return 1.5f;
                case BlockType.LOG: return 2.0f;
                case BlockType.LEAVES: return 0.2f;
                default: return 0.0f; // AIR ломается мгновенно (но мы его не бьем)
            }
        }
    }
}