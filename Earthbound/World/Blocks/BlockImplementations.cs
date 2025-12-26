using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using EarthBound.Graphics;

namespace EarthBound.World.Blocks
{
    // --- AIR ---
    public class AirBlock : Block
    {
        public AirBlock() { Index = (int)BlockType.AIR; }
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        // Generates no geometry
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }

    // --- GENERIC SOLID BLOCK ---
    public class StandardCubeBlock : Block
    {
        private string _name;
        private string _sound;
        private float _hardness;
        private bool _flammable;

        public StandardCubeBlock(BlockType type, string name, string sound, float hardness, bool flammable = false)
        {
            Index = (int)type;
            _name = name;
            _sound = sound;
            _hardness = hardness;
            _flammable = flammable;
        }

        public override string DisplayName => _name;
        public override string SoundCategory => _sound;
        public override float Hardness => _hardness;
        public override bool IsFlammable => _flammable;
        public override int LightEmission => (Index == (int)BlockType.FURNACE || Index == (int)BlockType.LIGHTER_ON) ? 13 : 0;
    }

    // --- ITEM BLOCK (Tools) ---
    public class ItemBlock : Block
    {
        public ItemBlock(BlockType type) { Index = (int)type; }
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world) { }
    }

    // --- LEAVES ---
    public class LeavesBlock : Block
    {
        public LeavesBlock() { Index = (int)BlockType.LEAVES; }
        public override bool IsTransparent => true; // For fancy graphics
        public override string SoundCategory => "grass";
        public override float Hardness => 0.2f;
        public override bool IsFlammable => true;

        protected override void AddFaceGeometry(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            base.AddFaceGeometry(face, wPos, verts, uvs, colors, lights, chunk, localPos, world, nOff);
            // Apply Biome Tint
            Vector3 tint = world.GetBiomeColor(wPos.X, wPos.Z);
            for (int i = 1; i <= 4; i++) colors[colors.Count - i] *= tint;
        }
    }

    // --- GLASS ---
    public class GlassBlock : Block
    {
        public GlassBlock() { Index = (int)BlockType.GLASS; }
        public override bool IsTransparent => true;
        public override string SoundCategory => "metal";
        public override float Hardness => 0.3f;
    }

    // --- SNOW BLOCK ---
    public class SnowBlock : Block
    {
        public SnowBlock() { Index = (int)BlockType.SNOW; }
        public override string SoundCategory => "snow";
        public override float Hardness => 0.2f;
    }

    // --- ICE BLOCK ---
    public class IceBlock : Block
    {
        public IceBlock() { Index = (int)BlockType.ICE; }
        public override bool IsTransparent => true;
        public override string SoundCategory => "ice";
        public override float Hardness => 0.5f;
    }

    // --- GRASS ---
    public class GrassBlock : Block
    {
        public GrassBlock() { Index = (int)BlockType.GRASS; }
        public override string SoundCategory => "grass";
        public override float Hardness => 0.6f;

        protected override void AddFaceGeometry(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            base.AddFaceGeometry(face, wPos, verts, uvs, colors, lights, chunk, localPos, world, nOff);

            // Tint logic
            Vector3 tint = Vector3.One;
            if (face == Faces.TOP) tint = world.GetBiomeColor(wPos.X, wPos.Z);
            else if (face != Faces.BOTTOM)
            {
                // Check if snowy
                BiomeType b = world.GetBiome(world.TemperatureNoise.GetNoise(wPos.X, wPos.Z), 0, 0);
                if (b == BiomeType.SNOWY_PLAINS || b == BiomeType.SNOWY_FOREST)
                {
                    // If snowy, side texture is white snow (handled by TextureData usually, but here we assume standard grass side)
                    // In a real engine we'd change the texture layer here.
                    tint = Vector3.One;
                }
                else
                {
                    tint = world.GetBiomeColor(wPos.X, wPos.Z) * 0.85f;
                }
            }

            if (face == Faces.BOTTOM) tint = new Vector3(0.5f);

            for (int i = 1; i <= 4; i++) colors[colors.Count - i] = tint;
        }
    }

    // --- SNOW LAYER ---
    public class SnowLayerBlock : Block
    {
        public SnowLayerBlock() { Index = (int)BlockType.SNOW_LAYER; }
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string SoundCategory => "snow";
        public override float Hardness => 0.1f;

        public override AABB GetBoundingBox(byte data)
        {
            int layers = (data & 7) + 1;
            float h = layers * 0.125f;
            return new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f + h, 0.5f));
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            ChunkBlock me = chunk.GetChunkBlockData(localPos.X, localPos.Y, localPos.Z);
            float height = ((me.Data & 7) + 1) * 0.125f;

            // Draw Top
            AddFacePartial(Faces.TOP, worldPos, verts, uvs, colors, lights, chunk, localPos, world, new Vector3i(0, 1, 0), height);

            // Draw Sides (only if neighbor is not full solid)
            CheckFacePartial(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world, height);
            CheckFacePartial(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world, height);
            CheckFacePartial(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world, height);
            CheckFacePartial(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world, height);

            // Bottom
            CheckFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world);
        }

        private void CheckFacePartial(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i off, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float height)
        {
            // Simple check: draw side if neighbor is air
            int nx = localPos.X + off.X, ny = localPos.Y + off.Y, nz = localPos.Z + off.Z;
            BlockType neighborType;
            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
                neighborType = chunk.GetChunkBlockData(nx, ny, nz).Type;
            else neighborType = world.GetBlock(worldPos + new Vector3(off.X, off.Y, off.Z));

            if (!BlocksManager.GetBlock(neighborType).IsSolid)
            {
                AddFacePartial(face, worldPos, verts, uvs, colors, lights, chunk, localPos, world, off, height);
            }
        }

        private void AddFacePartial(Faces face, Vector3 wPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff, float height)
        {
            var raw = FaceDataRaw.rawVertexData[face];
            int layer = GetTextureLayer(face, 0);

            // Lighting logic same as standard
            int sunL = 15, blockL = 0;
            Vector3 nw = wPos + new Vector3(nOff.X, nOff.Y, nOff.Z);
            sunL = world.GetSunLight((int)nw.X, (int)nw.Y, (int)nw.Z);
            blockL = world.GetBlockLight((int)nw.X, (int)nw.Y, (int)nw.Z);

            Vector3 color = Vector3.One;

            foreach (var v in raw)
            {
                float vy = v.Y;
                // If top vertex, clamp to height. If bottom (-0.5), keep it.
                if (vy > 0) vy = -0.5f + height;
                verts.Add(new Vector3(v.X, vy, v.Z) + wPos);
            }

            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

            for (int i = 0; i < 4; i++) { colors.Add(color); lights.Add(new Vector2(sunL, blockL)); }
        }
    }

    // --- FLUIDS (WATER/LAVA) ---
    public class FluidBlock : Block
    {
        public FluidBlock(BlockType type) { Index = (int)type; }
        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string SoundCategory => "water";
        public override float Hardness => 100.0f;
        public override int LightEmission => (Index == (int)BlockType.LAVA) ? 15 : 0;

        protected override bool ShouldDrawFace(Block neighbor)
        {
            // Do not draw water against water
            if (neighbor.Index == Index) return false;
            // Draw against air, plants, glass
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            // Fluid height logic
            ChunkBlock me = chunk.GetChunkBlockData(localPos.X, localPos.Y, localPos.Z);
            float drop = 0.0f;
            // Data 0 = Full source. Data 1-7 = flowing (lower). 8 = Falling column (full)
            if (me.Data > 0 && me.Data < 8)
            {
                drop = me.Data * 0.1f; // Simple drop calc
            }

            // Generate faces with lowered top vertices
            CheckFluidFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckFluidFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world, drop);
        }

        private void CheckFluidFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i off, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float drop)
        {
            // Neighbor check
            int nx = localPos.X + off.X;
            int ny = localPos.Y + off.Y;
            int nz = localPos.Z + off.Z;
            BlockType nt;
            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
                nt = chunk.GetChunkBlockData(nx, ny, nz).Type;
            else
                nt = world.GetBlock(worldPos + new Vector3(off.X, off.Y, off.Z));

            // Only draw if neighbor is NOT same fluid
            if (nt != (BlockType)Index && (BlocksManager.GetBlock(nt).IsTransparent || !BlocksManager.GetBlock(nt).IsSolid))
            {
                var raw = FaceDataRaw.rawVertexData[face];
                int layer = GetTextureLayer(face, 0);

                // Tint for water
                Vector3 tint = (Index == (int)BlockType.WATER) ? new Vector3(0.3f, 0.5f, 0.9f) : Vector3.One;

                // Lighting
                Vector3 nw = worldPos + new Vector3(off.X, off.Y, off.Z);
                int sunL = world.GetSunLight((int)nw.X, (int)nw.Y, (int)nw.Z);
                int blockL = world.GetBlockLight((int)nw.X, (int)nw.Y, (int)nw.Z);
                if (Index == (int)BlockType.LAVA) blockL = 15;

                foreach (var v in raw)
                {
                    float vy = v.Y;
                    // Lower the top vertices
                    if (vy > 0) vy -= drop;
                    verts.Add(new Vector3(v.X, vy, v.Z) + worldPos);
                }

                uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
                uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

                for (int i = 0; i < 4; i++) { colors.Add(tint); lights.Add(new Vector2(sunL, blockL)); }
            }
        }
    }

    // --- CROSS PLANTS (Flowers) ---
    public class CrossPlantBlock : Block
    {
        private string _name;
        public CrossPlantBlock(BlockType type, string name)
        {
            Index = (int)type;
            _name = name;
        }

        public override bool IsSolid => false;
        public override bool IsTransparent => true;
        public override string DisplayName => _name;
        public override string SoundCategory => "grass";
        public override float Hardness => 0.0f;
        public override int LightEmission => (Index == (int)BlockType.FIRE) ? 15 : 0;

        public override AABB GetBoundingBox(byte data)
        {
            return new AABB(new Vector3(-0.2f, -0.5f, -0.2f), new Vector3(0.2f, 0.1f, 0.2f));
        }

        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            int layer = GetTextureLayer(Faces.FRONT, 0);
            int sunL = chunk.GetSunLight(localPos.X, localPos.Y, localPos.Z);
            int blockL = chunk.GetBlockLight(localPos.X, localPos.Y, localPos.Z);
            if (LightEmission > 0) blockL = 15;

            Vector3 center = worldPos;
            float off = 0.35f; // Size of cross

            // Two diagonal quads
            // 1.
            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, -off),
                center + new Vector3(off, -0.5f, off),
                center + new Vector3(off, 0.5f, off),
                center + new Vector3(-off, 0.5f, -off),
                layer, Vector3.One, new Vector2(sunL, blockL));

            // 2.
            AddQuad(verts, uvs, colors, lights,
                center + new Vector3(-off, -0.5f, off),
                center + new Vector3(off, -0.5f, -off),
                center + new Vector3(off, 0.5f, -off),
                center + new Vector3(-off, 0.5f, off),
                layer, Vector3.One, new Vector2(sunL, blockL));
        }

        private void AddQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, List<Vector2> l, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer, Vector3 col, Vector2 light)
        {
            // Front face
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            uv.Add(new Vector3(0, 0, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }

            // Back face (so it's visible from both sides)
            v.Add(p4); v.Add(p3); v.Add(p2); v.Add(p1);
            uv.Add(new Vector3(0, 1, layer)); uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(1, 0, layer)); uv.Add(new Vector3(0, 0, layer));
            for (int i = 0; i < 4; i++) { c.Add(col); l.Add(light); }
        }
    }
}