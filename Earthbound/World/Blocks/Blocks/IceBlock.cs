using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class IceBlock : Block
    {
        public const int Index = 14;

        public override string DisplayName => "Ice";
        public override string SoundCategory => "ice";
        public override float Hardness => 0.5f;
        public override bool IsFlammable => false;
        public override int LightEmission => 0;
        public override bool IsTransparent => true;
        protected override bool ShouldDrawFace(Block neighbor)
        {
            // Не рисуем стенку только если соседний блок ТОЖЕ лед (чтобы лед сливался в один каток)
            if (neighbor.BlockID == this.BlockID) return false;

            // Во ВСЕХ остальных случаях (земля, вода, воздух) - РИСУЕМ грань!
            return true;
        }
    }
}