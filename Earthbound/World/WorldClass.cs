using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        public static Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();

        // Noise Generators
        public static FastNoiseLite BaseNoise = new FastNoiseLite();
        public static FastNoiseLite MountainNoise = new FastNoiseLite();
        public static FastNoiseLite DetailNoise = new FastNoiseLite();
        public static FastNoiseLite WarpNoise = new FastNoiseLite();

        public const int WORLD_SIZE = 12; // 12x12 Chunks
        public int TotalChunks => WORLD_SIZE * WORLD_SIZE;
        public int TotalChunksRoot => WORLD_SIZE;
        public int ChunksGenerated => genIndex;

        private int genIndex = 0;

        public WorldClass()
        {
            int seed = 1337;

            // 1. Base Terrain (Rolling Hills)
            BaseNoise.SetSeed(seed);
            BaseNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            BaseNoise.SetFrequency(0.003f);

            // 2. Mountain Terrain (Jagged)
            MountainNoise.SetSeed(seed + 1);
            MountainNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            MountainNoise.SetFrequency(0.01f);
            MountainNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            MountainNoise.SetFractalOctaves(4);

            // 3. Domain Warp (Twists the terrain)
            WarpNoise.SetSeed(seed + 2);
            WarpNoise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            WarpNoise.SetDomainWarpAmp(30);
            WarpNoise.SetFrequency(0.005f);
        }

        public bool IsBlockSolid(float x, float y, float z)
        {
            return GetGlobalBlock(new Vector3(x, y, z)) != BlockType.AIR;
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

        // Returns true when done
        public bool GenerateStep()
        {
            if (genIndex >= TotalChunks) return true;

            int x = genIndex % WORLD_SIZE;
            int z = genIndex / WORLD_SIZE;
            Vector2i coord = new Vector2i(x, z);

            Chunk c = new Chunk(coord);
            c.GenerateBlocks();
            Chunks[coord] = c;

            genIndex++;
            return false;
        }

        public void ResetGenIndex() { genIndex = 0; }

        public bool BuildMeshStep()
        {
            if (genIndex >= TotalChunks) return true;

            int x = genIndex % WORLD_SIZE;
            int z = genIndex / WORLD_SIZE;
            Vector2i coord = new Vector2i(x, z);

            if (Chunks.ContainsKey(coord))
            {
                Chunks[coord].BuildMesh();
                Chunks[coord].UploadBuffers();
            }

            genIndex++;
            return false;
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