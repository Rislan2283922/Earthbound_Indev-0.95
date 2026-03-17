using System.Collections.Generic;
using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class FlintItem : Block
    {
        public const int Index = 65;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "Flint";
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }
}