using EarthBound.World.Blocks;
using EarthBound.Graphics;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;
using System.IO;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using OpenTK.Graphics.OpenGL4;

namespace EarthBound.World
{
    public enum BiomeType
    {
        OCEAN,
        FROZEN_OCEAN,
        PLAINS,
        FOREST,
        DESERT,
        SNOWY_PLAINS,
        SNOWY_FOREST,
        MOUNTAINS
    }

    public class WorldClass
    {
        private int _chunkPosLocSolid = -1;
        private int _chunkPosLocWater = -1;
        private int _useSSBOLoc = -1;
        private readonly HzbOccluder _hzb = new HzbOccluder();
        private bool _hzbReady = false;
        private Vector3 _lastCamPos = Vector3.Zero;
        // Flood FIll ниче пока шо

        // 1. Потокобезопасный словарь чанков
        public ConcurrentDictionary<Vector2i, Chunk> Chunks = new ConcurrentDictionary<Vector2i, Chunk>();
        private float lavaTimer = 0.0f;
        // 2. Потокобезопасные очереди для полной фоновой работы (СТАРЫЕ QUEUE УДАЛЕНЫ)
        private ConcurrentQueue<Vector2i> chunksToGenerate = new ConcurrentQueue<Vector2i>();
        private ConcurrentDictionary<Vector2i, byte> chunksBeingProcessed = new ConcurrentDictionary<Vector2i, byte>();
        private ConcurrentQueue<Chunk> chunksReadyToUpload = new ConcurrentQueue<Chunk>();
        private ConcurrentQueue<Chunk> chunksToRemesh = new ConcurrentQueue<Chunk>();
        // OPTIMISM
        private List<Chunk> _visibleSolid = new List<Chunk>(256);
        // УЛЬТРА ОПТИМИЗАЦИЯ FLOOD FILL
        private bool[,,] _visitedArray = new bool[64, 16, 64];

        private struct FloodNode
        {
            public Vector3i Pos;
            public int EntryFace; // Камера (-1), X+ (0) ...
        }

        private Queue<FloodNode> _floodQueue3D = new Queue<FloodNode>(2048);

        // --- ФИКС ФПС: ТАЙМЕР ---
        private double _lastFloodTime = 0;
        public bool ForceFloodFillUpdate = true;

        // Возвращает массив видимых секций чанков через Flood Fill от позиции камеры
        private void Compute3DFloodFillVisible(Vector3 camPos)
        {
            // ФИКС ФПС: Вызываем алгоритм не чаще 20 раз в секунду (каждые 0.05 сек)
            double currentTime = OpenTK.Windowing.GraphicsLibraryFramework.GLFW.GetTime();
            if (currentTime - _lastFloodTime < 0.05 && !ForceFloodFillUpdate) return;

            _lastFloodTime = currentTime;
            ForceFloodFillUpdate = false;

            int camX = (int)MathF.Floor(camPos.X / Chunk.SIZE);
            int camY = Math.Clamp((int)MathF.Floor(camPos.Y / 16f), 0, 15);
            int camZ = (int)MathF.Floor(camPos.Z / Chunk.SIZE);
            Vector3i currentCamPos = new Vector3i(camX, camY, camZ);

            Array.Clear(_visitedArray, 0, _visitedArray.Length);
            _floodQueue3D.Clear();

            Vector2i startChunkCoord = new Vector2i(camX, camZ);
            if (!Chunks.ContainsKey(startChunkCoord)) return;

            int offset = 32;
            _visitedArray[offset, camY, offset] = true;

            // --- ФИКС ПРОСВЕТА МИРА (ГОЛОВА В СТЕНЕ) ---
            // Если камера находится внутри сплошного блока, мы тупо выключаем поиск. 
            // Рендерим только текущую секцию, чтобы мир не просвечивал сквозь землю.
            if (IsBlockSolid(camPos.X, camPos.Y, camPos.Z))
            {
                return;
            }

            // Стартуем от камеры (EntryFace = -1, значит мы ВНУТРИ)
            _floodQueue3D.Enqueue(new FloodNode { Pos = currentCamPos, EntryFace = -1 });

            int[] dx = { 1, -1, 0, 0, 0, 0 };
            int[] dy = { 0, 0, 0, 0, 1, -1 };
            int[] dz = { 0, 0, 1, -1, 0, 0 };
            int[] oppositeFace = { 1, 0, 3, 2, 5, 4 };

            int maxDist = Settings.RenderDistance;
            int iterations = 0;

            while (_floodQueue3D.Count > 0)
            {
                // Лимит в 4000 итераций защитит от лагов даже при пробитии мира
                if (iterations++ > 4000) break;

                var cur = _floodQueue3D.Dequeue();
                if (!Chunks.TryGetValue(new Vector2i(cur.Pos.X, cur.Pos.Z), out Chunk curChunk)) continue;

                for (int d = 0; d < 6; d++)
                {
                    int nx = cur.Pos.X + dx[d];
                    int ny = cur.Pos.Y + dy[d];
                    int nz = cur.Pos.Z + dz[d];

                    if (ny < 0 || ny > 15) continue;
                    if (Math.Abs(nx - camX) > maxDist || Math.Abs(nz - camZ) > maxDist) continue;

                    int arrX = nx - camX + offset;
                    int arrZ = nz - camZ + offset;

                    // Жесткая защита от выхода за границы массива
                    if (arrX < 0 || arrX >= 64 || arrZ < 0 || arrZ >= 64) continue;

                    if (_visitedArray[arrX, ny, arrZ]) continue;

                    if (!Chunks.TryGetValue(new Vector2i(nx, nz), out Chunk neighborChunk)) continue;
                    if (!neighborChunk.IsOcclusionReady) continue;

                    bool canTraverse = false;
                    if (cur.EntryFace == -1)
                    {
                        canTraverse = true;
                    }
                    else
                    {
                        int bitIndex = cur.EntryFace * 6 + d;
                        canTraverse = (curChunk.BandOpenFaces[cur.Pos.Y] & (1UL << bitIndex)) != 0;
                    }

                    if (!canTraverse) continue;

                    // --- ФИКС ЛОГИКИ (Спасибо Клоду) ---
                    int enterFaceNeighbor = oppositeFace[d];
                    // Сдвигаем 6 единичек (0b111111) на позицию входа соседа. 
                    // Проверяем: "Есть ли у соседа хоть один выход, если зайти через эту грань?"
                    ulong mask = 0b111111UL << (enterFaceNeighbor * 6);
                    bool neighborCanEnter = (neighborChunk.BandOpenFaces[ny] & mask) != 0;

                    if (neighborCanEnter)
                    {
                        _visitedArray[arrX, ny, arrZ] = true;
                        _floodQueue3D.Enqueue(new FloodNode { Pos = new Vector3i(nx, ny, nz), EntryFace = enterFaceNeighbor });
                    }
                }
            }
        }

        // 3. Лимит потоков
        private int activeMeshTasks = 0;
        // Динамически вычисляем потоки: берем все ядра компа минус 1 (чтобы не повесить Windows)
        private int MAX_MESH_TASKS = Math.Clamp(Environment.ProcessorCount - 1, 1, 4);

        // 4. Остальные базовые переменные
        private ViewFrustum viewFrustum = new ViewFrustum();
        private int ssboVaoId = -1; // Пустой VAO для SSBO рендера
        private HashSet<Vector2i> loadedRegions = new HashSet<Vector2i>();

        public TerrainGenerator Generator;

        private HashSet<Vector3i> liquidUpdateSet = new HashSet<Vector3i>();
        private Queue<Vector3i> activeLiquidQueue = new Queue<Vector3i>();
        private float liquidTimer = 0.0f;
        private const float LIQUID_TICK_RATE = 0.1f;

        private int startGenTotal = 0;
        private int startGenCurrent = 0;

        public List<ItemEntity> ItemEntities = new List<ItemEntity>();
        // Список для будущих мобов и динамических объектов
        public List<Entity> Entities = new List<Entity>();
        private string worldName;
        private LightingEngine lighting;

