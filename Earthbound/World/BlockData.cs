using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    public enum BlockType { DIRT, GRASS, STONE, WATER, SAND, AIR }
    public enum Faces { FRONT, BACK, LEFT, RIGHT, TOP, BOTTOM }

    public struct FaceData { public List<Vector3> vertices; public List<Vector2> uv; }

    public struct FaceDataRaw
    {
        // Counter-Clockwise (CCW) Order for correct Culling
        public static readonly Dictionary<Faces, List<Vector3>> rawVertexData = new Dictionary<Faces, List<Vector3>>
        {
            {Faces.FRONT, new List<Vector3>() // Z+
            {
                new Vector3(-0.5f, -0.5f, 0.5f), // BL
                new Vector3(0.5f, -0.5f, 0.5f),  // BR
                new Vector3(0.5f, 0.5f, 0.5f),   // TR
                new Vector3(-0.5f, 0.5f, 0.5f),  // TL
            }},
            {Faces.BACK, new List<Vector3>() // Z-
            {
                new Vector3(0.5f, -0.5f, -0.5f), // BR
                new Vector3(-0.5f, -0.5f, -0.5f),// BL
                new Vector3(-0.5f, 0.5f, -0.5f), // TL
                new Vector3(0.5f, 0.5f, -0.5f),  // TR
            }},
            {Faces.LEFT, new List<Vector3>() // X-
            {
                new Vector3(-0.5f, -0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f),
                new Vector3(-0.5f, 0.5f, 0.5f),
                new Vector3(-0.5f, 0.5f, -0.5f),
            }},
            {Faces.RIGHT, new List<Vector3>() // X+
            {
                new Vector3(0.5f, -0.5f, 0.5f),
                new Vector3(0.5f, -0.5f, -0.5f),
                new Vector3(0.5f, 0.5f, -0.5f),
                new Vector3(0.5f, 0.5f, 0.5f),
            }},
            {Faces.TOP, new List<Vector3>() // Y+
            {
                new Vector3(-0.5f, 0.5f, 0.5f),  // BL (relative to top)
                new Vector3(0.5f, 0.5f, 0.5f),   // BR
                new Vector3(0.5f, 0.5f, -0.5f),  // TR
                new Vector3(-0.5f, 0.5f, -0.5f), // TL
            }},
            {Faces.BOTTOM, new List<Vector3>() // Y-
            {
                new Vector3(-0.5f, -0.5f, -0.5f),
                new Vector3(0.5f, -0.5f, -0.5f),
                new Vector3(0.5f, -0.5f, 0.5f),
                new Vector3(-0.5f, -0.5f, 0.5f),
            }},
        };
    }
}