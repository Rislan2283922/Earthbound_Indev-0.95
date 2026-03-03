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

        // ВАЖНО: Делаем их "непрозрачными" для движка генерации,
        // чтобы он вырезал внутренние грани и давал буст ФПС!
        public override bool IsSolid => true;
        public override bool IsTransparent => false;

        public override int LightEmission => 0;

        // Но при этом разрешаем свету проходить сквозь них! (Тень под деревом будет мягкой)
        public override int Opacity => 3;
    }
}