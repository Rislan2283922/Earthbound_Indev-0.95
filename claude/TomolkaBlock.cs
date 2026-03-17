using OpenTK.Mathematics;
using System.Collections.Generic;
using EarthBound.Graphics.Model;
using EarthBound.Graphics;

namespace EarthBound.World.Blocks
{
    public class TomolkaBlock : Block
    {
        public const int Index = 93;
        public override string DisplayName => "Milstone"; // Переименовали для игрока
        public override string SoundCategory => "stone";
        public override float Hardness => 1.5f;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsModel => true;

        private CachedModel _model;

        public override void Initialize(TextureArray texArray)
        {
            // Загружаем новую модель milstone и УВЕЛИЧИВАЕМ МАСШТАБ до 0.55f (примерно 1.4x)
            _model = ModelCache.LoadModel("assets/models/milstone.glb", 0.55f, new Vector3(0, -0.5f, 0), texArray);
        }

        public override int GetTextureLayer(Faces face, byte data)
        {
            return _model != null ? _model.TextureLayer : TextureData.TomolkaLayer;
        }

        public override List<AABB> GetBoundingBoxes(byte data)
        {
            // Adjusted hitbox to fit the larger scale model
            return new List<AABB> { new AABB(new Vector3(-0.45f, -0.5f, -0.45f), new Vector3(0.45f, 0.15f, 0.45f)) };
        }

        public override void GenerateModelVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, List<uint> indices, uint vertexOffset, WorldClass world)
        {
            if (_model == null) return;

            int texLayer = _model.TextureLayer;

            // Use TechLayer instead of ShadowLayer to avoid missing texture bugs
            int shadowLayer = TextureData.TechLayer;

            int sun = world.GetSunLight((int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z);
            int blk = world.GetBlockLight((int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z);
            Vector2 light = new Vector2(sun, blk);

            for (int i = 0; i < _model.Vertices.Count; i++)
            {
                verts.Add(_model.Vertices[i] + worldPos);
                uvs.Add(new Vector3(_model.UVs[i].X, _model.UVs[i].Y, texLayer));
                colors.Add(Vector3.One);
                lights.Add(light);
            }

            for (int i = 0; i < _model.Indices.Count; i++)
            {
                indices.Add(_model.Indices[i] + vertexOffset);
            }

            uint sOff = (uint)verts.Count;
            float s = 0.45f;
            float sy = -0.49f;

            verts.Add(new Vector3(-s, sy, -s) + worldPos);
            verts.Add(new Vector3(s, sy, -s) + worldPos);
            verts.Add(new Vector3(s, sy, s) + worldPos);
            verts.Add(new Vector3(-s, sy, s) + worldPos);

            uvs.Add(new Vector3(0, 0, shadowLayer)); uvs.Add(new Vector3(1, 0, shadowLayer));
            uvs.Add(new Vector3(1, 1, shadowLayer)); uvs.Add(new Vector3(0, 1, shadowLayer));

            // Set color to very dark to simulate shadow
            for (int i = 0; i < 4; i++) { colors.Add(new Vector3(0.05f)); lights.Add(light); }

            indices.AddRange(new uint[] { sOff, sOff + 1, sOff + 2, sOff + 2, sOff + 3, sOff });
        }

        public override void GenerateItemVertices(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            float s = 0.35f;
            int layer = TextureData.TechLayer;
            verts.Add(new Vector3(-s, -s, 0)); verts.Add(new Vector3(s, -s, 0));
            verts.Add(new Vector3(s, s, 0)); verts.Add(new Vector3(-s, s, 0));
            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) colors.Add(Vector3.One);
        }
    }
}