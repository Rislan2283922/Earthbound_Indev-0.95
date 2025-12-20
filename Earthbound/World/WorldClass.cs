using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        public static Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();

        public static FastNoiseLite BaseNoise;
        public static FastNoiseLite HillNoise;
        public static FastNoiseLite WarpNoise;

        public const int WORLD_SIZE = 6;

        private int genX = 0;
        private int genZ = 0;
        public int TotalChunks => WORLD_SIZE * WORLD_SIZE;
        public int ChunksGenerated => genX * WORLD_SIZE + genZ;

        static WorldClass()
        {
            int seed = 1337;

            BaseNoise = new FastNoiseLite(seed);
            BaseNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            BaseNoise.SetFrequency(0.005f);

            HillNoise = new FastNoiseLite(seed + 1);
            HillNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            HillNoise.SetFrequency(0.015f);

            WarpNoise = new FastNoiseLite(seed + 2);
            WarpNoise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            WarpNoise.SetDomainWarpAmp(40);
        }

        public static BlockType GetGlobalBlock(Vector3 pos)
        {
            int cx = (int)Math.Floor(pos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(pos.Z / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(chunkCoord) && Chunks[chunkCoord].IsLoaded)
            {
                int lx = (int)pos.X - (cx * Chunk.SIZE);
                int lz = (int)pos.Z - (cz * Chunk.SIZE);
                int ly = (int)pos.Y;

                return Chunks[chunkCoord].GetBlockType(lx, ly, lz);
            }
            return BlockType.AIR;
        }

        public bool GenerateStep()
        {
            if (genX >= WORLD_SIZE) return true;

            Vector2i coord = new Vector2i(genX, genZ);
            Chunk c = new Chunk(coord);
            c.GenerateBlocks();
            Chunks.Add(coord, c);

            genZ++;
            if (genZ >= WORLD_SIZE)
            {
                genZ = 0;
                genX++;
            }
            return false;
        }

        public void BuildAllMeshes()
        {
            foreach (var c in Chunks.Values)
            {
                c.BuildMesh();
                c.UploadBuffers(); // ИСПРАВЛЕНО ЗДЕСЬ
            }
        }

        public void Render(ShaderProgram shader, Camera cam)
        {
            foreach (var c in Chunks.Values)
            {
                c.Render(shader);
            }
        }
    }
}