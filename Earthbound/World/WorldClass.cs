using EarthBound.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;
using System.IO;

namespace EarthBound.World
{
    internal class WorldClass
    {
        public Dictionary<Vector2i, Chunk> Chunks = new Dictionary<Vector2i, Chunk>();
        private Queue<Vector2i> chunksToGenerate = new Queue<Vector2i>();
        private Queue<Chunk> chunksToBuildMesh = new Queue<Chunk>();
        // --- OPTIMIZATION: Frustum Helper ---
        private ViewFrustum viewFrustum = new ViewFrustum();

        // Список загруженных регионов, чтобы не грузить файл 100 раз
        private HashSet<Vector2i> loadedRegions = new HashSet<Vector2i>();

        public FastNoiseLite TerrainNoise;
        public FastNoiseLite BiomeNoise;
        public FastNoiseLite RiverNoise;
        private HashSet<Vector3i> liquidUpdateSet = new HashSet<Vector3i>();
        private Queue<Vector3i> activeLiquidQueue = new Queue<Vector3i>();
        private float liquidTimer = 0.0f;
        private const float LIQUID_TICK_RATE = 0.15f; // Speed of water flow

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public List<ItemEntity> ItemEntities = new List<ItemEntity>();

        // Нужно знать имя папки для загрузки
        private string worldName;
        private LightingEngine lighting;