        public WorldClass(string worldName, int seed)
        {
            this.worldName = worldName;
            lighting = new LightingEngine(this);
            Generator = new TerrainGenerator(seed);
            ssboVaoId = GL.GenVertexArray();
        }


        public BiomeType GetBiome(float temp, float humidity, float heightNoise)
        {
            // Этот метод теперь определяет только КЛИМАТИЧЕСКИЙ биом

            if (temp > 0.5f) return BiomeType.DESERT;
            if (temp < -0.3f) return humidity > 0.0f ? BiomeType.SNOWY_FOREST : BiomeType.SNOWY_PLAINS;

            // Если влажно - лес, сухо - равнина
            return humidity > 0.1f ? BiomeType.FOREST : BiomeType.PLAINS;
        }

        // Returns terrain height at x, z
        // Возвращает высоту поверхности в данной точке (ПЛАВНАЯ ВЕРСИЯ)
        public float GetTerrainHeight(float x, float z, out BiomeType biome)
        {
            float height = Generator.CalculateHeight(x, z);
            float temp = Generator.GetTemperature(x, z);

            biome = BiomeType.PLAINS;
            if (temp < 0.3f) biome = BiomeType.SNOWY_PLAINS;
            if (temp > 0.7f) biome = BiomeType.DESERT;
            if (height < TerrainGenerator.OceanLevel) biome = BiomeType.OCEAN;

            return height;
        }


