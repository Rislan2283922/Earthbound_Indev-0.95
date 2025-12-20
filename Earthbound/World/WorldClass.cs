using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        // 6x6 World
        public Dictionary<Vector2i, Chunk> chunks = new Dictionary<Vector2i, Chunk>();
        public int renderDistance = 3; // effectively 6x6 centered
        public int Seed = 1337;

        // Noise generators
        public FastNoiseLite baseNoise;
        public FastNoiseLite hillNoise;
        public FastNoiseLite warpNoise;

        public WorldClass()
        {
            SetupNoise();
        }

        private void SetupNoise()
        {
            // 1. Base Terrain
            baseNoise = new FastNoiseLite(Seed);
            baseNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            baseNoise.SetFrequency(0.005f);

            // 2. Hills
            hillNoise = new FastNoiseLite(Seed + 1);
            hillNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            hillNoise.SetFrequency(0.01f);

            // 3. Domain Warp (Make terrain look natural)
            warpNoise = new FastNoiseLite(Seed + 2);
            warpNoise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            warpNoise.SetDomainWarpAmp(30);
        }

        public BlockType GetBlock(Vector3 pos)
        {
            // Calculate which chunk this block belongs to
            int cx = (int)Math.Floor(pos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(pos.Z / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);

            if (chunks.ContainsKey(chunkCoord))
            {
                // Local coordinates
                int lx = (int)pos.X - (cx * Chunk.SIZE);
                int lz = (int)pos.Z - (cz * Chunk.SIZE);
                int ly = (int)pos.Y;

                // Bounds check
                if (lx < 0 || lx >= Chunk.SIZE || lz < 0 || lz >= Chunk.SIZE || ly < 0 || ly >= Chunk.HEIGHT)
                    return BlockType.AIR;

                return chunks[chunkCoord].GetBlockType(lx, ly, lz);
            }
            return BlockType.AIR; // Default to air if unloaded
        }
    }
}