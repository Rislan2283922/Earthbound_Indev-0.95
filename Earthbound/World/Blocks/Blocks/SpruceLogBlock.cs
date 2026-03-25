using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class SpruceLogBlock : Block
    {
        public const int Index = 55;
        public override string DisplayName => "Spruce Log";
        public override string SoundCategory => "wood";
        public override float Hardness => 2.0f;
        public override bool IsFlammable => true;
        public override bool IsTransparent => false;
    }
}