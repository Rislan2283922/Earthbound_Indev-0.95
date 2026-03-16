using EarthBound.World.Blocks;
using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public class TerrainGenerator
    {
        private int m_seed;

        // Каждое ядро получит свою независимую копию шума!
        [ThreadStatic]
        private static FastNoiseLite _threadNoise;

        private FastNoiseLite GetSafeNoise()
        {
            if (_threadNoise == null) _threadNoise = new FastNoiseLite(m_seed);
            _threadNoise.SetSeed(m_seed);
            return _threadNoise;
        }

        // Константы из Survivalcraft (Оригинальные значения)
        public const int OceanLevel = 64;
        private const float TGDensityBias = 57f;
        private const float TGHeightBias = 12f; // БЫЛО 1f. ТЕПЕРЬ МАТЕРИКИ ВЫСОКО! (Никаких случайных морей на равнинах)
        private const float TGHillsStrength = 18f;
        private const float TGMountainsStrength = 65f;
        private const float TGTurbulenceStrength = 13f;
        private const float TGTurbulenceTopOffset = 3f;
        private const float TGTurbulencePower = 0.5f;


        // Смещения
        private Vector2 m_mountainsOffset;
        private Vector2 m_temperatureOffset;
        private Vector2 m_humidityOffset;
        private Vector2 m_oceanCorner;

        public TerrainGenerator(int seed)
        {
            m_seed = seed;
            Random rnd = new Random(seed);
            m_mountainsOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_temperatureOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_humidityOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));

            // ЖЕСТКО ГАРАНТИРУЕМ, ЧТО ТОЧКА 0,0 ЭТО ЦЕНТР МАТЕРИКА
            m_oceanCorner = new Vector2(-5000, -5000);
        }

        // === ПУБЛИЧНЫЕ МЕТОДЫ ДЛЯ WorldClass ===
        public float CalculateHeight(float x, float z) => CalculateHeightSC(x, z);
        // Возвращает плавно сглаженную температуру [0..1]
        // Биlinear-сэмплинг: берём 5 точек вокруг и усредняем с весами
        public float GetTemperature(float x, float z)
        {
            const float BLEND_R = 80f; // радиус смешивания в блоках
            float t = CalculateTemperature(x, z) / 15f;
            float t1 = CalculateTemperature(x + BLEND_R, z) / 15f;
            float t2 = CalculateTemperature(x - BLEND_R, z) / 15f;
            float t3 = CalculateTemperature(x, z + BLEND_R) / 15f;
            float t4 = CalculateTemperature(x, z - BLEND_R) / 15f;
            // Центр весит больше, но соседи тянут к себе — плавный переход
            return (t * 4f + t1 + t2 + t3 + t4) / 8f;
        }

        public float GetHumidity(float x, float z)
        {
            const float BLEND_R = 80f;
            float h = CalculateHumidity(x, z) / 15f;
            float h1 = CalculateHumidity(x + BLEND_R, z) / 15f;
            float h2 = CalculateHumidity(x - BLEND_R, z) / 15f;
            float h3 = CalculateHumidity(x, z + BLEND_R) / 15f;
            float h4 = CalculateHumidity(x, z - BLEND_R) / 15f;
            return (h * 4f + h1 + h2 + h3 + h4) / 8f;
        }

        // === ГЛАВНЫЙ МЕТОД ЗАПОЛНЕНИЯ ===
        public void FillChunk(Chunk chunk)
        {
            // 1. Генерируем ландшафт методом Density Grid
            GenerateTerrainDensity(chunk);

            // 2. Пещеры (Улучшенные)
            CarveCaves(chunk);

            // 3. Биомы и поверхность
            GenerateSurface(chunk);

            // 4. Руды и Гравий (НОВОЕ)
            GenerateOres(chunk);

            // 5. Деревья и растения
            DecorateChunk(chunk);
        }


        // --- 1. DENSITY GRID (СУРВАЙВАЛКРАФТ ЯДРО) ---
        private void GenerateTerrainDensity(Chunk chunk)
        {
            int sizeX = Chunk.SIZE;
            int sizeZ = Chunk.SIZE;
            int sizeY = Chunk.HEIGHT;
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            int stepX = 4;
            int stepZ = 4;
            int stepY = 8;

            int nodesX = sizeX / stepX + 1;
            int nodesZ = sizeZ / stepZ + 1;
            int nodesY = sizeY / stepY + 1;

            float[,,] densityGrid = new float[nodesX, nodesY, nodesZ];

            for (int x = 0; x < nodesX; x++)
            {
                for (int z = 0; z < nodesZ; z++)
                {
                    int wx = chunkX + x * stepX;
                    int wz = chunkZ + z * stepZ;

                    float height = CalculateHeightSC(wx, wz);
                    float mountainFactor = CalculateMountainRangeFactor(wx, wz);

                    float turbulenceZero = 0.84f;
                    float minTurbulence = 0.04f;
                    float turbulenceFactor = MathUtils.Lerp(minTurbulence, 1f, MathUtils.Squish(mountainFactor, turbulenceZero, 1f));

                    for (int y = 0; y < nodesY; y++)
                    {
                        int wy = y * stepY;

                        // 3D шум для турбулентности (создает навесы)
                        float noiseVal = GetNoise3D(wx, wy + 1000, wz, 0.008f, 3) * 2f - 1f;
                        float heightDiff = height - TGTurbulenceTopOffset - wy;

                        float turbulence = MathUtils.Lerp(0f, TGTurbulenceStrength * turbulenceFactor, MathUtils.Saturate(heightDiff * 0.2f))
                                           * MathUtils.PowSign(noiseVal, TGTurbulencePower);

                        // Главная формула плотности
                        float density = height - (wy + turbulence);
                        density += MathUtils.Max(4f * (TGDensityBias - wy), 0f);

                        // ВОТ ОНА СУКА! ТА САМАЯ СТРОЧКА!
                        densityGrid[x, y, z] = density;
                    }
                }
            }

            for (int x = 0; x < sizeX; x++)
            {
                int gX = x / stepX; float fX = (float)(x % stepX) / stepX;
                for (int z = 0; z < sizeZ; z++)
                {
                    int gZ = z / stepZ; float fZ = (float)(z % stepZ) / stepZ;
                    for (int y = 0; y < sizeY; y++)
                    {
                        int gY = y / stepY; float fY = (float)(y % stepY) / stepY;

                        float d000 = densityGrid[gX, gY, gZ];
                        float d100 = densityGrid[gX + 1, gY, gZ];
                        float d010 = densityGrid[gX, gY + 1, gZ];
                        float d110 = densityGrid[gX + 1, gY + 1, gZ];
                        float d001 = densityGrid[gX, gY, gZ + 1];
                        float d101 = densityGrid[gX + 1, gY, gZ + 1];
                        float d011 = densityGrid[gX, gY + 1, gZ + 1];
                        float d111 = densityGrid[gX + 1, gY + 1, gZ + 1];

                        float lerpY0 = MathUtils.Lerp(MathUtils.Lerp(d000, d100, fX), MathUtils.Lerp(d010, d110, fX), fY);
                        float lerpY1 = MathUtils.Lerp(MathUtils.Lerp(d001, d101, fX), MathUtils.Lerp(d011, d111, fX), fY);
                        float density = MathUtils.Lerp(lerpY0, lerpY1, fZ);

                        BlockType type = BlockType.AIR;

                        if (density > 0)
                        {
                            type = BlockType.STONE;
                        }
                        else
                        {
                            if (y <= OceanLevel) type = BlockType.WATER;
                        }

                        if (y == 0) type = BlockType.BEDROCK;

                        chunk.SetBlock(x, y, z, type);
                    }
                }
            }
        }

        // --- 2. ПЕЩЕРЫ (WORMS) ---
        private void CarveCaves(Chunk chunk)
        {
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int wx = chunkX + x;
                    int wz = chunkZ + z;

                    float surfaceHeight = CalculateHeightSC(wx, wz);

                    // --- КАНЬОН: вычисляем один раз на колонку ---
                    float canyonNoise = GetNoiseSC(wx * 0.8f, wz * 0.8f, 0.004f, 2);
                    // Каньон там где шум близко к 0 (изолиния)
                    float canyonEdge = MathF.Abs(canyonNoise);
                    bool inCanyon = canyonEdge < 0.06f;
                    float canyonDepth = inCanyon
                        ? MathHelper.Lerp(30f, 8f, canyonEdge / 0.06f) // 8..30 блоков глубины
                        : 0f;
                    // Каньоны только на материке, не под водой
                    if (surfaceHeight < OceanLevel + 5f) inCanyon = false;

                    for (int y = 1; y < Chunk.HEIGHT; y++)
                    {
                        float depth = surfaceHeight - y;

                        // --- КАНЬОН ---
                        if (inCanyon && y > surfaceHeight - canyonDepth && y <= (int)surfaceHeight - 1)
                        {
                            BlockType cb = chunk.GetBlockType(x, y, z);
                            if (cb != BlockType.AIR && cb != BlockType.WATER && cb != BlockType.BEDROCK)
                            {
                                // Стены каньона — слегка неровные через доп шум
                                float wallNoise = GetNoise3D(wx, y, wz, 0.06f, 1);
                                float halfW = MathHelper.Lerp(1.5f, 3.5f, canyonDepth / 30f);
                                // ширина у дна уже, у верха шире
                                float yRatio = (y - (surfaceHeight - canyonDepth)) / canyonDepth;
                                float width = halfW * yRatio + wallNoise * 1.5f;
                                // Используем canyonEdge как "расстояние до центра" — 
                                // режем только если мы реально в теле каньона
                                if (canyonEdge < width * 0.06f / halfW)
                                    chunk.SetBlock(x, y, z, BlockType.AIR);
                            }
                            continue;
                        }

                        if (depth < 8) continue;
                        if (surfaceHeight < OceanLevel && depth < 20) continue;

                        BlockType current = chunk.GetBlockType(x, y, z);
                        if (current != BlockType.STONE && current != BlockType.DIRT && current != BlockType.GRAVEL) continue;

                        float depthFactor = MathUtils.Clamp(depth / 40.0f, 0f, 1f);

                        // --- БОЛЬШИЕ ЗАЛЫ (новый низкочастотный шум) ---
                        float nHall = GetNoise3D(wx, y * 0.7f, wz, 0.007f, 2);
                        bool isHall = nHall > MathHelper.Lerp(0.96f, 0.72f, depthFactor);

                        // --- ОБЫЧНЫЕ ПЕЩЕРЫ ---
                        float n1 = GetNoise3D(wx, y * 1.5f, wz, 0.015f, 2);
                        bool isBigCave = n1 > MathHelper.Lerp(0.95f, 0.53f, depthFactor);

                        // --- ТОННЕЛИ ---
                        float n2 = GetNoise3D(wx + 123, y, wz + 456, 0.035f, 1);
                        float worm = 0.03f * depthFactor;
                        bool isTunnel = n2 > 0.7f - worm && n2 < 0.7f + worm;

                        if (isHall || isBigCave || isTunnel)
                        {
                            chunk.SetBlock(x, y, z, BlockType.AIR);
                            if (y < 9) chunk.SetBlock(x, y, z, BlockType.LAVA);

                            // --- СТАЛАКТИТЫ И СТАЛАГМИТЫ в залах ---
                            if (isHall && y > 15)
                            {
                                // Сталактит сверху
                                float stNoise = GetNoise3D(wx * 3f, y, wz * 3f, 0.12f, 1);
                                if (stNoise > 0.72f && y + 1 < Chunk.HEIGHT)
                                {
                                    BlockType above = chunk.GetBlockType(x, y + 1, z);
                                    if (above == BlockType.STONE)
                                    {
                                        int len = (int)(stNoise * 4f) - 1; // 1..2 блока
                                        for (int s = 1; s <= len && y - s > 0; s++)
                                            if (chunk.GetBlockType(x, y - s, z) == BlockType.AIR)
                                                chunk.SetBlock(x, y - s, z, BlockType.STONE);
                                    }
                                }
                                // Сталагмит снизу
                                float sgNoise = GetNoise3D(wx * 3f + 77, y, wz * 3f + 77, 0.12f, 1);
                                if (sgNoise > 0.75f && y > 1)
                                {
                                    BlockType below = chunk.GetBlockType(x, y - 1, z);
                                    if (below == BlockType.STONE)
                                    {
                                        chunk.SetBlock(x, y, z, BlockType.STONE); // не вырезаем этот блок
                                    }
                                }
                            }
                        }
                    }

                    // --- ВХОДЫ В ПЕЩЕРЫ ---
                    // Ищем: есть ли пещера неглубоко под поверхностью?
                    int surfaceY = (int)surfaceHeight;
                    if (surfaceY <= 0 || surfaceY >= Chunk.HEIGHT - 2) continue;
                    if (surfaceHeight < OceanLevel + 3f) continue; // Не под водой

                    // Проверяем есть ли воздух в 4..14 блоках под поверхностью
                    int caveY = -1;
                    for (int scanY = surfaceY - 4; scanY >= surfaceY - 14 && scanY > 2; scanY--)
                    {
                        if (chunk.GetBlockType(x, scanY, z) == BlockType.AIR)
                        {
                            caveY = scanY;
                            break;
                        }
                    }

                    if (caveY < 0) continue;

                    // Рандом на вход — не каждая колонка над пещерой становится входом
                    // Используем детерминированный рандом от координат
                    float entranceNoise = GetNoise3D(wx * 5f, 0f, wz * 5f, 0.08f, 1);
                    if (entranceNoise < 0.78f) continue;

                    // Прокапываем шахт от поверхности до пещеры
                    for (int ey = caveY + 1; ey <= surfaceY; ey++)
                    {
                        BlockType eb = chunk.GetBlockType(x, ey, z);
                        if (eb != BlockType.AIR && eb != BlockType.WATER && eb != BlockType.BEDROCK)
                            chunk.SetBlock(x, ey, z, BlockType.AIR);
                    }
                }
            }
        }

        // --- 3. ПОВЕРХНОСТЬ (БИОМЫ) ---
        private void GenerateSurface(Chunk chunk)
        {
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int wx = chunkX + x;
                    int wz = chunkZ + z;

                    float temp = GetTemperature(wx, wz);
                    float hum = GetHumidity(wx, wz);

                    // Ищем верхний камень
                    int surfaceY = -1;
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType t = chunk.GetBlockType(x, y, z);
                        if (t != BlockType.AIR && t != BlockType.WATER)
                        {
                            surfaceY = y;
                            break;
                        }
                    }

                    if (surfaceY <= 0) continue;

                    BlockType current = chunk.GetBlockType(x, surfaceY, z);
                    if (current != BlockType.STONE) continue;

                    BlockType above = chunk.GetBlockType(x, surfaceY + 1, z);
                    bool underwater = (above == BlockType.WATER);

                    BlockType top = BlockType.GRASS;
                    BlockType fill = BlockType.DIRT;

                    // Биомы
                    if (underwater)
                    {
                        // Дно океана
                        top = BlockType.GRAVEL; fill = BlockType.GRAVEL;
                        if (hum > 0.6f) { top = BlockType.DIRT; fill = BlockType.DIRT; } // Болото/Глина
                        else if (hum < 0.4f) { top = BlockType.SAND; fill = BlockType.SAND; } // Песчаное дно
                    }
                    else
                    {
                        // --- ИСПРАВЛЕНИЕ: Пляж ---
                        // Песок только если мы РЕАЛЬНО у воды (уровень моря или ниже).
                        // Если выше (65+), то трава. Это уберет "сухие" песчаные ямы.
                        if (surfaceY <= OceanLevel && temp > 0.3f)
                        {
                            top = BlockType.SAND; fill = BlockType.SAND;
                        }
                        // Снег (Холодно)
                        else if (temp < 0.3f)
                        {
                            top = BlockType.SNOW; fill = BlockType.DIRT;
                        }
                        // Пустыня (Жарко + Сухо)
                        else if (temp > 0.7f && hum < 0.3f)
                        {
                            top = BlockType.SAND; fill = BlockType.SANDSTONE;
                        }
                        // Обычный (Равнина / Лес)
                        else
                        {
                            top = BlockType.GRASS; fill = BlockType.DIRT;
                        }
                    }

                    chunk.SetBlock(x, surfaceY, z, top);
                    for (int d = 1; d < 4; d++)
                    {
                        if (surfaceY - d > 0 && chunk.GetBlockType(x, surfaceY - d, z) == BlockType.STONE)
                            chunk.SetBlock(x, surfaceY - d, z, fill);
                    }

                    // --- ИСПРАВЛЕНИЕ: ЛЕДЯНЫЕ ОКЕАНЫ (ПОЛНЫЙ ФРИЗ) ---
                    // Если биом холодный, мы просто проверяем блок на высоте уровня моря (OceanLevel).
                    // Нам плевать, насколько глубоко там дно. Если там вода — превращаем её в лед!
                    if (temp < 0.45f)
                    {
                        if (chunk.GetBlockType(x, OceanLevel, z) == BlockType.WATER)
                        {
                            chunk.SetBlock(x, OceanLevel, z, BlockType.ICE);
                        }
                    }
                }
            }
        }

        // --- 4. ДЕКОРАЦИИ ---
        private void DecorateChunk(Chunk chunk)
        {
            Random rnd = new Random(chunk.Coord.GetHashCode());
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            int temp = CalculateTemperature(chunkX + 8, chunkZ + 8);
            int hum = CalculateHumidity(chunkX + 8, chunkZ + 8);

            int treeCount = 0;
            bool snowy = false;

            if (temp < 4) { snowy = true; treeCount = 2; }
            else if (temp > 10 && hum < 7) { treeCount = 0; }
            else if (hum > 8) treeCount = 10;
            else treeCount = 1;

            // Список уже поставленных деревьев в этом чанке
            List<Vector2> placedTrees = new List<Vector2>();

            for (int i = 0; i < treeCount; i++)
            {
                int x = rnd.Next(3, Chunk.SIZE - 3);
                int z = rnd.Next(3, Chunk.SIZE - 3);

                // ПРОВЕРКА: Не слишком ли близко к другому дереву?
                bool tooClose = false;
                foreach (var pos in placedTrees)
                {
                    if (Vector2.Distance(new Vector2(x, z), pos) < 4.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue; // Пропускаем, ищем другое место

                for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
                {
                    BlockType b = chunk.GetBlockType(x, y, z);
                    BlockType up = chunk.GetBlockType(x, y + 1, z);

                    if ((b == BlockType.GRASS || b == BlockType.DIRT || b == BlockType.SNOW) && up == BlockType.AIR)
                    {
                        GenerateTree(chunk, x, y + 1, z, rnd, snowy);
                        placedTrees.Add(new Vector2(x, z)); // Запоминаем, что тут растет дерево
                        break;
                    }
                }
            }

            // Добавляем цветы и кусты
            if (temp > 4 && hum > 4)
            {
                int flowerCount = rnd.Next(2, 8);
                for (int i = 0; i < flowerCount; i++)
                {
                    BlockType flower = rnd.Next(2) == 0 ? BlockType.FLOWER_RED : BlockType.FLOWER_YELLOW;
                    PlacePlant(chunk, rnd, flower, BlockType.GRASS);
                }
            }
            // Мертвые кусты в пустыне
            if (temp > 10 && hum < 7)
            {
                int bushCount = rnd.Next(2, 5);
                for (int i = 0; i < bushCount; i++) PlacePlant(chunk, rnd, BlockType.DEAD_BUSH, BlockType.SAND);
            }
        }

        private void GenerateTree(Chunk chunk, int x, int y, int z, Random rnd, bool snowy)
        {
            int h = rnd.Next(4, 7);

            // Проверка, влезет ли дерево по высоте
            if (y + h + 2 >= Chunk.HEIGHT) return;

            // Ствол
            for (int i = 0; i < h; i++) chunk.SetBlock(x, y + i, z, BlockType.LOG);

            if (snowy)
            {
                // ИДЕАЛЬНАЯ СИММЕТРИЧНАЯ ЁЛКА
                int leafStart = y + h - 4; // Листва начинается ниже верхушки
                if (leafStart < y + 1) leafStart = y + 1; // Защита для низких деревьев

                int top = y + h - 1; // Верхний блок ствола
                int radius = 1;

                // 1. Самая верхушка (Шпиль из 1 блока листвы + снег)
                if (top + 1 < Chunk.HEIGHT)
                {
                    chunk.SetBlock(x, top + 1, z, BlockType.LEAVES);
                    chunk.SetBlock(x, top + 2, z, BlockType.SNOW_LAYER);
                }

                // 2. Слои веток (идем сверху вниз)
                for (int ly = top; ly >= leafStart; ly--)
                {
                    for (int lx = x - radius; lx <= x + radius; lx++)
                    {
                        for (int lz = z - radius; lz <= z + radius; lz++)
                        {
                            // Срезаем углы жестко и симметрично (без рандома!)
                            if (Math.Abs(lx - x) == radius && Math.Abs(lz - z) == radius) continue;

                            if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                            {
                                if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                                {
                                    chunk.SetBlock(lx, ly, lz, BlockType.LEAVES);

                                    // Снег на ветках ложится красивой шапкой
                                    if (ly + 1 < Chunk.HEIGHT && chunk.GetBlockType(lx, ly + 1, lz) == BlockType.AIR && rnd.NextDouble() < 0.7)
                                        chunk.SetBlock(lx, ly + 1, lz, BlockType.SNOW_LAYER);
                                }
                            }
                        }
                    }
                    // Чередуем радиус 1 и 2, чтобы ёлка расширялась книзу конусом
                    radius = (radius == 1) ? 2 : 1;
                }
            }
            else
            {
                // ДУБ (Для обычных биомов)
                int leafStart = y + h - 3;
                int top = y + h + 1;

                for (int ly = leafStart; ly <= top; ly++)
                {
                    int radius = (ly >= top - 1) ? 1 : 2;

                    for (int lx = x - radius; lx <= x + radius; lx++)
                    {
                        for (int lz = z - radius; lz <= z + radius; lz++)
                        {
                            if (lx == x && lz == z && ly < y + h) continue;
                            // Срезаем углы у кроны
                            if (Math.Abs(lx - x) == radius && Math.Abs(lz - z) == radius)
                            {
                                if (ly == top || rnd.NextDouble() > 0.5) continue;
                            }

                            if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                            {
                                if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                                    chunk.SetBlock(lx, ly, lz, BlockType.LEAVES);
                            }
                        }
                    }
                }
            }
        }

        private void PlacePlant(Chunk chunk, Random rnd, BlockType plant, BlockType soil)
        {
            int x = rnd.Next(Chunk.SIZE);
            int z = rnd.Next(Chunk.SIZE);
            for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
            {
                BlockType b = chunk.GetBlockType(x, y, z);
                BlockType up = chunk.GetBlockType(x, y + 1, z);
                if (b == soil && up == BlockType.AIR)
                {
                    chunk.SetBlock(x, y + 1, z, plant);
                    break;
                }
            }
        }

        // --- МАТЕША  ---

        private float CalculateHeightSC(float x, float z)
        {
            // Расстояние до океана
            float shoreX = CalculateOceanShoreX(z);
            float shoreZ = CalculateOceanShoreZ(x);
            float dist = MathUtils.Min(x - shoreX, z - shoreZ);

            // Факторы сглаживания берега
            float oceanFactor = MathUtils.Saturate(1f - 0.05f * MathUtils.Abs(dist));
            float islands = MathUtils.Saturate(MathUtils.Sin(0.017f * dist));
            float oceanDepth = MathUtils.Saturate(MathUtils.Saturate(-0.015f * dist) - 0.85f * islands);
            float coastalFlatness = MathUtils.Saturate(MathUtils.Saturate(0.05f * (-dist - 10f)) - islands);

            // Где находятся горные хребты? (от 0 до 1)
            float mountainFactor = CalculateMountainRangeFactor(x, z);

            // Базовые неровности равнин
            float n1 = (1f - oceanFactor) * (GetNoiseSC(x, z, 0.001f, 2) * 0.5f + 0.5f);
            float n2 = (1f - oceanFactor) * (GetNoiseSC(x, z, 0.0017f, 2) * 0.5f + 0.5f);

            // Ограничители для холмов и гор (горы растут только там, где mountainFactor > 0.85)
            float hillsMultiplier = (1f - coastalFlatness) * (1f - oceanFactor) * MathUtils.Clamp((mountainFactor - 0.6f) / 0.4f, 0f, 1f);
            float mountainsMultiplier = (1f - coastalFlatness) * MathUtils.Clamp((mountainFactor - 0.85f) / 0.15f, 0f, 1f);

            // Шумы для рельефа гор
            float hillsNoise = GetNoiseSC(x, z, 0.02f, 3);
            float mountainsNoise = GetNoiseSC(x, z, 0.004f, 4) * 1.5f;

            // Сборка высоты
            float baseH = -50f * oceanDepth + TGHeightBias;
            float plainsH = MathUtils.Lerp(0f, 8f, n1);
            float trenchesH = MathUtils.Lerp(0f, -6f, n2);

            float hills = TGHillsStrength * hillsMultiplier * hillsNoise;
            float mountains = TGMountainsStrength * mountainsMultiplier * mountainsNoise;

            return OceanLevel + baseH + plainsH + trenchesH + mountains + hills;
        }

        private float CalculateMountainRangeFactor(float x, float z)
        {
            // Использует "Ridge Noise" - хребты (модуль шума)
            float n = GetNoiseSC(x + m_mountainsOffset.X, z + m_mountainsOffset.Y, 0.0014f, 3);
            return 1f - MathUtils.Abs(n);
        }

        private int CalculateTemperature(float x, float z)
        {
            // 0.0006f вместо 0.0015f — биомы в ~2.5 раза крупнее
            float v = GetNoise(x + m_temperatureOffset.X, z + m_temperatureOffset.Y, 0.0006f, 3);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.6f) * 16f), 0, 15);
        }

        private int CalculateHumidity(float x, float z)
        {
            float v = GetNoise(x + m_humidityOffset.X, z + m_humidityOffset.Y, 0.0005f, 3);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.4f) * 16f), 0, 15);
        }

        private float CalculateOceanShoreX(float z)
        {
            return m_oceanCorner.X + 100f * GetNoise(z, 0f, 0.005f, 4);
        }
        private float CalculateOceanShoreZ(float x)
        {
            return m_oceanCorner.Y + 100f * GetNoise(0f, x, 0.005f, 4);
        }

        // --- WRAPPERS ---
        // --- WRAPPERS (ПОТОКОБЕЗОПАСНЫЕ) ---
        private float GetNoise(float x, float z, float freq, int octaves)
        {
            var noise = GetSafeNoise(); // Берем личный шум ядра
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(freq);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalOctaves(octaves);
            return (noise.GetNoise(x, z) + 1f) * 0.5f;
        }

        // Возвращает от -1 до 1
        private float GetNoiseSC(float x, float z, float freq, int octaves)
        {
            var noise = GetSafeNoise();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(freq);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalOctaves(octaves);
            return noise.GetNoise(x, z);
        }

        private float GetNoise3D(float x, float y, float z, float freq, int octaves)
        {
            var noise = GetSafeNoise();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(freq);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalOctaves(octaves);
            return (noise.GetNoise(x, y, z) + 1f) * 0.5f;
        }

        // --- ГЕНЕРАЦИЯ РУД ---
        private void GenerateOres(Chunk chunk)
        {
            Random rnd = new Random(m_seed + chunk.Coord.GetHashCode());

            // 1. УГОЛЬ (Часто, везде)
            // 20 жил на чанк, размер 8, высота 0-128
            GenerateOreVeins(chunk, rnd, BlockType.COAL_ORE, 20, 8, 0, 128);

            // 2. ЖЕЛЕЗО (Средне, ниже 64)
            // 20 жил, размер 6, высота 0-64
            GenerateOreVeins(chunk, rnd, BlockType.IRON_ORE, 20, 6, 0, 64);

            // 3. ЗОЛОТО (Редко, ниже 32)
            // 4 жилы, размер 5, высота 0-32
            GenerateOreVeins(chunk, rnd, BlockType.GOLD_ORE, 4, 5, 0, 32);

            // 4. АЛМАЗЫ (Очень редко, ниже 16)
            // 1 жила, размер 4, высота 0-16
            GenerateOreVeins(chunk, rnd, BlockType.DIAMOND_ORE, 1, 4, 0, 16);

            // 5. ГРАВИЙ (Пятна под землей, как руда)
            // 10 жил, размер 12 (большие пятна), высота 0-128
            GenerateOreVeins(chunk, rnd, BlockType.GRAVEL, 10, 12, 0, 128);

            // 6. ЗЕМЛЯ (Пятна под землей)
            GenerateOreVeins(chunk, rnd, BlockType.DIRT, 10, 14, 0, 128);
        }

        private void GenerateOreVeins(Chunk chunk, Random rnd, BlockType ore, int attempts, int size, int minY, int maxY)
        {
            for (int i = 0; i < attempts; i++)
            {
                int x = rnd.Next(Chunk.SIZE);
                int z = rnd.Next(Chunk.SIZE);
                int y = rnd.Next(minY, maxY);

                // Запускаем "червяка" руды
                GenerateVein(chunk, rnd, x, y, z, ore, size);
            }
        }

        private void GenerateVein(Chunk chunk, Random rnd, int startX, int startY, int startZ, BlockType ore, int size)
        {
            // Простая генерация пятна (сфера-подобная)
            for (int k = 0; k < size; k++)
            {
                // Случайное смещение от центра жилы
                int x = startX + rnd.Next(-1, 2);
                int y = startY + rnd.Next(-1, 2);
                int z = startZ + rnd.Next(-1, 2);

                // Корректируем центр для следующего блока (чтобы жила была связной)
                startX = x; startY = y; startZ = z;

                if (x >= 0 && x < Chunk.SIZE && z >= 0 && z < Chunk.SIZE && y >= 0 && y < Chunk.HEIGHT)
                {
                    // Руды замещают ТОЛЬКО камень
                    if (chunk.GetBlockType(x, y, z) == BlockType.STONE)
                    {
                        chunk.SetBlock(x, y, z, ore);
                    }
                }
            }
        }
    }
}