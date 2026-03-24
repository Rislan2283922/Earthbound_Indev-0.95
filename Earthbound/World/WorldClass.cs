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

        // Возвращает true если чанк в этой позиции загружен и Ready
        public bool IsChunkReady(float worldX, float worldZ)
        {
            int cx = (int)Math.Floor(worldX / Chunk.SIZE);
            int cz = (int)Math.Floor(worldZ / Chunk.SIZE);
            var coord = new Vector2i(cx, cz);
            return Chunks.TryGetValue(coord, out Chunk c) && c.State == Chunk.ChunkState.Ready;
        }

        private uint[] _visBufferReadback = new uint[HZBManager.MAX_CULL_COUNT];
        private float[] _aabbUploadBuffer = new float[HZBManager.MAX_CULL_COUNT * 8]; // vec4 min, vec4 max
        private int _chunkPosLocSolid = -1;
        private int _chunkPosLocWater = -1;
        private int _useSSBOLoc = -1;
        private Vector3 _lastCamPos = Vector3.Zero;
        // OPTIMISN chunks
        private int _scanThrottleFrame = 0;
        private const int SCAN_EVERY_N_FRAMES = 10;
        private int _unloadThrottleFrame = 0;
        private System.Diagnostics.Stopwatch _chunkScanTimer = System.Diagnostics.Stopwatch.StartNew();

        // 1. Потокобезопасный словарь чанков
        public ConcurrentDictionary<Vector2i, Chunk> Chunks = new ConcurrentDictionary<Vector2i, Chunk>();
        private float lavaTimer = 0.0f;
        public List<Chunk> ActiveChunksList = new List<Chunk>(1024);
        private readonly HashSet<Chunk> _activeChunksSet = new HashSet<Chunk>(1024);

        // 2. Потокобезопасные очереди для полной фоновой работы (СТАРЫЕ QUEUE УДАЛЕНЫ)
        private ConcurrentQueue<Vector2i> chunksToGenerate = new ConcurrentQueue<Vector2i>();
        private ConcurrentDictionary<Vector2i, byte> chunksBeingProcessed = new ConcurrentDictionary<Vector2i, byte>();
        private ConcurrentQueue<Chunk> chunksReadyToUpload = new ConcurrentQueue<Chunk>();
        private ConcurrentQueue<Chunk> chunksToRemesh = new ConcurrentQueue<Chunk>();
        // OPTIMISM
        private List<Chunk> _visibleSolid = new List<Chunk>(256);
        // --- Reusable render lists (no per-frame allocs) ---
        private readonly List<Chunk> _visibleTransparent = new List<Chunk>(256);
        public readonly List<(Chunk chunk, int band)> _drawListSolid = new List<(Chunk, int)>(4096);
        public readonly List<(Chunk chunk, int band)> _drawListWater = new List<(Chunk, int)>(1024);
        // --- Reusable missing-chunks list ---
        private readonly List<Vector2i> _missingChunks = new List<Vector2i>(512);
        // Сколько миллисекунд главный поток может тратить на GL-upload за кадр
        private float _uploadBudgetMs = 3.0f;
        public int _maxUploadsPerFrame = 2;

        // Скользящее среднее времени upload за последние кадры
        // Если upload занимает > 4ms — снижаем кол-во, если < 1ms — повышаем
        public float _avgUploadMs = 0f;
        private float _avgGenMs = 0f; // среднее время генерации одного чанка

        private int activeGenTasks = 0;
        private int activeRemeshTasks = 0;

        // Лимиты потоков — фиксированные, без FPS-зависимости
        // На N95 (4 ядра): gen=1, remesh=2. На мощном (8+ ядер): gen=2, remesh=4 claude delal
        private int MAX_GEN_TASKS => Math.Min(4, Math.Max(2, Environment.ProcessorCount / 2));
        private int MAX_REMESH_TASKS => Math.Min(6, Math.Max(2, Environment.ProcessorCount - 2));

        public int DbgActiveGen => activeGenTasks;
        public int DbgActiveRemesh => activeRemeshTasks;

        // Для перф-оверлея (читаются из Game.cs)
        public int _dbgActiveGen => activeGenTasks;
        public int _dbgActiveRemesh => activeRemeshTasks;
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
            if (Chunks.ContainsKey(coord) && Chunks[coord].State >= Chunk.ChunkState.Lit) return;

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

            // === ТОТ САМЫЙ ФИКС ЧЕРНОЙ ДЫРЫ ===
            // Обязательно даем чанку статус Lit, иначе QueueUpdate просто 
            // откажется генерировать ему меш и он останется невидимым навсегда!
            Chunks[coord].State = Chunk.ChunkState.Lit;
            // ==================================

            // 2. ФИКС СВЕТА НА ГРАНИЦАХ:
            // После генерации принудительно обновляем свет на границах с соседями.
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
            if (!Chunks.TryGetValue(center, out Chunk centerChunk)) return;
            if (!Chunks.ContainsKey(neighborCoord)) return;

            int xStart = (dir.X == 1) ? 15 : 0;
            if (dir.X == -1) xStart = 0;
            int zStart = (dir.Y == 1) ? 15 : 0;
            if (dir.Y == -1) zStart = 0;
            bool varyZ = (dir.X != 0);

            // Собираем все источники света на границе
            List<Vector3i> sunList = new List<Vector3i>();
            List<Vector3i> blkList = new List<Vector3i>();

            for (int i = 0; i < Chunk.SIZE; i++)
            {
                int lx = varyZ ? xStart : i;
                int lz = varyZ ? i : zStart;
                for (int y = 0; y < Chunk.HEIGHT; y++)
                {
                    Vector3i myPos = new Vector3i((int)centerChunk.Position.X + lx, y, (int)centerChunk.Position.Z + lz);
                    Vector3i nPos = myPos + new Vector3i(dir.X, 0, dir.Y);

                    // Сшиваем солнечный свет
                    int mySun = GetSunLight(myPos.X, myPos.Y, myPos.Z);
                    int nSun = GetSunLight(nPos.X, nPos.Y, nPos.Z);
                    if (Math.Abs(mySun - nSun) > 1)
                    {
                        if (mySun > nSun) sunList.Add(myPos);
                        else sunList.Add(nPos);
                    }

                    // Сшиваем свет от блоков
                    int myBlk = GetBlockLight(myPos.X, myPos.Y, myPos.Z);
                    int nBlk = GetBlockLight(nPos.X, nPos.Y, nPos.Z);
                    if (Math.Abs(myBlk - nBlk) > 1)
                    {
                        if (myBlk > nBlk) blkList.Add(myPos);
                        else blkList.Add(nPos);
                    }
                }
            }

            // РАСПРОСТРАНЯЕМ ВЕСЬ СВЕТ ЗА 1 ВЫЗОВ (быстрее в 100 раз) наверно
            lighting.PropagateLightList(sunList, blkList);
        }

        public void BuildAllMeshes()
        {
            // Только строим меши на фоне — upload сделает UpdateChunksAroundPlayer по бюджету
            foreach (var c in Chunks.Values)
            {
                c.BuildMesh(this);
                c.State = Chunk.ChunkState.Meshed;
                chunksReadyToUpload.Enqueue(c); // в очередь, не сразу!
            }
        }

        public void SaveWorld(string folderName)
        {
            RegionManager.SaveChunks(folderName, Chunks);
        }

        // Добавь эти поля в класс WorldClass:
        // private int _scanThrottleFrame = 0;
        // private const int SCAN_EVERY_N_FRAMES = 10;
        // private int _unloadThrottleFrame = 0;

        public void UpdateChunksAroundPlayer(Vector3 playerPos, Vector3 lookDir, int renderDistance)
        {
            int cx = (int)Math.Floor(playerPos.X / Chunk.SIZE);
            int cz = (int)Math.Floor(playerPos.Z / Chunk.SIZE);

            // ─── 1. UPLOAD (главный поток → GPU) ────────────────────────────────────────
            // Лимит по реальному времени операции, а не по кол-ву кадров
            int uploadedThisFrame = 0;
            var uploadSw = System.Diagnostics.Stopwatch.StartNew();

            while (chunksReadyToUpload.TryDequeue(out Chunk readyChunk))
            {
                var singleSw = System.Diagnostics.Stopwatch.StartNew();
                readyChunk.UploadIncremental(this, 16);
                singleSw.Stop();

                // Скользящее среднее времени одного upload
                _avgUploadMs = _avgUploadMs * 0.8f + (float)singleSw.Elapsed.TotalMilliseconds * 0.2f;

                if (_activeChunksSet.Add(readyChunk)) ActiveChunksList.Add(readyChunk);
                uploadedThisFrame++;

                // Адаптивный лимит: если один upload занял > 4ms — стоп, следующий в следующий кадр
                // Если средний upload быстрый (< 1ms) — можем грузить больше
                float dynamicBudget = Math.Max(4.0f, _avgUploadMs * 2.0f);
                if (uploadSw.Elapsed.TotalMilliseconds >= dynamicBudget) break;
                if (uploadedThisFrame >= _maxUploadsPerFrame) break;
            }

            // Автокоррекция _maxUploadsPerFrame раз в 120 кадров
            // Не от FPS — от реального среднего времени одного upload
            if (_scanThrottleFrame % 120 == 0)
            {
                if (_avgUploadMs < 1.0f) _maxUploadsPerFrame = Math.Min(8, _maxUploadsPerFrame + 1);
                else if (_avgUploadMs > 3.5f) _maxUploadsPerFrame = Math.Max(1, _maxUploadsPerFrame - 1);
            }

            if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording)
            {
                EarthBound.Diagnostics.AdvancedProfiler.UploadTimeMs += uploadSw.Elapsed.TotalMilliseconds;
                EarthBound.Diagnostics.AdvancedProfiler.UploadsCount += uploadedThisFrame;
            }

            // ─── 2. РЕМЕШ ИЗМЕНЁННЫХ ЧАНКОВ ─────────────────────────────────────
            while (activeRemeshTasks < MAX_REMESH_TASKS && chunksToRemesh.TryDequeue(out Chunk cToUpdate))
            {
                cToUpdate.IsQueuedForRemesh = false;
                if (!Chunks.ContainsKey(cToUpdate.Coord)) continue;

                System.Threading.Interlocked.Increment(ref activeRemeshTasks);
                Chunk captured = cToUpdate; // захват для лямбды
                Task.Run(() =>
                {
                    try
                    {
                        // ОТМЕНЯЕМ РЕМЕШ, ЕСЛИ ЧАНК ОСТАЛСЯ ДАЛЕКО ПОЗАДИ
                        if (Math.Abs(captured.Coord.X - cx) > renderDistance + 1 || Math.Abs(captured.Coord.Y - cz) > renderDistance + 1)
                            return;

                        if (Chunks.ContainsKey(captured.Coord))
                        {
                            captured.BuildMesh(this);
                            chunksReadyToUpload.Enqueue(captured);
                        }
                    }
                    catch (Exception ex) { Console.WriteLine($"[REMESH ERROR] {ex.Message}"); }
                    finally { System.Threading.Interlocked.Decrement(ref activeRemeshTasks); }
                });
            }

            // ─── 3. ПОИСК НОВЫХ ЧАНКОВ (throttle: раз в 10 кадров) ──────────────
            // Каждый кадр сканировать 289+ позиций — дорого, незачем
            _scanThrottleFrame++;
            if (_scanThrottleFrame >= 3 && chunksToGenerate.Count < 32)

            {
                _scanThrottleFrame = 0;
                _missingChunks.Clear();

                for (int x = cx - renderDistance; x <= cx + renderDistance; x++)
                    for (int z = cz - renderDistance; z <= cz + renderDistance; z++)
                    {
                        Vector2i coord = new Vector2i(x, z);
                        if (!Chunks.ContainsKey(coord) && !chunksBeingProcessed.ContainsKey(coord))
                            _missingChunks.Add(coord);
                    }

                if (_missingChunks.Count > 0)
                {
                    // Предвычисляем viewDir один раз
                    Vector2 viewDir2D = new Vector2(lookDir.X, lookDir.Z);
                    if (viewDir2D.LengthSquared > 0.001f) viewDir2D = Vector2.Normalize(viewDir2D);

                    _missingChunks.Sort((a, b) =>
                    {
                        // Дистанция от игрока (квадрат)
                        float distA = (a.X - cx) * (a.X - cx) + (a.Y - cz) * (a.Y - cz);
                        float distB = (b.X - cx) * (b.X - cx) + (b.Y - cz) * (b.Y - cz);

                        // Плавный бонус за направление: чем больше dot — тем сильнее приоритет
                        // Диапазон dot: [-1, 1] → бонус: [0, 1.0] умноженный на дистанцию
                        Vector2 dirA = new Vector2(a.X - cx, a.Y - cz);
                        if (dirA.LengthSquared > 0.001f)
                        {
                            float dot = Vector2.Dot(Vector2.Normalize(dirA), viewDir2D);
                            float bonus = (dot + 1f) * 0.5f; // 0..1, где 1 = прямо вперёд
                            distA *= (1f - bonus * 0.75f);   // до 75% скидки за "прямо вперёд"
                        }

                        Vector2 dirB = new Vector2(b.X - cx, b.Y - cz);
                        if (dirB.LengthSquared > 0.001f)
                        {
                            float dot = Vector2.Dot(Vector2.Normalize(dirB), viewDir2D);
                            float bonus = (dot + 1f) * 0.5f;
                            distB *= (1f - bonus * 0.75f);
                        }

                        return distA.CompareTo(distB);
                    });

                    foreach (var coord in _missingChunks)
                    {
                        chunksBeingProcessed.TryAdd(coord, 1);
                        chunksToGenerate.Enqueue(coord);
                    }
                }
            }

            // ─── 4. ГЕНЕРАЦИЯ НОВЫХ ЧАНКОВ ───────────────────────────────────────
            int generationsThisFrame = 0;
            while (activeGenTasks < MAX_GEN_TASKS && generationsThisFrame < MAX_GEN_TASKS
                 && chunksToGenerate.TryDequeue(out Vector2i targetCoord))
            {
                generationsThisFrame++;
                System.Threading.Interlocked.Increment(ref activeGenTasks);
                Vector2i captured = targetCoord; // захват для лямбды

                Task.Run(() =>
                {
                    try
                    {
                        // ОТМЕНЯЕМ ГЕНЕРАЦИЮ, ЕСЛИ ИГРОК УЖЕ УЛЕТЕЛ ДАЛЬШЕ
                        if (Math.Abs(captured.X - cx) > renderDistance + 1 ||
                            Math.Abs(captured.Y - cz) > renderDistance + 1)
                        {
                            chunksBeingProcessed.TryRemove(captured, out _);
                            return; // finally сделает Decrement
                        }

                        if (Chunks.ContainsKey(captured))
                        {
                            chunksBeingProcessed.TryRemove(captured, out _);
                            return; // finally сделает Decrement
                        }

                        System.Diagnostics.Stopwatch genSw = null;
                        if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording)
                            genSw = System.Diagnostics.Stopwatch.StartNew();

                        // Стадия 1: Empty → Generated
                        Chunk c = new Chunk(captured);
                        c.GenerateBlocks(this);
                        c.State = Chunk.ChunkState.Generated;

                        if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording && genSw != null)
                        {
                            EarthBound.Diagnostics.AdvancedProfiler.TerrainGenTimeMs += genSw.Elapsed.TotalMilliseconds;
                            genSw.Restart();
                        }

                        if (!Chunks.TryAdd(captured, c))
                        {
                            chunksBeingProcessed.TryRemove(captured, out _);
                            return; // finally сделает Decrement
                        }

                        // Стадия 2: Generated → Lit
                        lighting.InitializeSunlight(c);
                        if (Chunks.ContainsKey(new Vector2i(captured.X + 1, captured.Y))) UpdateBorderLight(captured, new Vector2i(1, 0));
                        if (Chunks.ContainsKey(new Vector2i(captured.X - 1, captured.Y))) UpdateBorderLight(captured, new Vector2i(-1, 0));
                        if (Chunks.ContainsKey(new Vector2i(captured.X, captured.Y + 1))) UpdateBorderLight(captured, new Vector2i(0, 1));
                        if (Chunks.ContainsKey(new Vector2i(captured.X, captured.Y - 1))) UpdateBorderLight(captured, new Vector2i(0, -1));
                        c.State = Chunk.ChunkState.Lit;

                        if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording && genSw != null)
                        {
                            genSw.Stop();
                            EarthBound.Diagnostics.AdvancedProfiler.LightCalcTimeMs += genSw.Elapsed.TotalMilliseconds;
                        }

                        // Соседи на ремеш
                        QueueUpdate(new Vector2i(captured.X + 1, captured.Y));
                        QueueUpdate(new Vector2i(captured.X - 1, captured.Y));
                        QueueUpdate(new Vector2i(captured.X, captured.Y + 1));
                        QueueUpdate(new Vector2i(captured.X, captured.Y - 1));

                        // Стадия 3: Lit → Meshed → в очередь на upload
                        c.BuildMesh(this);
                        c.State = Chunk.ChunkState.Meshed;
                        chunksReadyToUpload.Enqueue(c);
                    }
                    catch (Exception ex) { Console.WriteLine($"[WORKER ERROR] {ex.Message}"); }
                    finally
                    {
                        // Единственное место где делаем Decrement — всегда срабатывает
                        chunksBeingProcessed.TryRemove(captured, out _);
                        System.Threading.Interlocked.Decrement(ref activeGenTasks);
                    }
                });

                // ─── 5. ВЫГРУЗКА СТАРЫХ ЧАНКОВ (раз в 60 кадров) ────────────────────
                // Итерация по всему Chunks каждый кадр — дорого, мир не меняется так быстро
                _unloadThrottleFrame++;
                if (_unloadThrottleFrame < 60) return;
                _unloadThrottleFrame = 0;

                int unloadRadius = renderDistance + 2;
                foreach (var kvp in Chunks)
                {
                    if (Math.Abs(kvp.Key.X - cx) > unloadRadius || Math.Abs(kvp.Key.Y - cz) > unloadRadius)
                    {
                        if (Chunks.TryRemove(kvp.Key, out Chunk c))
                        {
                            ActiveChunksList.Remove(c);
                            _activeChunksSet.Remove(c);
                            c.modelVAO?.Delete(); c.modelVAO = null;
                            c.modelVBO_Pos?.Delete(); c.modelVBO_Pos = null;
                            c.modelVBO_UV?.Delete(); c.modelVBO_UV = null;
                            c.modelVBO_Color?.Delete(); c.modelVBO_Color = null;
                            c.modelVBO_Light?.Delete(); c.modelVBO_Light = null;
                            c.modelIBO?.Delete(); c.modelIBO = null;

                            if (c.ssboSolid != -1) { GL.DeleteBuffer(c.ssboSolid); c.ssboSolid = -1; }
                            if (c.ssboWater != -1) { GL.DeleteBuffer(c.ssboWater); c.ssboWater = -1; }
                            c.iboSolid?.Delete(); c.iboSolid = null;
                            c.iboWater?.Delete(); c.iboWater = null;
                        }
                    }
                }
            }
        }
        private float randomTickTimer = 0.0f;
        private float fireAnimTimer = 0.0f;

        // Кэш, чтобы не создавать новые списки 20 раз в секунду!
        private List<Vector2i> _cachedChunkKeys = new List<Vector2i>();
        private int _tickKeyCacheTimer = 100;
        private List<Vector3i> _currentLiquidBatch = new List<Vector3i>(500);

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
                foreach (var c in ActiveChunksList) if (c.HasFire) QueueUpdate(c.Coord);
            }

            // Обновляем список ключей только 1 раз в секунду, чтобы не мучить процессор
            _tickKeyCacheTimer++;
            if (_tickKeyCacheTimer > 20 || _cachedChunkKeys.Count == 0)
            {
                _cachedChunkKeys.Clear();
                for (int i = 0; i < ActiveChunksList.Count; i++) _cachedChunkKeys.Add(ActiveChunksList[i].Coord);
                _tickKeyCacheTimer = 0;
            }

            if (_cachedChunkKeys.Count == 0) return;
            Random rnd = new Random();

            for (int i = 0; i < 3; i++)
            {
                Vector2i key = _cachedChunkKeys[rnd.Next(_cachedChunkKeys.Count)];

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

                if (oldType == BlockType.TALL_GRASS_TOP && type == BlockType.AIR)
                {
                    if (GetBlock(new Vector3(x, y - 1, z)) == BlockType.TALL_GRASS)
                    {
                        SetBlock(x, y - 1, z, BlockType.AIR);
                    }
                }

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

            // Используем ОДИН закэшированный список вместо создания нового каждый раз
            _currentLiquidBatch.Clear();
            for (int i = 0; i < Math.Min(updatesToProcess, 500); i++)
            {
                if (activeLiquidQueue.Count > 0)
                {
                    Vector3i pos = activeLiquidQueue.Dequeue();
                    liquidUpdateSet.Remove(pos);
                    _currentLiquidBatch.Add(pos);
                }
            }

            foreach (var pos in _currentLiquidBatch) ProcessSingleLiquidBlock(pos, emitter);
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
            if (by < 0 || by >= Chunk.HEIGHT) return 0;

            int cx = bx >> 4;
            int cz = bz >> 4;
            Vector2i chunkCoord = new Vector2i(cx, cz);

            if (Chunks.TryGetValue(chunkCoord, out Chunk c))
            {
                return c.GetBlockData(bx & 15, by, bz & 15);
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
                // ОПТИМИЗАЦИЯ: Не ремешим чанки, которые еще даже не освещены (они сами сремешатся в конвейере)
                if (c.State < Chunk.ChunkState.Lit) return;

                if (!c.IsQueuedForRemesh)
                {
                    c.IsQueuedForRemesh = true;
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
            if (by < 0 || by >= Chunk.HEIGHT) return BlockType.AIR;

            int cx = bx >> 4;
            int cz = bz >> 4;
            Vector2i chunkCoord = new Vector2i(cx, cz);

            if (Chunks.TryGetValue(chunkCoord, out Chunk c))
            {
                return c.GetBlockType(bx & 15, by, bz & 15);
            }
            return BlockType.AIR;
        }

        public void RenderSolid(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array, HZBManager hzb)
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

            System.Diagnostics.Stopwatch cullSw = null;
            if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording) cullSw = System.Diagnostics.Stopwatch.StartNew();

            _visibleSolid.Clear();
            foreach (var chunk in ActiveChunksList)
            {
                if (chunk.State != Chunk.ChunkState.Ready || !chunk.HasSolidMesh || chunk.ssboSolid == -1) continue;

                float dx = camPos.X - (chunk.Position.X + 8f);
                float dz = camPos.Z - (chunk.Position.Z + 8f);
                if (dx * dx + dz * dz > maxDistSq) continue;

                if (viewFrustum.Intersects(chunk.AABB))
                    _visibleSolid.Add(chunk);
            }

            if (EarthBound.Diagnostics.AdvancedProfiler.IsRecording && cullSw != null)
            {
                cullSw.Stop();
                EarthBound.Diagnostics.AdvancedProfiler.CullingTimeMs += cullSw.Elapsed.TotalMilliseconds;
            }

            _drawListSolid.Clear();
            bool cullLimitReached = false;
            int cullCount = 0;

            foreach (var chunk in _visibleSolid)
            {
                if (cullLimitReached) break; // ← теперь выходим из ВНЕШНЕГО тоже
                for (int band = 0; band < 16; band++)
                {
                    if (chunk.SolidBandCounts[band] == 0) continue;

                    float minY = band * 16f;
                    float maxY = minY + 16f;
                    if (!viewFrustum.IsBoxVisible(
                        chunk.Position.X, minY, chunk.Position.Z,
                        chunk.Position.X + 16, maxY, chunk.Position.Z + 16)) continue;

                    if (cullCount >= HZBManager.MAX_CULL_COUNT)
                    {
                        cullLimitReached = true;
                        break;
                    }

                    _drawListSolid.Add((chunk, band));
                    cullCount++;
                }
            }

            shader.Bind();
            GL.BindVertexArray(ssboVaoId);

            Chunk currentBound = null;
            for (int i = 0; i < cullCount; i++)
            {
                var item = _drawListSolid[i];
                if (currentBound != item.chunk)
                {
                    currentBound = item.chunk;
                    GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, currentBound.ssboSolid);
                    GL.Uniform3(_chunkPosLocSolid, currentBound.Position);
                    currentBound.iboSolid.Bind();
                }
                GL.DrawElements(PrimitiveType.Triangles, currentBound.SolidBandCounts[item.band], DrawElementsType.UnsignedInt, currentBound.SolidBandOffsets[item.band]);
            }
        }

        public void RenderTransparent(ShaderProgram shader, Matrix4 viewProjection, Vector3 camPos, TextureArray array, HZBManager hzb)
        {
            viewFrustum.Update(viewProjection);
            shader.Bind();
            Chunk.BindChunkTexture(array);

            if (_chunkPosLocWater == -1) _chunkPosLocWater = GL.GetUniformLocation(shader.ID, "chunkPos");

            float maxDistSq = (Settings.RenderDistance * Chunk.SIZE) + 16f;
            maxDistSq *= maxDistSq;

            _visibleTransparent.Clear();
            foreach (var c in ActiveChunksList)
            {
                if (c.State != Chunk.ChunkState.Ready || !c.HasWaterMesh || c.ssboWater == -1) continue;

                float dx = camPos.X - (c.Position.X + 8f);
                float dz = camPos.Z - (c.Position.Z + 8f);
                if (dx * dx + dz * dz > maxDistSq) continue;
                if (!viewFrustum.Intersects(c.AABB)) continue;

                _visibleTransparent.Add(c);
            }

            // Use class field _lastCamPos instead of local parameter camPos to prevent GC closure allocation
            _visibleTransparent.Sort((a, b) =>
            {
                float dA = (a.Position.X + 8f - _lastCamPos.X) * (a.Position.X + 8f - _lastCamPos.X) + (a.Position.Z + 8f - _lastCamPos.Z) * (a.Position.Z + 8f - _lastCamPos.Z);
                float dB = (b.Position.X + 8f - _lastCamPos.X) * (b.Position.X + 8f - _lastCamPos.X) + (b.Position.Z + 8f - _lastCamPos.Z) * (b.Position.Z + 8f - _lastCamPos.Z);
                return dB.CompareTo(dA);
            });

            _drawListWater.Clear();
            bool cullLimitReached = false;
            int cullCount = 0;

            foreach (var chunk in _visibleTransparent)
            {
                if (cullLimitReached) break;
                for (int band = 0; band < 16; band++)
                {
                    if (chunk.WaterBandCounts[band] == 0) continue;

                    float minY = band * 16f;
                    float maxY = minY + 16f;
                    if (!viewFrustum.IsBoxVisible(
                        chunk.Position.X, minY, chunk.Position.Z,
                        chunk.Position.X + 16, maxY, chunk.Position.Z + 16)) continue;

                    if (cullCount >= HZBManager.MAX_CULL_COUNT)
                    {
                        cullLimitReached = true;
                        break;
                    }

                    _drawListWater.Add((chunk, band));
                    cullCount++;
                }
            }


            shader.Bind();
            GL.BindVertexArray(ssboVaoId);

            Chunk currentBound = null;
            for (int i = 0; i < cullCount; i++)
            {
                var item = _drawListWater[i];
                if (currentBound != item.chunk)
                {
                    currentBound = item.chunk;
                    GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, currentBound.ssboWater);
                    GL.Uniform3(_chunkPosLocWater, currentBound.Position);
                    currentBound.iboWater.Bind();
                }
                GL.DrawElements(PrimitiveType.Triangles, currentBound.WaterBandCounts[item.band], DrawElementsType.UnsignedInt, currentBound.WaterBandOffsets[item.band]);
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

            int cx = x >> 4;
            int cz = z >> 4;

            if (Chunks.TryGetValue(new Vector2i(cx, cz), out Chunk c))
            {
                return c.GetSunLight(x & 15, y, z & 15);
            }
            return 0;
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

            int cx = x >> 4;
            int cz = z >> 4;

            if (Chunks.TryGetValue(new Vector2i(cx, cz), out Chunk c))
            {
                return c.GetBlockLight(x & 15, y, z & 15);
            }
            return 0;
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