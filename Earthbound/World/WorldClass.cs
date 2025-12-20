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

        public static FastNoiseLite BaseNoise = new FastNoiseLite();
        public static FastNoiseLite WarpNoise = new FastNoiseLite();

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public WorldClass()
        {
            int seed = 1337;
            BaseNoise.SetSeed(seed);
            BaseNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            BaseNoise.SetFrequency(0.005f);
            BaseNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            BaseNoise.SetFractalOctaves(3);

            WarpNoise.SetSeed(seed + 1);
            WarpNoise.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            WarpNoise.SetDomainWarpAmp(30);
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

            for (int i = 0; i < 4; i++) // Скорость генерации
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
            // Перестраиваем все чанки, передавая this (World), чтобы они видели соседей
            foreach (var c in Chunks.Values)
            {
                c.BuildMesh(this);
                c.UploadBuffers();
            }
        }

        public void UpdateChunksAroundPlayer(Vector3 playerPos, int renderDistance)
        {
            int cx = (int)Math.Floor(playerPos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(playerPos.Z / Chunk.SIZE);

            if (chunksToBuildMesh.Count > 0)
            {
                Chunk c = chunksToBuildMesh.Dequeue();
                c.BuildMesh(this); // <-- Честная проверка соседей
                c.UploadBuffers();
            }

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
                        chunksToBuildMesh.Enqueue(c);
                        return;
                    }
                }
            }
        }

        public float GetLoadingProgress() => startGenTotal == 0 ? 0 : (float)startGenCurrent / startGenTotal;

        public bool IsBlockSolid(float x, float y, float z) => GetBlock(new Vector3(x, y, z)) != BlockType.AIR;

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