using System.Collections.Generic;
using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class FlourItem : Block
    {
        public const int Index = 94;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "Flour";
        public override float DropScale => 0.4f;
        public override float HandScale => 0.8f;
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }
}