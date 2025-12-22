using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;
using System.IO;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class WorldClass
    {
        public Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();
        private Queue<Vector2i> chunksToGenerate = new Queue<Vector2i>();
        private Queue<Chunk> chunksToBuildMesh = new Queue<Chunk>();

        // Список загруженных регионов, чтобы не грузить файл 100 раз
        private HashSet<Vector2i> loadedRegions = new HashSet<Vector2i>();

        public FastNoiseLite TerrainNoise;
        public FastNoiseLite BiomeNoise;
        public FastNoiseLite RiverNoise;

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public List<ItemEntity> ItemEntities = new List<ItemEntity>();

        // Нужно знать имя папки для загрузки
        private string worldName;

        public WorldClass(string worldName, int seed)
        {
            this.worldName = worldName;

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

            for (int i = 0; i < 4; i++) // Генерируем по 4 чанка за кадр
            {
                if (chunksToGenerate.Count > 0)
                {
                    Vector2i coord = chunksToGenerate.Dequeue();
                    LoadOrGenerateChunk(coord);
                    startGenCurrent++;
                }
                else return true; // Готово
            }
            return false; // Еще грузим
        }

        // Измени LoadOrGenerateChunk вот так:
        private void LoadOrGenerateChunk(Vector2i coord)
        {
            // Если чанк уже есть в памяти - выходим
            if (Chunks.ContainsKey(coord)) return;

            int rx = (int)Math.Floor((double)coord.X / 32.0);
            int rz = (int)Math.Floor((double)coord.Y / 32.0);
            Vector2i regionCoord = new Vector2i(rx, rz);

            // 1. Пробуем загрузить регион (это загрузит данные из файла в Chunks)
            if (!loadedRegions.Contains(regionCoord))
            {
                RegionManager.LoadRegion(worldName, rx, rz, Chunks);
                loadedRegions.Add(regionCoord);
            }

            bool justCreated = false;

            // 2. ПРОВЕРЯЕМ СНОВА: Загрузился ли чанк из файла?
            if (!Chunks.ContainsKey(coord))
            {
                // НЕТ, в файле его не было -> Генерируем с нуля
                Chunk c = new Chunk(coord);
                c.GenerateBlocks(this); // <--- ЭТО ЗАПУСКАЕТСЯ ТОЛЬКО ДЛЯ НОВЫХ ЧАНКОВ
                Chunks.Add(coord, c);
                justCreated = true;
            }
            // ИНАЧЕ (если он есть), значит он загрузился из файла.
            // МЫ НЕ ВЫЗЫВАЕМ GenerateBlocks, чтобы не стереть твои постройки!

            // Обновляем соседей (чтобы убрать дыры между чанками)
            if (justCreated || Chunks.ContainsKey(coord))
            {
                QueueUpdate(new Vector2i(coord.X + 1, coord.Y));
                QueueUpdate(new Vector2i(coord.X - 1, coord.Y));
                QueueUpdate(new Vector2i(coord.X, coord.Y + 1));
                QueueUpdate(new Vector2i(coord.X, coord.Y - 1));
            }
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

            // Обработка очереди на постройку меша
            if (chunksToBuildMesh.Count > 0)
            {
                Chunk c = chunksToBuildMesh.Dequeue();
                c.BuildMesh(this);
                c.UploadBuffers();
            }

            // Проверка новых чанков
            for (int x = cx - renderDistance; x <= cx + renderDistance; x++)
            {
                for (int z = cz - renderDistance; z <= cz + renderDistance; z++)
                {
                    Vector2i coord = new Vector2i(x, z);
                    if (!Chunks.ContainsKey(coord))
                    {
                        LoadOrGenerateChunk(coord);
                        chunksToBuildMesh.Enqueue(Chunks[coord]);

                        // Обновляем соседей
                        QueueUpdate(new Vector2i(x + 1, z));
                        QueueUpdate(new Vector2i(x - 1, z));
                        QueueUpdate(new Vector2i(x, z + 1));
                        QueueUpdate(new Vector2i(x, z - 1));
                        return; // По одному за кадр, чтобы не лагало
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

                // ВАЖНО: При установке блока корректируем отрицательные координаты внутри чанка
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                Chunks[coord].SetBlock(lx, y, lz, type);
                Chunks[coord].BuildMesh(this);
                Chunks[coord].UploadBuffers();

                // Обновляем соседей, если на краю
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

                // Коррекция для отрицательных координат
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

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

        public void SpawnItem(Vector3 pos, BlockType type)
        {
            ItemEntities.Add(new ItemEntity(pos, type, 1));
        }

        public void UpdateEntities(float dt, Vector3 playerPos, InventorySystem inventory)
        {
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
            foreach (var ent in ItemEntities) ent.Render(shader);
        }
    }
}