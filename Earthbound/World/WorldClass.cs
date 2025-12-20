using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        public Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();
        private Queue<Vector2i> chunksToGenerate = new Queue<Vector2i>();
        private Queue<Chunk> chunksToBuildMesh = new Queue<Chunk>();

        public static FastNoiseLite TerrainNoise = new FastNoiseLite();
        public static FastNoiseLite BiomeNoise = new FastNoiseLite();
        public static FastNoiseLite RiverNoise = new FastNoiseLite();

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public WorldClass(int seed)
        {
            TerrainNoise.SetSeed(seed);
            TerrainNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            TerrainNoise.SetFrequency(0.005f);

            RiverNoise.SetSeed(seed + 200);
            RiverNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            RiverNoise.SetFrequency(0.004f);
            RiverNoise.SetFractalType(FastNoiseLite.FractalType.Ridged);
        }

        public bool GenerateSpawnArea(int radius)
        {
            if (startGenTotal == 0)
            {
                for (int x = -radius; x <= radius; x++)
                    for (int z = -radius; z <= radius; z++)
                        chunksToGenerate.Enqueue(new Vector2i(x, z));
                startGenTotal = chunksToGenerate.Count;
            }

            for (int i = 0; i < 4; i++)
            {
                if (chunksToGenerate.Count > 0)
                {
                    Vector2i coord = chunksToGenerate.Dequeue();
                    if (!Chunks.ContainsKey(coord))
                    {
                        Chunk c = new Chunk(coord);
                        c.GenerateBlocks();
                        Chunks.Add(coord, c);
                        startGenCurrent++;
                    }
                }
                else return true;
            }
            return false;
        }

        public void BuildAllMeshes()
        {
            foreach (var c in Chunks.Values)
            {
                c.BuildMesh(this);
                c.UploadBuffers();
            }
        }

        // --- FIXED UPDATE LOGIC ---
        public void UpdateChunksAroundPlayer(Vector3 playerPos, int renderDistance)
        {
            int cx = (int)Math.Floor(playerPos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(playerPos.Z / Chunk.SIZE);

            // Mesh Building Queue
            if (chunksToBuildMesh.Count > 0)
            {
                Chunk c = chunksToBuildMesh.Dequeue();
                c.BuildMesh(this);
                c.UploadBuffers();
            }

            // Generate new chunks
            for (int x = cx - renderDistance; x <= cx + renderDistance; x++)
            {
                for (int z = cz - renderDistance; z <= cz + renderDistance; z++)
                {
                    Vector2i coord = new Vector2i(x, z);
                    if (!Chunks.ContainsKey(coord))
                    {
                        Chunk c = new Chunk(coord);
                        c.GenerateBlocks();
                        Chunks[coord] = c;

                        // Queue THIS chunk for mesh build
                        chunksToBuildMesh.Enqueue(c);

                        // --- FIX: Queue NEIGHBORS for rebuild ---
                        // When a new chunk appears, neighbors might need to remove hidden faces
                        QueueUpdate(new Vector2i(x + 1, z));
                        QueueUpdate(new Vector2i(x - 1, z));
                        QueueUpdate(new Vector2i(x, z + 1));
                        QueueUpdate(new Vector2i(x, z - 1));

                        return; // One chunk per frame to avoid lag
                    }
                }
            }
        }

        private void QueueUpdate(Vector2i coord)
        {
            if (Chunks.ContainsKey(coord) && !chunksToBuildMesh.Contains(Chunks[coord]))
            {
                chunksToBuildMesh.Enqueue(Chunks[coord]);
            }
        }

        // ... GetLoadingProgress, IsBlockSolid, IsWater, GetBlock, Render ...
        // (Они не менялись, скопируй если нужно, но в основном коде они те же)

        public float GetLoadingProgress() => startGenTotal == 0 ? 0 : (float)startGenCurrent / startGenTotal;

        public bool IsBlockSolid(float x, float y, float z)
        {
            BlockType t = GetBlock(new Vector3(x, y, z));
            return t != BlockType.AIR && t != BlockType.WATER;
        }

        public bool IsWater(float x, float y, float z)
        {
            return GetBlock(new Vector3(x, y, z)) == BlockType.WATER;
        }

        public BlockType GetBlock(Vector3 pos)
        {
            int cx = (int)Math.Floor(pos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(pos.Z / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);
            if (Chunks.ContainsKey(chunkCoord))
            {
                int lx = (int)pos.X - (cx * Chunk.SIZE);
                int lz = (int)pos.Z - (cz * Chunk.SIZE);
                int ly = (int)Math.Floor(pos.Y);
                return Chunks[chunkCoord].GetBlockType(lx, ly, lz);
            }
            return BlockType.AIR;
        }

        public void Render(ShaderProgram shader)
        {
            foreach (var c in Chunks.Values) c.Render(shader);
        }
    }
}