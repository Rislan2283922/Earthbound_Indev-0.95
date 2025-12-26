using OpenTK.Mathematics;
using System.Collections.Generic;
using EarthBound.Graphics;

namespace EarthBound.World.Blocks
{
    public abstract class Block
    {
        public int Index;

        // -- Properties --
        public virtual bool IsSolid => true;
        public virtual bool IsTransparent => false;
        public virtual int LightEmission => 0;
        public virtual float Hardness => 1.0f;
        public virtual string DisplayName => "Unknown Block";
        public virtual bool IsFlammable => false;
        public virtual string SoundCategory => "stone";
        public virtual string Description => ""; // Описание для инвентаря

        // New helpers to replace BlockStats
        public virtual bool IsItem => false; // Является ли это предметом (палка, меч)
        public virtual int Opacity => IsTransparent ? 0 : 15; // Сколько света блокирует

        // -- Initialization --
        public virtual void Initialize() { }

        // -- Geometry Generation --
        public virtual void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos,
            List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
            WorldClass world)
        {
            CheckFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world);
        }

        // -- Collision --
        public virtual AABB GetBoundingBox(byte data)
        {
            if (!IsSolid) return new AABB(Vector3.Zero, Vector3.Zero);
            return new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f));
        }

        // -- Textures --
        public virtual int GetTextureLayer(Faces face, byte data)
        {
            if (TextureData.BlockLayerIndices.ContainsKey((BlockType)Index))
            {
                if (TextureData.BlockLayerIndices[(BlockType)Index].ContainsKey(face))
                    return TextureData.BlockLayerIndices[(BlockType)Index][face];
            }
            return 0;
        }

        // -- Helpers --
        protected void CheckFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i neighborOffset,
            List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
            Chunk chunk, WorldClass world)
        {
            int nx = localPos.X + neighborOffset.X;
            int ny = localPos.Y + neighborOffset.Y;
            int nz = localPos.Z + neighborOffset.Z;

            Block neighborBlock;

            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
            {
                var data = chunk.GetChunkBlockData(nx, ny, nz);
                neighborBlock = BlocksManager.GetBlock(data.Type);
            }
            else
            {
                Vector3 nWorldPos = worldPos + new Vector3(neighborOffset.X, neighborOffset.Y, neighborOffset.Z);
                BlockType nt = world.GetBlock(nWorldPos);
                neighborBlock = BlocksManager.GetBlock(nt);
            }

            if (ShouldDrawFace(neighborBlock))
            {
                AddFaceGeometry(face, worldPos, verts, uvs, colors, lights, chunk, localPos, world, neighborOffset);
            }
        }

        protected virtual bool ShouldDrawFace(Block neighbor)
        {
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }

        protected virtual void AddFaceGeometry(Faces face, Vector3 wPos,
            List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
            Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            var rawVertices = FaceDataRaw.rawVertexData[face];
            int layer = GetTextureLayer(face, 0);

            int sunL = 15, blockL = 0;
            Vector3i nPos = new Vector3i(localPos.X + nOff.X, localPos.Y + nOff.Y, localPos.Z + nOff.Z);

            if (nPos.X >= 0 && nPos.X < Chunk.SIZE && nPos.Y >= 0 && nPos.Y < Chunk.HEIGHT && nPos.Z >= 0 && nPos.Z < Chunk.SIZE)
            {
                sunL = chunk.GetSunLight(nPos.X, nPos.Y, nPos.Z);
                blockL = chunk.GetBlockLight(nPos.X, nPos.Y, nPos.Z);
            }
            else
            {
                Vector3 gw = wPos + new Vector3(nOff.X, nOff.Y, nOff.Z);
                sunL = world.GetSunLight((int)gw.X, (int)gw.Y, (int)gw.Z);
                blockL = world.GetBlockLight((int)gw.X, (int)gw.Y, (int)gw.Z);
            }

            if (LightEmission > 0) blockL = 15;

            Vector3 color = Vector3.One;
            if (face == Faces.BOTTOM) color *= 0.5f;
            else if (face != Faces.TOP) color *= 0.8f;

            foreach (var v in rawVertices) verts.Add(v + wPos);

            uvs.Add(new Vector3(0, 0, layer));
            uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer));
            uvs.Add(new Vector3(0, 1, layer));

            for (int i = 0; i < 4; i++)
            {
                colors.Add(color);
                lights.Add(new Vector2(sunL, blockL));
            }
        }
    }
}