        public Vector3 GetBiomeColor(float x, float z)
        {
            float temp = Generator.GetTemperature(x, z); // уже сглаженная
            float hum = Generator.GetHumidity(x, z);

            Vector3 colorPlains = new Vector3(0.5f, 0.85f, 0.3f);
            Vector3 colorForest = new Vector3(0.2f, 0.6f, 0.2f);
            Vector3 colorDesert = new Vector3(0.75f, 0.72f, 0.28f);
            Vector3 colorSnow = new Vector3(0.88f, 0.93f, 0.98f);
            Vector3 colorTaiga = new Vector3(0.3f, 0.65f, 0.45f); // холодный лес

            // Базовый цвет: lerp от равнины к лесу по влажности
            Vector3 base1 = Vector3.Lerp(colorPlains, colorForest, MathHelper.Clamp(hum * 2f, 0f, 1f));

            // Холодная сторона: lerp к снегу
            float coldBlend = MathHelper.Clamp((0.38f - temp) / 0.18f, 0f, 1f); // плавно 0.38..0.20
            Vector3 coldColor = Vector3.Lerp(colorTaiga, colorSnow, MathHelper.Clamp((0.30f - temp) / 0.15f, 0f, 1f));
            Vector3 withCold = Vector3.Lerp(base1, coldColor, coldBlend);

            // Жаркая сторона: lerp к пустыне
            float hotBlend = MathHelper.Clamp((temp - 0.60f) / 0.15f, 0f, 1f) * MathHelper.Clamp(1f - hum * 2f, 0f, 1f);
            return Vector3.Lerp(withCold, colorDesert, hotBlend);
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
                // Используем безопасный поточный метод TryDequeue
                if (chunksToGenerate.TryDequeue(out Vector2i coord))
                {
                    LoadOrGenerateChunk(coord);
                    startGenCurrent++;
                }
                else return true;
            }
            return false;
        }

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
                // Генерация блоков (ландшафт, руды, пещеры)
                c.GenerateBlocks(this);
                Chunks.TryAdd(coord, c);
                justCreated = true;
                needsLightCalc = true;
            }
            else
            {
                // Если чанк загружен с диска, проверяем, есть ли там свет
                if (Chunks[coord].GetSunLight(0, Chunk.HEIGHT - 1, 0) == 0)
                    needsLightCalc = true;
            }

            // 1. Рассчитываем вертикальный солнечный свет внутри чанка
            if (needsLightCalc) lighting.InitializeSunlight(Chunks[coord]);

            // 2. ФИКС ЧЕРНЫХ ДЫР:
            // После генерации принудительно обновляем свет на границах с соседями.
            // Мы просто говорим движку света: "Эй, пересчитай свет на стыке этих чанков".
            if (justCreated)
            {
                UpdateBorderLight(coord, new Vector2i(1, 0));  // X+
                UpdateBorderLight(coord, new Vector2i(-1, 0)); // X-
                UpdateBorderLight(coord, new Vector2i(0, 1));  // Z+
                UpdateBorderLight(coord, new Vector2i(0, -1)); // Z-
            }

            if (justCreated || needsLightCalc)
            {
                // Обновляем меши (визуал) соседей, так как крайние блоки могли измениться
                QueueUpdate(new Vector2i(coord.X + 1, coord.Y));
                QueueUpdate(new Vector2i(coord.X - 1, coord.Y));
                QueueUpdate(new Vector2i(coord.X, coord.Y + 1));
                QueueUpdate(new Vector2i(coord.X, coord.Y - 1));
            }
        }

        // Хелпер для обновления света на границах
        // Оптимизированный метод "сшивания" света
        private void UpdateBorderLight(Vector2i center, Vector2i dir)
        {
            Vector2i neighborCoord = center + dir;
            // Используем TryGetValue для потокобезопасности
            if (!Chunks.TryGetValue(center, out Chunk centerChunk)) return;
            if (!Chunks.ContainsKey(neighborCoord)) return;

            int xStart = (dir.X == 1) ? 15 : 0;
            if (dir.X == -1) xStart = 0;
            int zStart = (dir.Y == 1) ? 15 : 0;
            if (dir.Y == -1) zStart = 0;
            bool varyZ = (dir.X != 0);

            for (int i = 0; i < Chunk.SIZE; i++)
            {
                int lx = varyZ ? xStart : i;
                int lz = varyZ ? i : zStart;
                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    Vector3i myPos = new Vector3i((int)centerChunk.Position.X + lx, y, (int)centerChunk.Position.Z + lz);
                    Vector3i nPos = myPos + new Vector3i(dir.X, 0, dir.Y);
                    int myL = GetSunLight(myPos.X, myPos.Y, myPos.Z) + GetBlockLight(myPos.X, myPos.Y, myPos.Z);
                    int nL = GetSunLight(nPos.X, nPos.Y, nPos.Z) + GetBlockLight(nPos.X, nPos.Y, nPos.Z);
                    if (Math.Abs(myL - nL) > 1)
                    {
                        lighting.UpdateLightAt(myPos);
                        lighting.UpdateLightAt(nPos);
                    }
                }
            }
        }

        public void BuildAllMeshes()
        {
            foreach (var c in Chunks.Values)
            {
                c.BuildMesh(this);
                c.ComputeOpenFaces(); // <-- ФИКС НЕВИДИМЫХ ЧАНКОВ
                c.UploadBuffers(this);
            }
        }

        public void SaveWorld(string folderName)
        {
            RegionManager.SaveChunks(folderName, Chunks);
        }

        public void UpdateChunksAroundPlayer(Vector3 playerPos, int renderDistance)
        {
            int cx = (int)Math.Floor(playerPos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(playerPos.Z / Chunk.SIZE);

            // 1. Загрузка в видеокарту (Быстрее!)
            int uploadsThisFrame = 0;
            while (uploadsThisFrame < 5 && chunksReadyToUpload.TryDequeue(out Chunk readyChunk))
            {
                readyChunk.UploadBuffers(this);
                readyChunk.State = Chunk.ChunkState.Ready;
                uploadsThisFrame++;
            }

            // 2. ПОИСК НОВЫХ ЧАНКОВ (Быстрая спираль)
            // Ищем только если очередь почти пуста, чтобы не сканировать мир каждый кадр
            if (chunksToGenerate.Count < 5)
            {
                List<Vector2i> missing = new List<Vector2i>();
                for (int x = cx - renderDistance; x <= cx + renderDistance; x++)
                {
                    for (int z = cz - renderDistance; z <= cz + renderDistance; z++)
                    {
                        Vector2i coord = new Vector2i(x, z);
                        if (!Chunks.ContainsKey(coord) && !chunksBeingProcessed.ContainsKey(coord))
                        {
                            missing.Add(coord);
                        }
                    }
                }

                // Сортировка по дистанции (спираль из центра наружу)
                if (missing.Count > 0)
                {
                    missing.Sort((a, b) => {
                        int distA = (a.X - cx) * (a.X - cx) + (a.Y - cz) * (a.Y - cz);
                        int distB = (b.X - cx) * (b.X - cx) + (b.Y - cz) * (b.Y - cz);
                        return distA.CompareTo(distB);
                    });

                    foreach (var coord in missing)
                    {
                        chunksBeingProcessed.TryAdd(coord, 1);
                        chunksToGenerate.Enqueue(coord);
                    }
                }
            }

            // 3. Обновление измененных чанков
            while (activeMeshTasks < MAX_MESH_TASKS && chunksToRemesh.TryDequeue(out Chunk cToUpdate))
            {
                cToUpdate.IsQueuedForRemesh = false;
                // Пропускаем если чанк уже выгружен
                if (!Chunks.ContainsKey(cToUpdate.Coord)) continue;
                System.Threading.Interlocked.Increment(ref activeMeshTasks);
                Task.Run(() =>
                {
                    try
                    {
                        if (Chunks.ContainsKey(cToUpdate.Coord))
                        {
                            cToUpdate.BuildMesh(this);
                            cToUpdate.ComputeOpenFaces();
                            chunksReadyToUpload.Enqueue(cToUpdate);
                        }
                    }
                    catch (Exception ex) { Console.WriteLine($"[REMESH ERROR] {ex.Message}"); }
                    finally { System.Threading.Interlocked.Decrement(ref activeMeshTasks); }
                });
            }

            // 4. Генерация новых чанков (До 4 чанков одновременно!)
            int generationsThisFrame = 0;
            while (activeMeshTasks < MAX_MESH_TASKS && generationsThisFrame < 4 && chunksToGenerate.TryDequeue(out Vector2i targetCoord))
            {
                generationsThisFrame++;
                System.Threading.Interlocked.Increment(ref activeMeshTasks);

                Task.Run(() =>
                {
                    try
                    {
                        if (Chunks.ContainsKey(targetCoord))
                        {
                            chunksBeingProcessed.TryRemove(targetCoord, out _);
                            System.Threading.Interlocked.Decrement(ref activeMeshTasks);
                            return;
                        }

                        // Стадия 1: Empty → Generated
                        Chunk c = new Chunk(targetCoord);
                        c.GenerateBlocks(this);
                        c.State = Chunk.ChunkState.Generated;

                        if (!Chunks.TryAdd(targetCoord, c))
                        {
                            chunksBeingProcessed.TryRemove(targetCoord, out _);
                            System.Threading.Interlocked.Decrement(ref activeMeshTasks);
                            return;
                        }

                        // Стадия 2: Generated → Lit
                        lighting.InitializeSunlight(c);
                        if (Chunks.ContainsKey(new Vector2i(targetCoord.X + 1, targetCoord.Y)))
                            UpdateBorderLight(targetCoord, new Vector2i(1, 0));
                        if (Chunks.ContainsKey(new Vector2i(targetCoord.X - 1, targetCoord.Y)))
                            UpdateBorderLight(targetCoord, new Vector2i(-1, 0));
                        if (Chunks.ContainsKey(new Vector2i(targetCoord.X, targetCoord.Y + 1)))
                            UpdateBorderLight(targetCoord, new Vector2i(0, 1));
                        if (Chunks.ContainsKey(new Vector2i(targetCoord.X, targetCoord.Y - 1)))
                            UpdateBorderLight(targetCoord, new Vector2i(0, -1));
                        c.State = Chunk.ChunkState.Lit;

                        // Соседей на ремеш (они теперь знают о нас)
                        QueueUpdate(new Vector2i(targetCoord.X + 1, targetCoord.Y));
                        QueueUpdate(new Vector2i(targetCoord.X - 1, targetCoord.Y));
                        QueueUpdate(new Vector2i(targetCoord.X, targetCoord.Y + 1));
                        QueueUpdate(new Vector2i(targetCoord.X, targetCoord.Y - 1));

                        // Стадия 3: Lit → Meshed
                        c.BuildMesh(this);
                        c.ComputeOpenFaces();
                        c.State = Chunk.ChunkState.Meshed;

                        // Стадия 4: Meshed → Ready (в главном потоке через очередь)
                        chunksReadyToUpload.Enqueue(c);
                    }
                    catch (Exception ex) { Console.WriteLine($"[WORKER ERROR] {ex.Message}"); }
                    finally
                    {
                        chunksBeingProcessed.TryRemove(targetCoord, out _);
                        System.Threading.Interlocked.Decrement(ref activeMeshTasks);
                    }
                });
            }

                // 5. Выгрузка старых чанков
                float unloadDistSq = (renderDistance + 2) * Chunk.SIZE;
            unloadDistSq *= unloadDistSq;

            foreach (var kvp in Chunks)
            {
                float dx = playerPos.X - (kvp.Value.Position.X + 8f);
                float dz = playerPos.Z - (kvp.Value.Position.Z + 8f);
                if (dx * dx + dz * dz > unloadDistSq)
                {
                    if (Chunks.TryRemove(kvp.Key, out Chunk c))
                    {
                        if (c.modelVAO != null) { c.modelVAO.Delete(); c.modelVAO = null; }
                    }
                }
            }
        }

        private float randomTickTimer = 0.0f;
        private float fireAnimTimer = 0.0f;

        private float CalculateCropGrowthChance(int cx, int cy, int cz)
        {
            float chance = 1.0f;
            bool hasWater = false;

            // Проверяем влажность грядки под пшеницей
            BlockType soil = GetBlock(new Vector3(cx, cy - 1, cz));
            if (soil == BlockType.FARMLAND)
            {
                byte soilData = GetBlockData(new Vector3(cx, cy - 1, cz));
                if (soilData >= 2) hasWater = true; // Грядка влажная
            }

            if (hasWater) chance = 4.0f; // Влажная земля сильно ускоряет рост
            else chance = 0.5f;          // Сухая земля дает жесткий пенальти

            // Бонус за соседние грядки вокруг (ускоряет рост как в майне)
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    if (GetBlock(new Vector3(cx + dx, cy - 1, cz + dz)) == BlockType.FARMLAND)
                    {
                        chance += 0.5f;
                    }
                }
            }
            return chance;
        }

        // Бывший TickFire, теперь отвечает за все случайные события в мире (Рост, Высыхание, Огонь)
        // Now accepts rainIntensity for snow accumulation
        public void TickRandomBlocks(float dt, float rainIntensity)
        {
            fireAnimTimer += dt;
            if (fireAnimTimer > 0.2f)
            {
                fireAnimTimer = 0;
                foreach (var c in Chunks.Values) if (c.HasFire) QueueUpdate(c.Coord);
            }

            List<Vector2i> keys = new List<Vector2i>(Chunks.Keys);
            Random rnd = new Random();

            for (int i = 0; i < 3; i++)
            {
                if (keys.Count == 0) break;
                Vector2i key = keys[rnd.Next(keys.Count)];

                // === ФИКС ОШИБКИ СЛОВАРЯ (УБИРАЕТ ФРИЗЫ) ===
                if (!Chunks.TryGetValue(key, out Chunk c)) continue;

                for (int j = 0; j < 100; j++)
                {
                    int x = rnd.Next(Chunk.SIZE);
                    int y = rnd.Next(Chunk.HEIGHT);
                    int z = rnd.Next(Chunk.SIZE);

                    BlockType type = c.GetBlockType(x, y, z);
                    Vector3i wp = new Vector3i((int)c.Position.X + x, y, (int)c.Position.Z + z);

                    // --- SNOW ACCUMULATION LOGIC ---
                    if (rainIntensity > 0.5f && (type == BlockType.AIR || type == BlockType.SNOW_LAYER))
                    {
                        // Check if exposed to sky light
                        if (GetSunLight(wp.X, wp.Y, wp.Z) == 15)
                        {
                            float temp = Generator.GetTemperature(wp.X, wp.Z);
                            if (temp < 0.35f) // Cold biome
                            {
                                if (type == BlockType.AIR && y > 0)
                                {
                                    BlockType below = c.GetBlockType(x, y - 1, z);
                                    if (below != BlockType.AIR && below != BlockType.WATER && below != BlockType.LAVA && below != BlockType.SNOW_LAYER && below != BlockType.FIRE)
                                    {
                                        if (BlocksManager.GetBlock(below).IsSolid)
                                        {
                                            SetBlock(wp.X, wp.Y, wp.Z, BlockType.SNOW_LAYER, 0);
                                            type = BlockType.SNOW_LAYER; // Update reference for fast discard
                                        }
                                    }
                                }
                                else if (type == BlockType.SNOW_LAYER && rnd.NextDouble() < 0.05) // 5% chance to grow thicker
                                {
                                    byte sData = c.GetBlockData(x, y, z);
                                    if (sData < 7) SetBlock(wp.X, wp.Y, wp.Z, BlockType.SNOW_LAYER, (byte)(sData + 1));
                                }
                            }
                        }
                    }

                    // FAST DISCARD
                    if (type == BlockType.AIR || type == BlockType.STONE || type == BlockType.WATER || type == BlockType.DIRT || type == BlockType.SNOW_LAYER) continue;

                    // --- FIRE LOGIC ---
                    if (type == BlockType.FIRE)
                    {
                        if (rnd.NextDouble() < 0.005)
                        {
                            c.SetBlock(x, y, z, BlockType.AIR);
                            QueueUpdate(key);
                            continue;
                        }
                        TrySpreadFire(wp + Vector3i.UnitX, rnd); TrySpreadFire(wp - Vector3i.UnitX, rnd);
                        TrySpreadFire(wp + Vector3i.UnitZ, rnd); TrySpreadFire(wp - Vector3i.UnitZ, rnd);
                        TrySpreadFire(wp + Vector3i.UnitY, rnd);
                    }

                    // --- FARMLAND DRYING LOGIC ---
                    else if (type == BlockType.FARMLAND)
                    {
                        byte data = c.GetBlockData(x, y, z);
                        bool isWet = false;

                        for (int dx = -4; dx <= 4; dx++)
                            for (int dz = -4; dz <= 4; dz++)
                                for (int dy = 0; dy <= 1; dy++)
                                    if (GetBlock(new Vector3(wp.X + dx, wp.Y + dy, wp.Z + dz)) == BlockType.WATER)
                                    {
                                        isWet = true;
                                        goto WaterCheckDone;
                                    }
                                WaterCheckDone:

                        if (isWet)
                        {
                            if (data < 7) SetBlock(wp.X, wp.Y, wp.Z, BlockType.FARMLAND, (byte)7);
                        }
                        else
                        {
                            if (rnd.NextDouble() < 0.005)
                            {
                                if (data > 1) SetBlock(wp.X, wp.Y, wp.Z, BlockType.FARMLAND, (byte)(data - 1));
                                else SetBlock(wp.X, wp.Y, wp.Z, BlockType.DIRT);
                            }
                        }
                    }

                    // --- WHEAT GROWTH LOGIC ---
                    else if (type == BlockType.WHEAT_BLOCK)
                    {
                        byte wheatData = c.GetBlockData(x, y, z);
                        int growth = wheatData & 0x07;
                        int health = (wheatData >> 3) & 0x03;

                        Vector3i below = new Vector3i(wp.X, wp.Y - 1, wp.Z);
                        BlockType soil = GetBlock(new Vector3(below.X, below.Y, below.Z));

                        if (soil != BlockType.FARMLAND)
                        {
                            SetBlock(wp.X, wp.Y, wp.Z, BlockType.AIR);
                            continue;
                        }

                        byte farmData = GetBlockData(below);
                        int light = Math.Max(GetSunLight(wp.X, wp.Y, wp.Z), GetBlockLight(wp.X, wp.Y, wp.Z));

                        if (light >= 9 && growth < 7)
                        {
                            float growthChance = CalculateCropGrowthChance(wp.X, wp.Y, wp.Z);
                            float finalChance = (growthChance / 25.0f) * 1.0f;

                            if (rnd.NextDouble() < finalChance)
                            {
                                growth++;
                                byte newData = (byte)((health << 3) | growth);
                                SetBlock(wp.X, wp.Y, wp.Z, BlockType.WHEAT_BLOCK, newData);
                            }
                        }

                        if (farmData >= 2)
                        {
                            if (rnd.NextDouble() < 0.01) SetBlock(below.X, below.Y, below.Z, BlockType.FARMLAND, (byte)(farmData - 1));
                            if (health > 0 && rnd.NextDouble() < 0.05)
                            {
                                health--;
                                byte newData = (byte)((health << 3) | growth);
                                SetBlock(wp.X, wp.Y, wp.Z, BlockType.WHEAT_BLOCK, newData);
                            }
                        }
                        else
                        {
                            if (rnd.NextDouble() < 0.005)
                            {
                                health++;
                                if (health > 3)
                                {
                                    SetBlock(wp.X, wp.Y, wp.Z, BlockType.AIR);
                                    continue;
                                }
                                byte newData = (byte)((health << 3) | growth);
                                SetBlock(wp.X, wp.Y, wp.Z, BlockType.WHEAT_BLOCK, newData);
                            }
                        }
                    }
                }
            }
        }

        private void TrySpreadFire(Vector3i pos, Random rnd)
        {
            BlockType target = GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            if (BlocksManager.GetBlock(target).IsFlammable)
            {
                if (rnd.NextDouble() < 0.01) SetBlock(pos.X, pos.Y, pos.Z, BlockType.FIRE);
            }
        }

        public void CheckPlantDestruction(Vector3i pos)
        {
            BlockType type = GetBlock(pos);
            if (type == BlockType.AIR) return;

            Block b = BlocksManager.GetBlock(type);
            if (b.IsPlant)
            {
                BlockType below = GetBlock(pos - Vector3i.UnitY);
                if (below == BlockType.AIR || below == BlockType.WATER || below == BlockType.LAVA || below == BlockType.FIRE)
                {
                    // Read data BEFORE removing the block
                    byte data = GetBlockData(pos);

                    // Break the plant
                    SetBlock(pos.X, pos.Y, pos.Z, BlockType.AIR);

                    // Drop correct loot
                    if (type == BlockType.WHEAT_BLOCK)
                    {
                        int growth = data & 0x07;
                        int visualGrowth = Math.Min(growth, 4);

                        if (visualGrowth == 4)
                        {
                            SpawnItem(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f), BlockType.WHEAT_EAR, new Random().Next(6, 13));
                            SpawnItem(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f), BlockType.WHEAT_SEED, new Random().Next(1, 3));
                        }
                        else if (visualGrowth == 3)
                        {
                            SpawnItem(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f), BlockType.WHEAT_EAR, new Random().Next(4, 8));
                            SpawnItem(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f), BlockType.WHEAT_SEED, new Random().Next(1, 3));
                        }
                        else
                        {
                            SpawnItem(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f), BlockType.WHEAT_SEED, 1);
                        }
                    }
                }
            }
        }

        public void SetBlock(int x, int y, int z, BlockType type, byte data = 0)
        {
            ForceFloodFillUpdate = true; // Сбрасываем кэш видимости при изменении блоков
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            Vector2i coord = new Vector2i(cx, cz);

            if (Chunks.ContainsKey(coord))
            {
                int lx = x - (cx * Chunk.SIZE);
                int lz = z - (cz * Chunk.SIZE);
                if (lx < 0) lx += Chunk.SIZE;
                if (lz < 0) lz += Chunk.SIZE;

                if ((type == BlockType.WATER || type == BlockType.LAVA) && data == 0) data = 8;

                BlockType oldType = Chunks[coord].GetBlockType(lx, y, lz);
                byte oldLight = Chunks[coord].GetChunkBlockData(lx, y, lz).Light;

                // Если блок не изменился, ничего не делаем (супер-оптимизация)
                if (oldType == type && data == Chunks[coord].GetBlockData(lx, y, lz)) return;

                Chunks[coord].SetBlock(lx, y, lz, type, data);
                lighting.UpdateLightAt(new Vector3i(x, y, z), oldType, oldLight);

                // ОПТИМИЗАЦИЯ: НЕ перестраиваем меш мгновенно! Отправляем в очередь (Фон).
                // Раньше тут было Chunks[coord].BuildMesh(this) и UploadBuffers().
                QueueUpdate(coord);

                // Обновляем жидкости ТОЛЬКО если изменился блок рядом с жидкостью
                if (type == BlockType.WATER || type == BlockType.LAVA || type == BlockType.AIR || oldType == BlockType.WATER || oldType == BlockType.LAVA)
                {
                    ScheduleFluidUpdate(new Vector3i(x, y, z));
                    ScheduleFluidUpdate(new Vector3i(x + 1, y, z));
                    ScheduleFluidUpdate(new Vector3i(x - 1, y, z));
                    ScheduleFluidUpdate(new Vector3i(x, y + 1, z));
                    ScheduleFluidUpdate(new Vector3i(x, y - 1, z));
                    ScheduleFluidUpdate(new Vector3i(x, y, z + 1));
                    ScheduleFluidUpdate(new Vector3i(x, y, z - 1));
                }

                if (lx == 0) QueueUpdate(new Vector2i(cx - 1, cz));
                if (lx == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx + 1, cz));
                if (lz == 0) QueueUpdate(new Vector2i(cx, cz - 1));
                if (lz == Chunk.SIZE - 1) QueueUpdate(new Vector2i(cx, cz + 1));
            }

            // Если мы поставили воздух, возможно, сверху был песок, который должен упасть.
            if (type == BlockType.AIR)
            {
                CheckGravity(new Vector3i(x, y + 1, z));
            }
            else // Если мы поставили сам гравитационный блок (песок/гравий)
            {
                CheckGravity(new Vector3i(x, y, z));
            }
            CheckPlantDestruction(new Vector3i(x, y + 1, z));
        }

        public void ScheduleFluidUpdate(Vector3i pos)
        {
            if (!liquidUpdateSet.Contains(pos))
            {
                liquidUpdateSet.Add(pos);
                activeLiquidQueue.Enqueue(pos);
            }
        }

        public void TickLiquids(float dt, ParticleEmitter emitter = null)
        {
            if (Settings.DisableLiquids) return;

            liquidTimer += dt;
            lavaTimer += dt;

            bool updateWater = liquidTimer >= LIQUID_TICK_RATE;
            bool updateLava = lavaTimer >= LIQUID_TICK_RATE * 5.0f; // Лава течет в 5 раз медленнее!

            if (!updateWater && !updateLava) return;
            if (updateWater) liquidTimer = 0;
            if (updateLava) lavaTimer = 0;

            int updatesToProcess = activeLiquidQueue.Count;
            if (updatesToProcess == 0) return;

            List<Vector3i> currentBatch = new List<Vector3i>();
            for (int i = 0; i < Math.Min(updatesToProcess, 500); i++)
            {
                if (activeLiquidQueue.Count > 0)
                {
                    Vector3i pos = activeLiquidQueue.Dequeue();
                    liquidUpdateSet.Remove(pos);
                    currentBatch.Add(pos);
                }
            }

            foreach (var pos in currentBatch) ProcessSingleLiquidBlock(pos, emitter);
        }
        public bool IsChunkLoaded(int x, int z)
        {
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            return Chunks.ContainsKey(new Vector2i(cx, cz));
        }

        private void ProcessSingleLiquidBlock(Vector3i pos, ParticleEmitter emitter = null)
        {
            BlockType type = GetBlock(pos);
            if (type != BlockType.WATER && type != BlockType.LAVA) return;

            byte rawData = GetBlockData(pos);
            byte actualLevel = rawData;
            bool isSource = false;

            // FIX: If Data > 8, it's a partial source placed by a bucket
            if (rawData == 0 || rawData == 8) { isSource = true; actualLevel = 8; }
            else if (rawData > 8) { isSource = true; actualLevel = (byte)(rawData - 8); }

            if (!isSource)
            {
                bool hasSupport = false;

                Vector3i up = pos + Vector3i.UnitY;
                if (GetBlock(up) == type)
                {
                    byte upData = GetBlockData(up);
                    byte upLevel = (upData == 0 || upData == 8) ? (byte)8 : (upData > 8 ? (byte)(upData - 8) : upData);
                    if (upLevel > 0) hasSupport = true;
                }

                if (!hasSupport)
                {
                    var sides = new Vector3i[4] { pos + Vector3i.UnitX, pos - Vector3i.UnitX, pos + Vector3i.UnitZ, pos - Vector3i.UnitZ };
                    foreach (var side in sides)
                    {
                        if (GetBlock(side) == type)
                        {
                            byte sideData = GetBlockData(side);
                            byte sideLevel = (sideData == 0 || sideData == 8) ? (byte)8 : (sideData > 8 ? (byte)(sideData - 8) : sideData);

                            if (sideLevel > actualLevel)
                            {
                                hasSupport = true;
                                break;
                            }
                        }
                    }
                }

                if (!hasSupport)
                {
                    if (actualLevel <= 1) { SetBlock(pos.X, pos.Y, pos.Z, BlockType.AIR); return; }
                    else { SetBlockSimple(pos.X, pos.Y, pos.Z, type, (byte)(actualLevel - 1)); }
                }
            }

            Vector3i down = pos - Vector3i.UnitY;
            BlockType downBlock = GetBlock(down);

            if (downBlock == BlockType.AIR || downBlock == BlockType.DEAD_BUSH || downBlock == BlockType.FLOWER_RED || downBlock == BlockType.FLOWER_YELLOW || downBlock == BlockType.SNOW_LAYER || downBlock == BlockType.FIRE)
            {
                SetBlockSimple(down.X, down.Y, down.Z, type, 7);

                if (emitter != null && type == BlockType.WATER && new Random().NextDouble() < 0.6)
                {
                    int splashCount = new Random().Next(3, 7);
                    for (int i = 0; i < splashCount; i++) emitter.EmitFlow(new Vector3(pos.X + 0.5f, pos.Y - 0.1f, pos.Z + 0.5f));
                }
                return;
            }

            int decay = (type == BlockType.LAVA) ? 2 : 1;

            if (actualLevel > decay)
            {
                byte nextData = (byte)(actualLevel - decay);

                FlowTo(pos + Vector3i.UnitX, nextData, type, emitter);
                FlowTo(pos - Vector3i.UnitX, nextData, type, emitter);
                FlowTo(pos + Vector3i.UnitZ, nextData, type, emitter);
                FlowTo(pos - Vector3i.UnitZ, nextData, type, emitter);
            }
        }

        private void FlowTo(Vector3i pos, byte level, BlockType fluidType, ParticleEmitter emitter)
        {
            BlockType target = GetBlock(pos);

            // Если вода течет в огонь - ТУШИМ
            if (fluidType == BlockType.WATER && target == BlockType.FIRE)
            {
                SetBlockSimple(pos.X, pos.Y, pos.Z, fluidType, level);
                if (emitter != null) emitter.EmitSteam(new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f));
                // Звук пшш будет издан случайно в WorldClass TickRandomBlocks или мы можем передать сюда.
                return;
            }

            if (target == BlockType.AIR || target == BlockType.DEAD_BUSH || target == BlockType.FLOWER_RED || target == BlockType.FLOWER_YELLOW || target == BlockType.SNOW_LAYER)
            {
                SetBlockSimple(pos.X, pos.Y, pos.Z, fluidType, level);
            }
        }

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

                // --- ИСПРАВЛЕНИЕ: Запоминаем старые данные ---
                BlockType oldType = Chunks[coord].GetBlockType(lx, y, lz);
                byte oldLight = Chunks[coord].GetChunkBlockData(lx, y, lz).Light;

                Chunks[coord].SetBlock(lx, y, lz, type, data);
                lighting.UpdateLightAt(new Vector3i(x, y, z), oldType, oldLight);

                QueueUpdate(coord);

                ScheduleFluidUpdate(new Vector3i(x, y, z));
                ScheduleFluidUpdate(new Vector3i(x + 1, y, z));
                ScheduleFluidUpdate(new Vector3i(x - 1, y, z));
                ScheduleFluidUpdate(new Vector3i(x, y + 1, z));
                ScheduleFluidUpdate(new Vector3i(x, y - 1, z));
                ScheduleFluidUpdate(new Vector3i(x, y, z + 1));
                ScheduleFluidUpdate(new Vector3i(x, y, z - 1));
            }
            CheckGravity(new Vector3i(x, y + 1, z));
            CheckGravity(new Vector3i(x, y, z));
        }
        public void CheckGravity(Vector3i pos)
        {
            BlockType type = GetBlock(pos);
            if (type == BlockType.SAND || type == BlockType.GRAVEL)
            {
                Vector3i below = pos - Vector3i.UnitY;
                BlockType belowType = GetBlock(below);
                if (belowType == BlockType.AIR || belowType == BlockType.WATER || belowType == BlockType.LAVA || belowType == BlockType.FIRE)
                {
                    SetBlock(pos.X, pos.Y, pos.Z, BlockType.AIR);
                    // ИСПРАВЛЕНИЕ: Убрано +0.5f, теперь блок летит строго по своей клетке
                    Entities.Add(new FallingBlockEntity(new Vector3(pos.X, pos.Y, pos.Z), type));
                }
            }
        }
        public byte GetBlockData(Vector3i pos) => GetBlockData(new Vector3(pos.X, pos.Y, pos.Z));
        public byte GetBlockData(Vector3 pos)
        {
            int bx = (int)MathF.Floor(pos.X + 0.5f);
            int by = (int)MathF.Floor(pos.Y + 0.5f);
            int bz = (int)MathF.Floor(pos.Z + 0.5f);
            int cx = (int)MathF.Floor((float)bx / Chunk.SIZE);
            int cz = (int)MathF.Floor((float)bz / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);

            // БЕЗОПАСНОЕ ПОЛУЧЕНИЕ (Исключает KeyNotFoundException)
            if (Chunks.TryGetValue(chunkCoord, out Chunk c))
            {
                int lx = bx - (cx * Chunk.SIZE);
                int lz = bz - (cz * Chunk.SIZE);
                return c.GetBlockData(lx, by, lz);
            }
            return 0;
        }

        public void ResetUniformCache()
        {
            _chunkPosLocSolid = -1;
            _chunkPosLocWater = -1;
            _useSSBOLoc = -1;
        }

        public void QueueUpdatePublic(Vector2i coord) => QueueUpdate(coord);
        private void QueueUpdate(Vector2i coord)
        {
            if (Chunks.TryGetValue(coord, out Chunk c))
            {
                if (!c.IsQueuedForRemesh) // Если он еще не в очереди
                {
                    c.IsQueuedForRemesh = true; // Ставим метку
                    chunksToRemesh.Enqueue(c);
                }
            }
        }

        public float GetLoadingProgress() => startGenTotal == 0 ? 0 : (float)startGenCurrent / startGenTotal;

        public bool IsBlockSolid(float x, float y, float z)
        {
            BlockType t = GetBlock(new Vector3(x, y, z));
            return BlocksManager.GetBlock(t).IsSolid;
        }
        public bool IsWater(float x, float y, float z) => GetBlock(new Vector3(x, y, z)) == BlockType.WATER;

        public BlockType GetBlock(Vector3 pos)
        {
            int bx = (int)MathF.Floor(pos.X + 0.5f);
            int by = (int)MathF.Floor(pos.Y + 0.5f);
            int bz = (int)MathF.Floor(pos.Z + 0.5f);
            int cx = (int)MathF.Floor((float)bx / Chunk.SIZE);
            int cz = (int)MathF.Floor((float)bz / Chunk.SIZE);
            Vector2i chunkCoord = new Vector2i(cx, cz);

            // БЕЗОПАСНОЕ ПОЛУЧЕНИЕ (Исключает KeyNotFoundException)
            if (Chunks.TryGetValue(chunkCoord, out Chunk c))
            {
                int lx = bx - (cx * Chunk.SIZE);
                int lz = bz - (cz * Chunk.SIZE);
                return c.GetBlockType(lx, by, lz);
            }
            return BlockType.AIR;
        }

        public void RenderSolid(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array)
        {
            viewFrustum.Update(viewProjection);
            _lastCamPos = camPos;
            shader.Bind();
            Chunk.BindChunkTexture(array);

            if (_chunkPosLocSolid == -1) _chunkPosLocSolid = GL.GetUniformLocation(shader.ID, "chunkPos");
            if (_useSSBOLoc == -1) _useSSBOLoc = GL.GetUniformLocation(shader.ID, "useSSBO");
            GL.Uniform1(_useSSBOLoc, 1);

            float maxDistSq = (Settings.RenderDistance * Chunk.SIZE) + 16f;
            maxDistSq *= maxDistSq;

            Compute3DFloodFillVisible(camPos);

            _visibleSolid.Clear();
            foreach (var kvp in Chunks)
            {
                Chunk chunk = kvp.Value;
                if (chunk.State != Chunk.ChunkState.Ready || !chunk.HasSolidMesh || chunk.ssboSolid == -1) continue;

                float dx = camPos.X - (chunk.Position.X + 8f);
                float dz = camPos.Z - (chunk.Position.Z + 8f);
                if (dx * dx + dz * dz > maxDistSq) continue;

                if (viewFrustum.Intersects(chunk.AABB))
                    _visibleSolid.Add(chunk);
            }

            _visibleSolid.Sort((a, b) =>
            {
                float dA = (a.Position.X + 8f - camPos.X) * (a.Position.X + 8f - camPos.X)
                         + (a.Position.Z + 8f - camPos.Z) * (a.Position.Z + 8f - camPos.Z);
                float dB = (b.Position.X + 8f - camPos.X) * (b.Position.X + 8f - camPos.X)
                         + (b.Position.Z + 8f - camPos.Z) * (b.Position.Z + 8f - camPos.Z);
                return dA.CompareTo(dB);
            });

            _hzb.Begin(viewProjection, 1280, 720);
            _hzbReady = false;

            int camX = (int)MathF.Floor(camPos.X / Chunk.SIZE);
            int camZ = (int)MathF.Floor(camPos.Z / Chunk.SIZE);

            GL.BindVertexArray(ssboVaoId);

// --- DEPTH PREPASS ---
GL.ColorMask(false, false, false, false); // Пишем только в depth, не в цвет
GL.DepthFunc(DepthFunction.Less);

foreach (var chunk in _visibleSolid)
{
    int arrX = chunk.Coord.X - camX + 32;
    int arrZ = chunk.Coord.Y - camZ + 32;

    GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, chunk.ssboSolid);
    GL.Uniform3(_chunkPosLocSolid, chunk.Position);
    chunk.iboSolid.Bind();

    for (int band = 0; band < 16; band++)
    {
        if (chunk.SolidBandCounts[band] == 0) continue;
        if (arrX >= 0 && arrX < 64 && arrZ >= 0 && arrZ < 64)
           if (!_visitedArray[arrX, band, arrZ]) continue;

        float minY = band * 16f;
        float maxY = minY + 16f;
        if (!viewFrustum.IsBoxVisible(chunk.Position.X, minY, chunk.Position.Z,
            chunk.Position.X + 16, maxY, chunk.Position.Z + 16)) continue;

        GL.DrawElements(PrimitiveType.Triangles, chunk.SolidBandCounts[band],
            DrawElementsType.UnsignedInt, chunk.SolidBandOffsets[band]);
    }
}

