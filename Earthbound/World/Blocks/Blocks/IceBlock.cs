using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class IceBlock : Block
    {
        public const int Index = 14;

        public override string DisplayName => "Ice";
        public override string SoundCategory => "glass";
        public override float Hardness => 0.5f;
        public override bool IsFlammable => false;
        public override int LightEmission => 0;

        // Лед прозрачный и твердый
        public override bool IsTransparent => true;
        public override bool IsSolid => true;
        public override int Opacity => 2;

        protected override bool ShouldDrawFace(Block neighbor)
        {
            if (neighbor.BlockID == this.BlockID) return false;
            if (neighbor is WaterBlock) return false; // не рисуем грань рядом с водой
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }
    }
}