        public WorldClass(string worldName, int seed)
        {
            this.worldName = worldName;
            lighting = new LightingEngine(this);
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
            if (Chunks.ContainsKey(coord)) return;

            int rx = (int)Math.Floor((double)coord.X / 32.0);
            int rz = (int)Math.Floor((double)coord.Y / 32.0);
            Vector2i regionCoord = new Vector2i(rx, rz);

            if (!loadedRegions.Contains(regionCoord))
            {
                RegionManager.LoadRegion(worldName, rx, rz, Chunks);
                loadedRegions.Add(regionCoord);
            }

            bool justCreated = false;
            bool needsLightCalc = false;

            if (!Chunks.ContainsKey(coord))
            {
                Chunk c = new Chunk(coord);
                c.GenerateBlocks(this);
                Chunks.Add(coord, c);
                justCreated = true;
                needsLightCalc = true;
            }
            else
            {
                // Чанк загружен из файла. 
                // ПРОВЕРКА: Если это старый мир, там может не быть света.
                // Проверяем верхний блок (он должен быть освещен солнцем).
                // Если там 0 - значит чанк "сломан" и надо пересчитать свет.
                if (Chunks[coord].GetSunLight(0, Chunk.HEIGHT - 1, 0) == 0)
                {
                    needsLightCalc = true;
                }
            }

            if (needsLightCalc)
            {
                lighting.InitializeSunlight(Chunks[coord]);
            }

            // Обновляем соседей
            if (justCreated || needsLightCalc)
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

        private float fireTimer = 0.0f;
        private float fireAnimTimer = 0.0f;

        public void TickFire(float dt)
        {
            // --- 1. Animation Updates (Frequent) ---
            fireAnimTimer += dt;
            if (fireAnimTimer > 0.2f) // Update animation every 200ms
            {
                fireAnimTimer = 0;
                foreach (var c in Chunks.Values)
                {
                    if (c.HasFire) // Only rebuild chunks that actually have fire
                    {
                        QueueUpdate(c.Coord);
                    }
                }
            }

            // --- 2. Spread Logic (Slow) ---
            fireTimer += dt;
            if (fireTimer < 1.0f) return;
            fireTimer = 0;

            List<Vector2i> keys = new List<Vector2i>(Chunks.Keys);
            Random rnd = new Random();

            for (int i = 0; i < 3; i++)
            {
                if (keys.Count == 0) break;
                Vector2i key = keys[rnd.Next(keys.Count)];
                Chunk c = Chunks[key];

                for (int j = 0; j < 15; j++)
                {
                    int x = rnd.Next(Chunk.SIZE);
                    int y = rnd.Next(Chunk.HEIGHT);
                    int z = rnd.Next(Chunk.SIZE);

                    if (c.GetBlockType(x, y, z) == BlockType.FIRE)
                    {
                        if (rnd.NextDouble() < 0.2)
                        {
                            c.SetBlock(x, y, z, BlockType.AIR);
                            QueueUpdate(key);
                            continue;
                        }

                        Vector3i worldPos = new Vector3i((int)c.Position.X + x, y, (int)c.Position.Z + z);
                        TrySpreadFire(worldPos + Vector3i.UnitX, rnd);
                        TrySpreadFire(worldPos - Vector3i.UnitX, rnd);
                        TrySpreadFire(worldPos + Vector3i.UnitZ, rnd);
                        TrySpreadFire(worldPos - Vector3i.UnitZ, rnd);
                        TrySpreadFire(worldPos + Vector3i.UnitY, rnd);
                    }
                }
            }
        }

        private void TrySpreadFire(Vector3i pos, Random rnd)
        {
            BlockType target = GetBlock(new Vector3(pos.X, pos.Y, pos.Z));

            // Flammable blocks: LOG, PLANKS, LEAVES, BOOKSHELF, WORKBENCH, TNT
            bool flammable = target == BlockType.LOG || target == BlockType.PLANKS ||
                             target == BlockType.LEAVES || target == BlockType.BOOKSHELF ||
                             target == BlockType.WORKBENCH || target == BlockType.TNT;

            if (flammable)
            {
                // Chance to ignite
                if (rnd.NextDouble() < 0.4) // 40% chance
                {
                    // If TNT, explode (simplified: just disappear or turn to air for now, complex TNT logic requires entities)
                    if (target == BlockType.TNT)
                    {
                        SetBlock(pos.X, pos.Y, pos.Z, BlockType.FIRE);
                        // Boom sound?
                    }
                    else
                    {
                        // Destroy block and place fire
                        SetBlock(pos.X, pos.Y, pos.Z, BlockType.FIRE);
                    }
                }
            }
            else if (target == BlockType.AIR)
            {
                // Chance to spread into air if supported by flammable block?
                // For simplicity, fire only consumes blocks in this version.
            }
        }

        public void SetBlock(int x, int y, int z, BlockType type, byte data = 0)
        {
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                // Auto-set data for fluid source if not specified
                if ((type == BlockType.WATER || type == BlockType.LAVA) && data == 0) data = 8;

                Chunks[coord].SetBlock(lx, y, lz, type, data);
                lighting.UpdateLightAt(new Vector3i(x, y, z));
                Chunks[coord].BuildMesh(this);
                Chunks[coord].UploadBuffers();

                // Fluids update
                Vector3i p = new Vector3i(x, y, z);
                ScheduleFluidUpdate(p);
                ScheduleFluidUpdate(p + Vector3i.UnitX);
                ScheduleFluidUpdate(p - Vector3i.UnitX);
                ScheduleFluidUpdate(p + Vector3i.UnitY);
                ScheduleFluidUpdate(p - Vector3i.UnitY);
                ScheduleFluidUpdate(p + Vector3i.UnitZ);
                ScheduleFluidUpdate(p - Vector3i.UnitZ);

                if (lx == 0) QueueUpdate(new Vector2i(cx - 1, cz));
                if (lx == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx + 1, cz));
                if (lz == 0) QueueUpdate(new Vector2i(cx, cz - 1));
                if (lz == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx, cz + 1));
            }
        }

        public void ScheduleFluidUpdate(Vector3i pos)
        {
            if (!liquidUpdateSet.Contains(pos))
            {
                liquidUpdateSet.Add(pos);
                activeLiquidQueue.Enqueue(pos);
            }
        }

        public void TickLiquids(float dt)
        {
            liquidTimer += dt;
            if (liquidTimer < LIQUID_TICK_RATE) return;
            liquidTimer = 0;

            int updatesToProcess = activeLiquidQueue.Count; // Process snapshot
            if (updatesToProcess == 0) return;

            // Use a temporary list to avoid infinite loops in one frame
            List<Vector3i> currentBatch = new List<Vector3i>();
            for (int i = 0; i < Math.Min(updatesToProcess, 500); i++) // Limit updates per tick
            {
                if (activeLiquidQueue.Count > 0)
                {
                    Vector3i pos = activeLiquidQueue.Dequeue();
                    liquidUpdateSet.Remove(pos);
                    currentBatch.Add(pos);
                }
            }

            foreach (var pos in currentBatch)
            {
                ProcessSingleLiquidBlock(pos);
            }
        }

        private void ProcessSingleLiquidBlock(Vector3i pos)
        {
            BlockType type = GetBlock(pos);
            if (type != BlockType.WATER && type != BlockType.LAVA) return;

            byte currentData = GetBlockData(pos);
            if (currentData == 0) return;

            // --- ЛОГИКА ЛАВЫ (МЕДЛЕННОСТЬ) ---
            if (type == BlockType.LAVA)
            {
                // 75% шанс пропустить тик (течет в 4 раза медленнее)
                if (new Random().NextDouble() > 0.25)
                {
                    // Но всё равно держим в очереди, чтобы попробовать в след раз
                    ScheduleFluidUpdate(pos);
                    return;
                }
            }

            // 1. Течем ВНИЗ
            Vector3i down = pos - Vector3i.UnitY;
            BlockType downBlock = GetBlock(down);

            if (downBlock == BlockType.AIR || (downBlock != BlockType.WATER && downBlock != BlockType.LAVA && !IsBlockSolid(down.X, down.Y, down.Z)))
            {
                // При падении восстанавливаем уровень до 8 (источник падения)
                SetBlockSimple(down.X, down.Y, down.Z, type, 8);
                return;
            }
            else if (downBlock == type)
            {
                return; // Внизу уже то же самое
            }

            // 2. Течем В БОКА
            // Лава течет короче (теряет 2 уровня за блок), Вода - 1
            int decay = (type == BlockType.LAVA) ? 2 : 1;

            if (currentData > decay)
            {
                byte nextData = (byte)(currentData - decay);
                FlowTo(pos + Vector3i.UnitX, nextData, type);
                FlowTo(pos - Vector3i.UnitX, nextData, type);
                FlowTo(pos + Vector3i.UnitZ, nextData, type);
                FlowTo(pos - Vector3i.UnitZ, nextData, type);
            }
        }

        private void FlowTo(Vector3i pos, byte level, BlockType fluidType)
        {
            BlockType target = GetBlock(pos);

            // Течем в воздух или замещаем траву/кусты (если добавишь логику замещения)
            if (target == BlockType.AIR || target == BlockType.DEAD_BUSH)
            {
                SetBlockSimple(pos.X, pos.Y, pos.Z, fluidType, level);
            }
            // Сливаемся с меньшим потоком той же жидкости
            else if (target == fluidType)
            {
                byte targetLevel = GetBlockData(pos);
                if (targetLevel < level)
                {
                    SetBlockSimple(pos.X, pos.Y, pos.Z, fluidType, level);
                }
            }
            // Взаимодействие Вода + Лава = Камень/Обсидиан (Можно добавить позже)
        }

        // Helper to set block without full mesh rebuilds immediately (for physics speed)
        // But for simplicity, we call the main SetBlock logic or a lighter version
        private void SetBlockSimple(int x, int y, int z, BlockType type, byte data)
        {
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                Chunks[coord].SetBlock(lx, y, lz, type, data);

                // Rebuild mesh later or now? Now for visual correctness.
                QueueUpdate(coord);

                // Continue Physics
                ScheduleFluidUpdate(new Vector3i(x, y, z));
                // Notify neighbors
                ScheduleFluidUpdate(new Vector3i(x + 1, y, z));
                ScheduleFluidUpdate(new Vector3i(x - 1, y, z));
                ScheduleFluidUpdate(new Vector3i(x, y + 1, z));
                ScheduleFluidUpdate(new Vector3i(x, y - 1, z));
                ScheduleFluidUpdate(new Vector3i(x, y, z + 1));
                ScheduleFluidUpdate(new Vector3i(x, y, z - 1));
                ScheduleFluidUpdate(new Vector3i(x, y - 1, z)); // Notify below
            }
        }

        public byte GetBlockData(Vector3i pos)
        {
            return GetBlockData(new Vector3(pos.X, pos.Y, pos.Z));
        }

        public byte GetBlockData(Vector3 pos)
        {
            int cx = (int)Math.Floor(pos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(pos.Z / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(chunkCoord))
            {
                int lx = (int)pos.X - (cx * Chunk.SIZE);
                int lz = (int)pos.Z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                // We need to expose Data via Chunk or make Chunk Blocks public
                // Adding a helper in Chunk class:
                return Chunks[chunkCoord].GetBlockData(lx, (int)pos.Y, lz);
            }
            return 0;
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
            // Лава теперь НЕ твердая (как и вода, воздух, кусты)
            return t != BlockType.AIR && t != BlockType.WATER && t != BlockType.LAVA && t != BlockType.DEAD_BUSH;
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

        // --- OPTIMIZED RENDER: Solid ---
        public void RenderSolid(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array)
        {
            viewFrustum.Update(viewProjection);
            shader.Bind();
            // Bind the Array
            Chunk.BindChunkTexture(array);


            float maxDist = (Settings.RenderDistance * Chunk.SIZE) + 8.0f;
            float maxDistSq = maxDist * maxDist;

            foreach (var c in Chunks.Values)
            {
                float distSq = Vector3.DistanceSquared(camPos, c.Position + new Vector3(8, 64, 8));
                if (distSq > maxDistSq) continue;

                if (viewFrustum.IsBoxVisible(
                    c.Position.X, 0, c.Position.Z,
                    c.Position.X + Chunk.SIZE, Chunk.HEIGHT, c.Position.Z + Chunk.SIZE))
                {
                    c.RenderSolid(shader);
                }
            }
        }

        // Render Transparent (Water, Glass)
        public void RenderTransparent(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array)
        {
            shader.Bind();
            Chunk.BindChunkTexture(array);

            float maxDist = (Settings.RenderDistance * Chunk.SIZE) + 8.0f;
            float maxDistSq = maxDist * maxDist;

            foreach (var c in Chunks.Values)
            {
                float distSq = Vector3.DistanceSquared(camPos, c.Position + new Vector3(8, 64, 8));
                if (distSq > maxDistSq) continue;

                if (viewFrustum.IsBoxVisible(
                    c.Position.X, 0, c.Position.Z,
                    c.Position.X + Chunk.SIZE, Chunk.HEIGHT, c.Position.Z + Chunk.SIZE))
                {
                    c.RenderWater(shader);
                }
            }
        }
        public void Explode(Vector3i center)
        {
            int r = 2; // Radius
            for (int x = -r; x <= r; x++)
            {
                for (int y = -r; y <= r; y++)
                {
                    for (int z = -r; z <= r; z++)
                    {
                        if (x * x + y * y + z * z <= r * r + 1)
                        {
                            Vector3i pos = center + new Vector3i(x, y, z);
                            BlockType b = GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
                            if (b != BlockType.BEDROCK && b != BlockType.AIR)
                            {
                                SetBlock(pos.X, pos.Y, pos.Z, BlockType.AIR);
                                // Optional: Spawn drops, particles
                            }
                        }
                    }
                }
            }
        }
        public void SpawnItem(Vector3 pos, BlockType type)
        {
            ItemEntities.Add(new ItemEntity(pos, type, 1));
        }

        public void UpdateEntities(float dt, Vector3 playerPos, InventorySystem inventory)
        {
            // Center of player body approx (camera is at 1.62, feet at 0)
            Vector3 playerCenter = playerPos - new Vector3(0, 0.8f, 0);

            for (int i = ItemEntities.Count - 1; i >= 0; i--)
            {
                var ent = ItemEntities[i];
                ent.Update(dt, this);

                // Increased radius to 2.0f and use playerCenter
                if (Vector3.Distance(playerCenter, ent.Position) < 2.0f && ent.Age > 0.5f)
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
        // --- LIGHTING ACCESSORS (Fix for compilation errors) ---

        public int GetSunLight(int x, int y, int z)
        {
            // If above world height, it's full sun
            if (y >= Chunk.HEIGHT) return 15;
            if (y < 0) return 0;

            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                // Handle negative coords wrap
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                return Chunks[coord].GetSunLight(lx, y, lz);
            }
            return 15; // Assume bright outside loaded chunks for sun
        }

        public void SetSunLight(int x, int y, int z, int val)
        {
            if (y >= Chunk.HEIGHT || y < 0) return;

            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                Chunks[coord].SetSunLight(lx, y, lz, val);
                QueueUpdate(coord); // Rebuild mesh
            }
        }

        public int GetBlockLight(int x, int y, int z)
        {
            if (y >= Chunk.HEIGHT || y < 0) return 0;

            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                return Chunks[coord].GetBlockLight(lx, y, lz);
            }
            return 0; // Default dark
        }

        public void SetBlockLight(int x, int y, int z, int val)
        {
            if (y >= Chunk.HEIGHT || y < 0) return;

            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                Chunks[coord].SetBlockLight(lx, y, lz, val);
                QueueUpdate(coord);
            }
        }
        public void RenderEntities(ShaderProgram shader, TextureArray array)
        {
            foreach (var ent in ItemEntities) ent.Render(shader, array);
        }
    }
}