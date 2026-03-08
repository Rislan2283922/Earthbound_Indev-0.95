using OpenTK.Mathematics;
using System.Collections.Generic;
using EarthBound.Graphics.Model;

namespace EarthBound.World.Blocks
{
    public class TomolkaBlock : Block
    {
        public const int Index = 93;
        public override string DisplayName => "Tomolka";
        public override string SoundCategory => "stone";
        public override float Hardness => 1.5f;
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override bool IsModel => true;

        // Fix for magenta particles during digging
        public override int GetTextureLayer(Faces face, byte data)
        {
            return TextureData.TomolkaLayer;
        }

        public override List<AABB> GetBoundingBoxes(byte data)
        {
            // Reduced hitbox size to match the smaller model
            return new List<AABB> { new AABB(new Vector3(-0.15f, -0.5f, -0.15f), new Vector3(0.15f, -0.1f, 0.15f)) };
        }

        public override void GenerateModelVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, List<uint> indices, uint vertexOffset, WorldClass world)
        {
            int texLayer = TextureData.TomolkaLayer;
            int shadowLayer = TextureData.ShadowLayer;

            // Reduced model scale from 0.4f to 0.25f
            ModelCache.LoadModel("assets/models/mortar_and_pestle.glb", 0.25f, new Vector3(0, -0.5f, 0));

            int sun = world.GetSunLight((int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z);
            int blk = world.GetBlockLight((int)worldPos.X, (int)worldPos.Y, (int)worldPos.Z);
            Vector2 light = new Vector2(sun, blk);

            // 1. BAKE THE MODEL ITSELF
            for (int i = 0; i < ModelCache.Vertices.Count; i++)
            {
                verts.Add(ModelCache.Vertices[i] + worldPos);
                uvs.Add(new Vector3(ModelCache.UVs[i].X, ModelCache.UVs[i].Y, texLayer));
                colors.Add(Vector3.One);
                lights.Add(light);
            }

            for (int i = 0; i < ModelCache.Indices.Count; i++)
            {
                indices.Add(ModelCache.Indices[i] + vertexOffset);
            }

            // 2. BAKE THE SHADOW
            uint sOff = (uint)verts.Count;
            float s = 0.2f; // Reduced shadow size
            float sy = -0.49f; // Slightly above ground to prevent Z-fighting

            verts.Add(new Vector3(-s, sy, -s) + worldPos);
            verts.Add(new Vector3(s, sy, -s) + worldPos);
            verts.Add(new Vector3(s, sy, s) + worldPos);
            verts.Add(new Vector3(-s, sy, s) + worldPos);

            uvs.Add(new Vector3(0, 0, shadowLayer));
            uvs.Add(new Vector3(1, 0, shadowLayer));
            uvs.Add(new Vector3(1, 1, shadowLayer));
            uvs.Add(new Vector3(0, 1, shadowLayer));

            for (int i = 0; i < 4; i++) { colors.Add(new Vector3(0.2f)); lights.Add(light); }

            indices.AddRange(new uint[] { sOff, sOff + 1, sOff + 2, sOff + 2, sOff + 3, sOff });
        }

        public override void GenerateItemVertices(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            // Flat icon for inventory
            float s = 0.25f; // Reduced inventory icon size
            int layer = TextureData.TechLayer;
            verts.Add(new Vector3(-s, -s, 0)); verts.Add(new Vector3(s, -s, 0));
            verts.Add(new Vector3(s, s, 0)); verts.Add(new Vector3(-s, s, 0));

            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

            for (int i = 0; i < 4; i++) colors.Add(Vector3.One);
        }
    }
}