using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class SpruceLeavesBlock : Block
    {
        public const int Index = 56;
        public override string DisplayName => "Spruce Leaves";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.2f;
        public override bool IsFlammable => true;
        public override bool IsSolid => true;
        public override bool IsTransparent => false;
        public override int Opacity => 3;

        protected override void AddFaceGeometry(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            base.AddFaceGeometry(face, wPos, verts, uvs, colors, lights, chunk, localPos, world, nOff);

            // Делаем хвою светлее и приятнее
            Vector3 baseTint = new Vector3(0.45f, 0.65f, 0.5f);
            Vector3 biomeTint = world.GetBiomeColor(wPos.X, wPos.Z);
            Vector3 finalTint = Vector3.Lerp(baseTint, biomeTint, 0.4f); // 40% биома, 60% хвои

            for (int i = 1; i <= 4; i++) colors[colors.Count - i] *= finalTint;
        }
    }
}