// --- COLOR PASS ---
GL.ColorMask(true, true, true, true);
GL.DepthFunc(DepthFunction.Lequal); // Equal чтобы не перезаписывать depth

foreach (var chunk in _visibleSolid)
{
    float dx     = camPos.X - (chunk.Position.X + 8f);
    float dz     = camPos.Z - (chunk.Position.Z + 8f);
    float distSq = dx * dx + dz * dz;

    int arrX = chunk.Coord.X - camX + 32;
    int arrZ = chunk.Coord.Y - camZ + 32;

    GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, chunk.ssboSolid);
    GL.Uniform3(_chunkPosLocSolid, chunk.Position);
    chunk.iboSolid.Bind();

    bool anyBandRendered = false;
    for (int band = 0; band < 16; band++)
    {
        if (chunk.SolidBandCounts[band] == 0) continue;
       if (arrX >= 0 && arrX < 64 && arrZ >= 0 && arrZ < 64)
           if (!_visitedArray[arrX, band, arrZ]) continue;

        float minY = band * 16f;
        float maxY = minY + 16f;
        if (!viewFrustum.IsBoxVisible(chunk.Position.X, minY, chunk.Position.Z,
            chunk.Position.X + 16, maxY, chunk.Position.Z + 16)) continue;

        GL.DrawElements(PrimitiveType.Triangles, chunk.SolidBandCounts[band],
            DrawElementsType.UnsignedInt, chunk.SolidBandOffsets[band]);
        anyBandRendered = true;
    }

    if (anyBandRendered && distSq < 64f * 64f)
    {
        Vector3 cMin = chunk.Position;
        Vector3 cMax = chunk.Position + new Vector3(16, Chunk.HEIGHT, 16);
        _hzb.AddOccluder(cMin, cMax, distSq);
    }
}

