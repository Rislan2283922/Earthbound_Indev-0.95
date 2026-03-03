using System;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class LeavesBlock : Block
    {
        public const int Index = 6;

        public override string DisplayName => "Leaves";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.2f;
        public override bool IsFlammable => true;
        public override int LightEmission => 0;

        // Делаем полупрозрачными для движка
        public override bool IsTransparent => true;
        public override bool IsSolid => true;

        // Листва должна пропускать свет!
        public override int Opacity => 3;

        // Не рисуем внутренние грани листвы для огромного буста FPS
        protected override bool ShouldDrawFace(Block neighbor)
        {
            if (neighbor.BlockID == this.BlockID) return false;
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }
    }
}