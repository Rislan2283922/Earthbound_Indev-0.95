using System.Collections.Generic;
using OpenTK.Mathematics;

namespace EarthBound.World.Blocks
{
    public class WheatSeedItem : Block
    {
        public const int Index = 91;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "Wheat Seeds";

        // КРАСИВЫЕ РАЗМЕРЫ ДЛЯ СЕМЕЧКИ
        public override float DropScale => 0.25f; // Маленькое на земле
        public override float HandScale => 0.6f;  // Аккуратное в руке
        public override float UIScale => 0.8f;    // Чуть меньше в слоте

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }

    public class WheatEarItem : Block
    {
        public const int Index = 92;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsItem => true;
        public override string DisplayName => "Wheat Ear";

        // КРАСИВЫЕ РАЗМЕРЫ И НАКЛОН ДЛЯ КОЛОСКА
        public override float DropScale => 0.4f;  // На земле как палка
        public override float HandScale => 0.8f;  // В руке нормальный размер
        public override float HandRotationZ => 35.0f; // СИЛЬНО наклоняем влево, как меч/палку!
        public override float UIScale => 0.7f;    // Чтобы не вылезал за края слота

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }
}