GL.DepthFunc(DepthFunction.Less); // Возвращаем дефолт
GL.BindVertexArray(0);
            foreach (var chunk in _visibleSolid)
            {
                float dx = camPos.X - (chunk.Position.X + 8f);
                float dz = camPos.Z - (chunk.Position.Z + 8f);
                float distSq = dx * dx + dz * dz;

                GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, chunk.ssboSolid);
                GL.Uniform3(_chunkPosLocSolid, chunk.Position);
                chunk.iboSolid.Bind();

                bool anyBandRendered = false;
                for (int band = 0; band < 16; band++)
                {
                    if (chunk.SolidBandCounts[band] == 0) continue;

                    int arrX = chunk.Coord.X - camX + 32;
                    int arrZ = chunk.Coord.Y - camZ + 32;
                    if (arrX >= 0 && arrX < 64 && arrZ >= 0 && arrZ < 64)
                        if (!_visitedArray[arrX, band, arrZ]) continue;

                    float minY = band * 16f;
                    float maxY = minY + 16f;
                    if (!viewFrustum.IsBoxVisible(chunk.Position.X, minY, chunk.Position.Z,
                        chunk.Position.X + 16, maxY, chunk.Position.Z + 16))
                        continue;

                    GL.DrawElements(PrimitiveType.Triangles, chunk.SolidBandCounts[band],
                        DrawElementsType.UnsignedInt, chunk.SolidBandOffsets[band]);
                    anyBandRendered = true;
                }

                if (anyBandRendered && distSq < 64f * 64f)
                {
                    Vector3 cMin = chunk.Position;
                    Vector3 cMax = chunk.Position + new Vector3(16, Chunk.HEIGHT, 16);
                    _hzb.AddOccluder(cMin, cMax, distSq);
                }
            }
            GL.BindVertexArray(0);

            _hzbReady = true;

            GL.Uniform1(_useSSBOLoc, 0);
            foreach (var chunk in _visibleSolid)
                chunk.RenderModels(shader);
        }

        public void RenderFloodDebug(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos)
        {
            viewFrustum.Update(viewProjection);
            int camX = (int)MathF.Floor(camPos.X / Chunk.SIZE);
            int camZ = (int)MathF.Floor(camPos.Z / Chunk.SIZE);
            int offset = 32;

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
            GL.LineWidth(2.0f);

            // ФИКС ИСЧЕЗАЮЩИХ ЛИНИЙ: Сдвигаем их поверх блоков и отключаем отсечение
            GL.Enable(EnableCap.PolygonOffsetLine);
            GL.PolygonOffset(-1.0f, -1.0f);
            GL.Disable(EnableCap.CullFace);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 1); // Принудительно включаем режим SSBO

            GL.BindVertexArray(ssboVaoId);
            foreach (var kvp in Chunks)
            {
                Chunk chunk = kvp.Value;
                if (chunk.State != Chunk.ChunkState.Ready || !chunk.HasSolidMesh || chunk.ssboSolid == -1) continue;

                GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, chunk.ssboSolid);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "chunkPos"), chunk.Position);
                chunk.iboSolid.Bind();

                int arrX = chunk.Coord.X - camX + offset;
                int arrZ = chunk.Coord.Y - camZ + offset;

                for (int band = 0; band < 16; band++)
                {
                    if (chunk.SolidBandCounts[band] == 0) continue;

                    bool visited = (arrX >= 0 && arrX < 64 && arrZ >= 0 && arrZ < 64)
                        && _visitedArray[arrX, band, arrZ];

                    // Зелёный = flood fill прошёл (рендерится)
                    // Красный = flood fill НЕ прошёл (не должно рендериться)
                    Vector4 color = visited
                        ? new Vector4(0f, 1f, 0f, 0.5f)
                        : new Vector4(1f, 0f, 0f, 0.5f);

                    GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), color);
                    GL.DrawElements(PrimitiveType.Triangles, chunk.SolidBandCounts[band],
                        DrawElementsType.UnsignedInt, chunk.SolidBandOffsets[band]);
                }
            }
            GL.BindVertexArray(0);

            // ВОЗВРАЩАЕМ КАК БЫЛО
            GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
            GL.Disable(EnableCap.Blend);
            GL.Disable(EnableCap.PolygonOffsetLine);
            GL.Enable(EnableCap.CullFace);
        }

        public void RenderTransparent(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array)
        {
            shader.Bind();
            Chunk.BindChunkTexture(array);

            float maxDistSq = (Settings.RenderDistance * Chunk.SIZE) + 16f;
            maxDistSq *= maxDistSq;

            List<Chunk> visibleChunks = new List<Chunk>();
            foreach (var kvp in Chunks)
            {
                Chunk c = kvp.Value;
                if (c.State != Chunk.ChunkState.Ready || !c.HasWaterMesh || c.ssboWater == -1) continue;

                float dx = camPos.X - (c.Position.X + 8f);
                float dz = camPos.Z - (c.Position.Z + 8f);
                float distSq = dx * dx + dz * dz;
                if (distSq > maxDistSq) continue;

                if (!viewFrustum.Intersects(c.AABB)) continue;

                // HZB: жидкость чуть выше дна чанка — используем верхнюю половину AABB
                if (_hzbReady)
                {
                    Vector3 wMin = c.Position;
                    Vector3 wMax = c.Position + new Vector3(16, Chunk.HEIGHT, 16);
                    if (_hzb.IsOccluded(wMin, wMax, distSq)) continue;
                }

                visibleChunks.Add(c);
            }

            // Сортировка back-to-front для прозрачности
            visibleChunks.Sort((a, b) => {
                float dA = (a.Position.X + 8f - camPos.X) * (a.Position.X + 8f - camPos.X)
                         + (a.Position.Z + 8f - camPos.Z) * (a.Position.Z + 8f - camPos.Z);
                float dB = (b.Position.X + 8f - camPos.X) * (b.Position.X + 8f - camPos.X)
                         + (b.Position.Z + 8f - camPos.Z) * (b.Position.Z + 8f - camPos.Z);
                return dB.CompareTo(dA);
            });

            if (_chunkPosLocWater == -1) _chunkPosLocWater = GL.GetUniformLocation(shader.ID, "chunkPos");
            GL.BindVertexArray(ssboVaoId);

            int camX = (int)MathF.Floor(camPos.X / Chunk.SIZE);
            int camZ = (int)MathF.Floor(camPos.Z / Chunk.SIZE);

            foreach (var c in visibleChunks)
            {
                GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, c.ssboWater);
                GL.Uniform3(_chunkPosLocWater, c.Position);
                c.iboWater.Bind();

                for (int band = 0; band < 16; band++)
                {
                    if (c.WaterBandCounts[band] == 0) continue;

                    int arrX = c.Coord.X - camX + 32;
                    int arrZ = c.Coord.Y - camZ + 32;
                    if (arrX >= 0 && arrX < 64 && arrZ >= 0 && arrZ < 64)
                        if (!_visitedArray[arrX, band, arrZ]) continue;

                    float minY = band * 16f;
                    float maxY = minY + 16f;
                    if (!viewFrustum.IsBoxVisible(c.Position.X, minY, c.Position.Z,
                        c.Position.X + 16, maxY, c.Position.Z + 16))
                        continue;

                    GL.DrawElements(PrimitiveType.Triangles, c.WaterBandCounts[band],
                        DrawElementsType.UnsignedInt, c.WaterBandOffsets[band]);
                }
            }
            GL.BindVertexArray(0);
        }

        public void Explode(Vector3i center)
        {
            int r = 3;
            Random rnd = new Random();

            // Собираем список затронутых чанков, чтобы обновить их ОДИН раз в фоне, а не 300 раз подряд!
            HashSet<Vector2i> chunksToUpdate = new HashSet<Vector2i>();

            for (int x = -r; x <= r; x++)
                for (int y = -r; y <= r; y++)
                    for (int z = -r; z <= r; z++)
                    {
                        if (x * x + y * y + z * z <= r * r + 1)
                        {
                            Vector3i pos = center + new Vector3i(x, y, z);
                            BlockType b = GetBlock(new Vector3(pos.X, pos.Y, pos.Z));

                            if (b != BlockType.BEDROCK && b != BlockType.AIR && b != BlockType.WATER && b != BlockType.LAVA)
                            {
                                // Меняем блок тихо, БЕЗ перестройки меша
                                int cx = (int)MathF.Floor((float)pos.X / Chunk.SIZE);
                                int cz = (int)MathF.Floor((float)pos.Z / Chunk.SIZE);
                                Vector2i coord = new Vector2i(cx, cz);

                                if (Chunks.ContainsKey(coord))
                                {
                                    int lx = pos.X - (cx * Chunk.SIZE);
                                    int lz = pos.Z - (cz * Chunk.SIZE);
                                    if (lx < 0) lx += Chunk.SIZE;
                                    if (lz < 0) lz += Chunk.SIZE;

                                    Chunks[coord].SetBlock(lx, pos.Y, lz, BlockType.AIR, 0);
                                    chunksToUpdate.Add(coord);
                                }

                                // 15% шанс дропнуть блок при взрыве (чтобы не заспамить мир)
                                if (rnd.NextDouble() < 0.15)
                                {
                                    SpawnItem(new Vector3(pos.X, pos.Y, pos.Z), b);
                                }
                            }
                        }
                    }

            // Отправляем затронутые чанки на перерисовку В ФОНОВЫЙ ПОТОК (Лагов больше не будет)
            foreach (var coord in chunksToUpdate)
            {
                QueueUpdate(coord);
            }
        }

        public void SpawnItem(Vector3 pos, BlockType type, int count = 1)
        {
            ItemEntities.Add(new ItemEntity(pos, type, count));
        }


        public void UpdateEntities(float dt, Camera camera, InventorySystem inventory, EarthBound.Audio.AudioSystem audio)
        {
            Vector3 playerCenter = camera.position - new Vector3(0, 0.8f, 0);

            // 1. Обновление предметов (дропа)
            for (int i = ItemEntities.Count - 1; i >= 0; i--)
            {
                var ent = ItemEntities[i];
                ent.Update(dt, this);

                // Гравий в воде -> кремень (25%)
                if (ent.Type == BlockType.GRAVEL && !ent.Transformed && !ent.IsDead)
                {
                    if (IsWater(ent.Position.X, ent.Position.Y, ent.Position.Z))
                    {
                        ent.Transformed = true;
                        if (new Random().NextDouble() < 0.25)
                        {
                            ent.SetState(BlockType.FLINT);
                        }
                    }
                }
                // Логика сгорания в лаве
                if (ent.IsInLava)
                {
                    if (ent.LavaDeathTimer > 1.5f && !ent.IsDead)
                    {
                        ent.IsDead = true;
                        audio.PlayLavaSplash(ent.Position); // Звук пшшш
                        // Эмиттер пара (если он доступен, иначе придется передавать. 
                        // Но мы можем просто заспавнить блок огня на долю секунды или обойтись звуком)
                        // В WorldClass нет ParticleEmitter напрямую, но мы тушим огонь звуком!
                        audio.PlaySteamSound(ent.Position);
                    }
                }
                // Подбор предметов
                if (Vector3.Distance(playerCenter, ent.Position) < 2.0f && ent.Age > 0.5f)
                {
                    if (inventory.AddItem(ent.Type, ent.Count)) ent.IsDead = true;
                }
                if (ent.IsDead)
                {
                    ent.Delete();
                    ItemEntities.RemoveAt(i);
                }
            }

            // Стакаем предметы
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

            // 2. ОБНОВЛЕНИЕ НОВЫХ СУЩНОСТЕЙ (МОБОВ)
            for (int i = Entities.Count - 1; i >= 0; i--)
            {
                var ent = Entities[i];
                ent.Update(dt, this);
                if (ent.IsDead)
                {
                    Entities.RemoveAt(i);
                }
            }
        }

        public int GetSunLight(int x, int y, int z)
        {
            if (y >= Chunk.HEIGHT) return 15;
            if (y < 0) return 0;
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            int lx = x - cx * Chunk.SIZE; if (lx < 0) lx += Chunk.SIZE;
            int lz = z - cz * Chunk.SIZE; if (lz < 0) lz += Chunk.SIZE;
            return Chunks.TryGetValue(new Vector2i(cx, cz), out Chunk c) ? c.GetSunLight(lx, y, lz) : 0;
        }
        public void SetSunLight(int x, int y, int z, int val)
        {
            if (y >= Chunk.HEIGHT || y < 0) return;
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            int lx = x - cx * Chunk.SIZE; if (lx < 0) lx += Chunk.SIZE;
            int lz = z - cz * Chunk.SIZE; if (lz < 0) lz += Chunk.SIZE;
            Vector2i coord = new Vector2i(cx, cz);
            if (Chunks.TryGetValue(coord, out Chunk c))
            {
                c.SetSunLight(lx, y, lz, val);
                QueueUpdate(coord);
            }
        }

        public int GetBlockLight(int x, int y, int z)
        {
            if (y >= Chunk.HEIGHT || y < 0) return 0;
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            int lx = x - cx * Chunk.SIZE; if (lx < 0) lx += Chunk.SIZE;
            int lz = z - cz * Chunk.SIZE; if (lz < 0) lz += Chunk.SIZE;
            return Chunks.TryGetValue(new Vector2i(cx, cz), out Chunk c) ? c.GetBlockLight(lx, y, lz) : 0;
        }

        public void SetBlockLight(int x, int y, int z, int val)
        {
            if (y >= Chunk.HEIGHT || y < 0) return;
            int cx = (int)Math.Floor((float)x / Chunk.SIZE);
            int cz = (int)Math.Floor((float)z / Chunk.SIZE);
            int lx = x - cx * Chunk.SIZE; if (lx < 0) lx += Chunk.SIZE;
            int lz = z - cz * Chunk.SIZE; if (lz < 0) lz += Chunk.SIZE;
            Vector2i coord = new Vector2i(cx, cz);
            if (Chunks.TryGetValue(coord, out Chunk c))
            {
                c.SetBlockLight(lx, y, lz, val);
                QueueUpdate(coord);
            }
        }

        public void RenderEntities(ShaderProgram shader, TextureArray array)
        {
            // Рендер дропа
            foreach (var ent in ItemEntities) ent.Render(shader, array);

            // Рендер мобов/живых сущностей
            foreach (var ent in Entities) ent.Render(shader, array);
        }
        public int GetHighestSolidBlockY(int x, int z)
        {
            for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
            {
                BlockType type = GetBlock(new Vector3(x, y, z));
                if (type != BlockType.AIR && type != BlockType.WATER && type != BlockType.LAVA)
                {
                    if (BlocksManager.GetBlock(type).IsSolid) return y;
                }
            }
            return 0;
        }
    }
}