using OpenTK.Mathematics;

namespace EarthBound.Graphics
{
    public struct TerrainVertex
    {
        public Vector3 Position;
        public Vector3 TexCoord;
        public Vector3 Color;
        public Vector2 Light;

        public static readonly int SizeInBytes = (3 + 3 + 3 + 2) * 4; // 44 байта на вершину
    }
}