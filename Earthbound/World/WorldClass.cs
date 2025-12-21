using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        public Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();
        private Queue<Vector2i> chunksToGenerate = new Queue<Vector2i>();
        private Queue<Chunk> chunksToBuildMesh = new Queue<Chunk>();

        public FastNoiseLite TerrainNoise;
        public FastNoiseLite BiomeNoise;
        public FastNoiseLite RiverNoise;

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public List<ItemEntity> ItemEntities = new List<ItemEntity>();

        public WorldClass(int seed)
        {
            TerrainNoise = new FastNoiseLite();
            BiomeNoise = new FastNoiseLite();
            RiverNoise = new FastNoiseLite();

            TerrainNoise.SetSeed(seed);
            TerrainNoise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            TerrainNoise.SetFrequency(0.005f);
            TerrainNoise.SetFractalType(FastNoiseLite.FractalType.FBm);
            TerrainNoise.SetFractalOctaves(4);

            BiomeNoise.SetSeed(seed + 100);
            BiomeNoise.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
            BiomeNoise.SetFrequency(0.002f);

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
                        c.GenerateBlocks(this);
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

        public void SaveWorld(string folderName)
        {
            RegionManager.SaveChunks(folderName, Chunks);
            Console.WriteLine($"[WORLD] Saved {Chunks.Count} chunks to {folderName}");
        }

        public void UpdateChunksAroundPlayer(Vector3 playerPos, int renderDistance)
        {
            int cx = (int)Math.Floor(playerPos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(playerPos.Z / Chunk.SIZE);

            if (chunksToBuildMesh.Count > 0)
            {
                Chunk c = chunksToBuildMesh.Dequeue();
                c.BuildMesh(this);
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
                        c.GenerateBlocks(this);
                        Chunks[coord] = c;
                        chunksToBuildMesh.Enqueue(c);
                        QueueUpdate(new Vector2i(x + 1, z));
                        QueueUpdate(new Vector2i(x - 1, z));
                        QueueUpdate(new Vector2i(x, z + 1));
                        QueueUpdate(new Vector2i(x, z - 1));
                        return;
                    }
                }
            }
        }

        public void SetBlock(int x, int y, int z, BlockType type)
        {
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);

                Chunks[coord].SetBlock(lx, y, lz, type);
                Chunks[coord].BuildMesh(this);
                Chunks[coord].UploadBuffers();

                // Обновляем соседей, если блок на краю чанка
                if (lx == 0) QueueUpdate(new Vector2i(cx - 1, cz));
                if (lx == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx + 1, cz));
                if (lz == 0) QueueUpdate(new Vector2i(cx, cz - 1));
                if (lz == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx, cz + 1));
            }
        }

        private void QueueUpdate(Vector2i coord)
        {
            if (Chunks.ContainsKey(coord) && !chunksToBuildMesh.Contains(Chunks[coord]))
            {
                chunksToBuildMesh.Enqueue(Chunks[coord]);
            }
        }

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

        public void RenderSolid(ShaderProgram shader)
        {
            foreach (var c in Chunks.Values) c.RenderSolid(shader);
        }

        public void RenderTransparent(ShaderProgram shader)
        {
            foreach (var c in Chunks.Values) c.RenderWater(shader);
        }

        // === ИСПРАВЛЕННАЯ ЛОГИКА ПРЕДМЕТОВ ===
        public void SpawnItem(Vector3 pos, BlockType type)
        {
            ItemEntities.Add(new ItemEntity(pos, type, 1));
        }

        public void UpdateEntities(float dt, Vector3 playerPos, InventorySystem inventory)
        {
            // 1. Обновление и подбор
            for (int i = ItemEntities.Count - 1; i >= 0; i--)
            {
                var ent = ItemEntities[i];
                ent.Update(dt, this);

                if (Vector3.Distance(playerPos, ent.Position) < 1.5f && ent.Age > 0.5f)
                {
                    if (inventory.AddItem(ent.Type, ent.Count))
                    {
                        ent.IsDead = true;
                    }
                }

                if (ent.IsDead)
                {
                    ent.Delete();
                    ItemEntities.RemoveAt(i);
                }
            }

            // 2. Слияние (Stacking)
            for (int i = 0; i < ItemEntities.Count; i++)
            {
                var entA = ItemEntities[i];
                if (entA.IsDead) continue;

                for (int j = i + 1; j < ItemEntities.Count; j++)
                {
                    var entB = ItemEntities[j];
                    if (entB.IsDead) continue;

                    if (entA.TryMerge(entB)) break;
                }
            }
        }

        public void RenderEntities(ShaderProgram shader)
        {
            foreach (var ent in ItemEntities)
            {
                ent.Render(shader);
            }
        }
    }
}