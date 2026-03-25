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
            const float BLEND_R = 350f; // ОГРОМНЫЙ радиус смешивания для реалистичности
            float t = CalculateTemperature(x, z) / 15f;
            float t1 = CalculateTemperature(x + BLEND_R, z) / 15f;
            float t2 = CalculateTemperature(x - BLEND_R, z) / 15f;
            float t3 = CalculateTemperature(x, z + BLEND_R) / 15f;
            float t4 = CalculateTemperature(x, z - BLEND_R) / 15f;
            return (t * 4f + t1 + t2 + t3 + t4) / 8f;
        }

        public float GetHumidity(float x, float z)
        {
            const float BLEND_R = 350f;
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
                        float density = height - wy;

                        // Считаем тяжелый 3D-шум ТОЛЬКО возле поверхности (+- 32 блока).
                        // Если мы глубоко в камне или высоко в небе — шум не нужен, это экономит 70% CPU!
                        if (Math.Abs(density) < 32f)
                        {
                            float noiseVal = GetNoise3D(wx, wy + 1000, wz, 0.008f, 3) * 2f - 1f;
                            float heightDiff = height - TGTurbulenceTopOffset - wy;
                            float turbulence = MathUtils.Lerp(0f, TGTurbulenceStrength * turbulenceFactor, MathUtils.Saturate(heightDiff * 0.2f))
                                               * MathUtils.PowSign(noiseVal, TGTurbulencePower);
                            density -= turbulence;
                        }

                        density += MathUtils.Max(4f * (TGDensityBias - wy), 0f);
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

                    // --- КАНЬОН: Сделали реже (0.015f вместо 0.06f) ---
                    float canyonNoise = GetNoiseSC(wx * 0.8f, wz * 0.8f, 0.003f, 2);
                    float canyonEdge = MathF.Abs(canyonNoise);
                    // Супер редкие каньоны — только 1 на ~200 чанков
                    bool inCanyon = canyonEdge < 0.0008f;
                    float canyonDepth = inCanyon
                        ? MathHelper.Lerp(30f, 12f, canyonEdge / 0.0008f)
                        : 0f;
                    // Только далеко от берега
                    if (surfaceHeight < OceanLevel + 15f) inCanyon = false;

                    for (int y = 1; y < Chunk.HEIGHT; y++)
                    {
                        float depth = surfaceHeight - y;

                        // --- КАНЬОН: Пробиваем до самого неба (surfaceHeight + 5) ---
                        if (inCanyon && y > surfaceHeight - canyonDepth && y <= (int)surfaceHeight + 5)
                        {
                            BlockType cb = chunk.GetBlockType(x, y, z);
                            if (cb != BlockType.AIR && cb != BlockType.WATER && cb != BlockType.BEDROCK)
                            {
                                float wallNoise = GetNoise3D(wx, y, wz, 0.06f, 1);
                                float halfW = MathHelper.Lerp(1.5f, 4.5f, canyonDepth / 45f);
                                float yRatio = (y - (surfaceHeight - canyonDepth)) / canyonDepth;
                                float width = halfW * yRatio + wallNoise * 1.5f;

                                // Минимальная ширина 3 блока у дна чтобы не было дырок-иголок
                                float minWidth = 0.003f;
                                if (canyonEdge < Math.Max(width * 0.012f / halfW, minWidth))
                                    chunk.SetBlock(x, y, z, BlockType.AIR);
                            }
                            continue;
                        }

                        if (depth < 8) continue;
                        if (surfaceHeight < OceanLevel && depth < 20) continue;

                        BlockType current = chunk.GetBlockType(x, y, z);
                        if (current != BlockType.STONE && current != BlockType.DIRT && current != BlockType.GRAVEL) continue;

                        float depthFactor = MathUtils.Clamp(depth / 40.0f, 0f, 1f);

                        float nHall = GetNoise3D(wx, y * 0.7f, wz, 0.007f, 2);
                        bool isHall = nHall > MathHelper.Lerp(0.96f, 0.72f, depthFactor);

                        float n1 = GetNoise3D(wx, y * 1.5f, wz, 0.015f, 2);
                        bool isBigCave = n1 > MathHelper.Lerp(0.95f, 0.53f, depthFactor);

                        float n2 = GetNoise3D(wx + 123, y, wz + 456, 0.035f, 1);
                        float worm = 0.03f * depthFactor;
                        bool isTunnel = n2 > 0.7f - worm && n2 < 0.7f + worm;

                        if (isHall || isBigCave || isTunnel)
                        {
                            chunk.SetBlock(x, y, z, BlockType.AIR);
                            if (y < 9) chunk.SetBlock(x, y, z, BlockType.LAVA);

                            if (isHall && y > 15)
                            {
                                float stNoise = GetNoise3D(wx * 3f, y, wz * 3f, 0.12f, 1);
                                if (stNoise > 0.72f && y + 1 < Chunk.HEIGHT)
                                {
                                    BlockType above = chunk.GetBlockType(x, y + 1, z);
                                    if (above == BlockType.STONE)
                                    {
                                        int len = (int)(stNoise * 4f) - 1;
                                        for (int s = 1; s <= len && y - s > 0; s++)
                                            if (chunk.GetBlockType(x, y - s, z) == BlockType.AIR)
                                                chunk.SetBlock(x, y - s, z, BlockType.STONE);
                                    }
                                }
                                float sgNoise = GetNoise3D(wx * 3f + 77, y, wz * 3f + 77, 0.12f, 1);
                                if (sgNoise > 0.75f && y > 1)
                                {
                                    BlockType below = chunk.GetBlockType(x, y - 1, z);
                                    if (below == BlockType.STONE)
                                    {
                                        chunk.SetBlock(x, y, z, BlockType.STONE);
                                    }
                                }
                            }
                        }
                    }

                    int surfaceY = (int)surfaceHeight;
                    if (surfaceY <= 0 || surfaceY >= Chunk.HEIGHT - 2) continue;
                    if (surfaceHeight < OceanLevel + 3f) continue;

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
                }
            }
        }

        // --- 3. ПОВЕРХНОСТЬ (БИОМЫ) ---
        private void GenerateSurface(Chunk chunk)
        {
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            // Кешируем temp/hum для всех 256 колонок чанка заранее
            float[,] tempCache = new float[Chunk.SIZE, Chunk.SIZE];
            float[,] humCache = new float[Chunk.SIZE, Chunk.SIZE];
            for (int x = 0; x < Chunk.SIZE; x++)
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    tempCache[x, z] = GetTemperature(chunkX + x, chunkZ + z);
                    humCache[x, z] = GetHumidity(chunkX + x, chunkZ + z);
                }

            for (int x = 0; x < Chunk.SIZE; x++)
            {
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int wx = chunkX + x;
                    int wz = chunkZ + z;

                    float temp = tempCache[x, z];
                    float hum = humCache[x, z];

                    // Ищем верхний камень
                    int approxSurface = (int)CalculateHeightSC(wx, wz) + 10;
                    if (approxSurface >= Chunk.HEIGHT) approxSurface = Chunk.HEIGHT - 1;
                    int surfaceY = -1;
                    for (int y = approxSurface; y >= 0; y--)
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
                        if (surfaceY <= OceanLevel && temp > 0.3f)
                        {
                            top = BlockType.SAND; fill = BlockType.SAND;
                        }
                        else if (temp < 0.28f)
                        {
                            top = BlockType.SNOW; fill = BlockType.DIRT;
                        }
                        else if (temp >= 0.28f && temp < 0.38f)
                        {
                            // ПЕРЕХОДНАЯ ЗОНА (Тайга -> Обычный лес)
                            // Появляется грязь (подзол) и проплешины гравия
                            float mixNoise = GetNoise(wx * 2f, wz * 2f, 0.05f, 2);
                            if (mixNoise > 0.7f) { top = BlockType.GRAVEL; fill = BlockType.GRAVEL; }
                            else if (mixNoise > 0.4f) { top = BlockType.DIRT; fill = BlockType.DIRT; }
                            else { top = BlockType.GRASS; fill = BlockType.DIRT; }
                        }
                        else if (temp > 0.7f && hum < 0.3f)
                        {
                            top = BlockType.SAND; fill = BlockType.SANDSTONE;
                        }
                        else if (temp > 0.6f && hum < 0.45f)
                        {
                            top = BlockType.GRASS; fill = BlockType.DIRT;
                        }
                        else if (temp > 0.55f && hum > 0.7f)
                        {
                            top = BlockType.GRASS; fill = BlockType.DIRT;
                        }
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

            float tempF = GetTemperature(chunkX + 8, chunkZ + 8);
            float humF = GetHumidity(chunkX + 8, chunkZ + 8);

            bool isTundra = tempF < 0.28f;
            bool isTaiga = tempF >= 0.28f && tempF < 0.4f; // Переходный хвойный лес
            bool isDesert = tempF > 0.7f && humF < 0.3f;
            bool isSavanna = tempF > 0.6f && humF < 0.45f && !isDesert;
            bool isJungle = tempF > 0.55f && humF > 0.7f;

            int treeCount = 0;
            if (isTundra) treeCount = rnd.Next(0, 2);
            else if (isTaiga) treeCount = rnd.Next(2, 5); // Меньше деревьев, больше простора
            else if (isDesert) treeCount = 0;
            else if (isSavanna) treeCount = rnd.Next(0, 2);
            else if (isJungle) treeCount = rnd.Next(6, 12);
            else treeCount = rnd.Next(1, 5);

            List<Vector2> placedTrees = new List<Vector2>();

            for (int i = 0; i < treeCount; i++)
            {
                int x = rnd.Next(3, Chunk.SIZE - 3);
                int z = rnd.Next(3, Chunk.SIZE - 3);

                bool tooClose = false;
                foreach (var pos in placedTrees)
                {
                    if (Vector2.Distance(new Vector2(x, z), pos) < 4.5f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
                {
                    BlockType b = chunk.GetBlockType(x, y, z);
                    BlockType up = chunk.GetBlockType(x, y + 1, z);

                    if ((b == BlockType.GRASS || b == BlockType.DIRT || b == BlockType.SNOW) && up == BlockType.AIR)
                    {
                        // В тайге и тундре растим ТОЛЬКО ЕЛКИ
                        if (isTaiga || isTundra) GenerateSpruceTree(chunk, x, y + 1, z, rnd, isTundra);
                        else GenerateOakTree(chunk, x, y + 1, z, rnd, isJungle, isSavanna);

                        placedTrees.Add(new Vector2(x, z));
                        break;
                    }
                }
            }

            // Цветы и кусты
            if (tempF > 0.3f && humF > 0.3f)
            {
                int flowerCount = rnd.Next(2, 8);
                for (int i = 0; i < flowerCount; i++)
                {
                    BlockType flower = rnd.Next(2) == 0 ? BlockType.FLOWER_RED : BlockType.FLOWER_YELLOW;
                    PlacePlant(chunk, rnd, flower, BlockType.GRASS);
                }
            }
            if (tempF > 0.6f && humF < 0.5f)
            {
                int bushCount = rnd.Next(2, 5);
                for (int i = 0; i < bushCount; i++) PlacePlant(chunk, rnd, BlockType.DEAD_BUSH, BlockType.SAND);
            }

            // --- ГЕНЕРАЦИЯ ВЫСОКОЙ ТРАВЫ ---
            int grassCount = 0;
            if (isJungle) grassCount = rnd.Next(25, 45);
            else if (isSavanna) grassCount = rnd.Next(15, 30);
            else if (isTundra) grassCount = rnd.Next(0, 8);
            else if (isDesert) grassCount = 0;
            else grassCount = rnd.Next(20, 50);

            for (int i = 0; i < grassCount; i++)
            {
                int x = rnd.Next(Chunk.SIZE);
                int z = rnd.Next(Chunk.SIZE);
                for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
                {
                    BlockType b = chunk.GetBlockType(x, y, z);
                    BlockType up1 = chunk.GetBlockType(x, y + 1, z);
                    BlockType up2 = chunk.GetBlockType(x, y + 2, z);

                    if ((b == BlockType.GRASS || b == BlockType.DIRT) && up1 == BlockType.AIR)
                    {
                        if (up2 == BlockType.AIR && rnd.NextDouble() < 0.35)
                        {
                            chunk.SetBlock(x, y + 1, z, BlockType.TALL_GRASS);
                            chunk.SetBlock(x, y + 2, z, BlockType.TALL_GRASS_TOP);
                        }
                        else chunk.SetBlock(x, y + 1, z, BlockType.TALL_GRASS);
                        break;
                    }
                }
            }
        }

        private void GenerateSpruceTree(Chunk chunk, int x, int y, int z, Random rnd, bool snowy)
        {
            int h = rnd.Next(11, 17);
            if (y + h + 3 >= Chunk.HEIGHT) return;

            // Ствол
            for (int i = 0; i < h; i++)
                chunk.SetBlock(x, y + i, z, BlockType.SPRUCE_LOG);

            int top = y + h;

            // Многоярусная крона — ярусы расположены ЧЕРЕЗ уровень (создает слоистость)
            // Снизу самые широкие, к верху сужаются
            float baseRadius = rnd.Next(3, 5);
            int crownBottom = y + 3;
            int crownTop = top;

            for (int ly = crownBottom; ly <= crownTop; ly++)
            {
                float t = (float)(ly - crownBottom) / (crownTop - crownBottom + 1); // 0..1

                // Конусная форма с расширением на каждом ярусе
                float coneR = baseRadius * (1f - t * 0.85f);

                // Ярусы: каждые 2 блока делаем "выступ" немного шире
                bool isFloorLevel = ((ly - crownBottom) % 2 == 0);
                float layerR = isFloorLevel ? coneR + rnd.Next(0, 2) * 0.5f : coneR * 0.7f;

                // Небольшой шум на форму
                layerR += (float)(rnd.NextDouble() - 0.5) * 0.4f;
                layerR = Math.Max(0.5f, layerR);

                int r = (int)Math.Ceiling(layerR);

                for (int lx = x - r; lx <= x + r; lx++)
                    for (int lz = z - r; lz <= z + r; lz++)
                    {
                        if (lx == x && lz == z && ly < top) continue;

                        int dx = lx - x, dz = lz - z;
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        if (dist > layerR + 0.3f) continue;

                        // Срезаем углы на ярусах неровно
                        if (Math.Abs(dx) == r && Math.Abs(dz) == r && rnd.NextDouble() > 0.35) continue;

                        // На нижних ярусах ветки немного провисают
                        int drop = 0;
                        if (isFloorLevel && dist > layerR * 0.5f)
                        {
                            // Внешние ветки чуть опускаем вниз
                            drop = rnd.NextDouble() > 0.4 ? 1 : 0;
                            // Самые внешние — иногда ещё ниже
                            if (dist > layerR * 0.8f && rnd.NextDouble() > 0.6) drop = 2;
                        }

                        int px = lx, py = ly - drop, pz = lz;
                        if (px >= 0 && px < Chunk.SIZE && pz >= 0 && pz < Chunk.SIZE && py >= 0 && py < Chunk.HEIGHT)
                        {
                            if (chunk.GetBlockType(px, py, pz) == BlockType.AIR)
                                chunk.SetBlock(px, py, pz, BlockType.SPRUCE_LEAVES);

                            // Снег на верхних гранях веток (только если нет снега выше)
                            if (snowy && drop == 0)
                            {
                                int snowY = py + 1;
                                if (snowY < Chunk.HEIGHT && chunk.GetBlockType(px, snowY, pz) == BlockType.AIR)
                                    chunk.SetBlock(px, snowY, pz, BlockType.SNOW_LAYER);
                            }
                        }
                    }
            }

            // Острая верхушка (3 уровня: широкий → средний → 1 блок)
            // Уровень -2 от вершины: крестик
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (Math.Abs(dx) == 1 && Math.Abs(dz) == 1) continue; // срезаем углы
                    int px = x + dx, pz = z + dz;
                    if (px >= 0 && px < Chunk.SIZE && pz >= 0 && pz < Chunk.SIZE)
                        PlaceLeaf(chunk, px, top - 1, pz, BlockType.SPRUCE_LEAVES);
                }
            // Уровень -1: крестик маленький
            PlaceLeaf(chunk, x + 1, top, z, BlockType.SPRUCE_LEAVES);
            PlaceLeaf(chunk, x - 1, top, z, BlockType.SPRUCE_LEAVES);
            PlaceLeaf(chunk, x, top, z + 1, BlockType.SPRUCE_LEAVES);
            PlaceLeaf(chunk, x, top, z - 1, BlockType.SPRUCE_LEAVES);
            PlaceLeaf(chunk, x, top, z, BlockType.SPRUCE_LEAVES);
            // Самая верхушка — 1 блок
            PlaceLeaf(chunk, x, top + 1, z, BlockType.SPRUCE_LEAVES);

            // Снег на самую верхушку
            if (snowy)
            {
                if (top + 2 < Chunk.HEIGHT && chunk.GetBlockType(x, top + 2, z) == BlockType.AIR)
                    chunk.SetBlock(x, top + 2, z, BlockType.SNOW_LAYER);
            }
        }

        private void PlaceLeaf(Chunk chunk, int x, int y, int z, BlockType type)
        {
            if (x >= 0 && x < Chunk.SIZE && z >= 0 && z < Chunk.SIZE && y >= 0 && y < Chunk.HEIGHT)
                if (chunk.GetBlockType(x, y, z) == BlockType.AIR)
                    chunk.SetBlock(x, y, z, type);
        }

        private void GenerateOakTree(Chunk chunk, int x, int y, int z, Random rnd, bool jungle, bool savanna)
        {
            if (jungle)
            {
                // Огромное дерево джунглей (ствол 2х2)
                int h = rnd.Next(15, 25);
                if (y + h + 4 >= Chunk.HEIGHT) return;
                for (int i = 0; i < h; i++)
                {
                    chunk.SetBlock(x, y + i, z, BlockType.LOG);
                    if (x + 1 < Chunk.SIZE) chunk.SetBlock(x + 1, y + i, z, BlockType.LOG);
                    if (z + 1 < Chunk.SIZE) chunk.SetBlock(x, y + i, z + 1, BlockType.LOG);
                    if (x + 1 < Chunk.SIZE && z + 1 < Chunk.SIZE) chunk.SetBlock(x + 1, y + i, z + 1, BlockType.LOG);
                }
                int cr = rnd.Next(5, 7);
                int topY = y + h;
                for (int lx = -cr; lx <= cr; lx++)
                    for (int ly = -cr / 2; ly <= cr / 2; ly++)
                        for (int lz2 = -cr; lz2 <= cr; lz2++)
                        {
                            float dist = MathF.Sqrt(lx * lx + ly * ly * 2.5f + lz2 * lz2);
                            if (dist > cr - 0.5f + rnd.NextDouble()) continue;
                            int bx = x + lx, by = topY + ly, bz2 = z + lz2;
                            if (bx >= 0 && bx < Chunk.SIZE && bz2 >= 0 && bz2 < Chunk.SIZE && by < Chunk.HEIGHT)
                                if (chunk.GetBlockType(bx, by, bz2) == BlockType.AIR)
                                    chunk.SetBlock(bx, by, bz2, BlockType.LEAVES);
                        }
                return;
            }
            if (savanna)
            {
                // Саванное дерево (наклоненный ствол, плоская листва)
                int h = rnd.Next(5, 8);
                if (y + h + 3 >= Chunk.HEIGHT) return;
                int offsetX = rnd.Next(2) == 0 ? 1 : -1;
                for (int i = 0; i < h; i++)
                {
                    int bx = x + (i >= h / 2 ? offsetX : 0);
                    if (bx >= 0 && bx < Chunk.SIZE) chunk.SetBlock(bx, y + i, z, BlockType.LOG);
                }
                int topX = x + offsetX;
                for (int lx = -2; lx <= 2; lx++)
                    for (int lz2 = -2; lz2 <= 2; lz2++)
                    {
                        if (Math.Abs(lx) == 2 && Math.Abs(lz2) == 2) continue;
                        int bx = topX + lx, bz2 = z + lz2;
                        if (bx >= 0 && bx < Chunk.SIZE && bz2 >= 0 && bz2 < Chunk.SIZE)
                        {
                            chunk.SetBlock(bx, y + h, bz2, BlockType.LEAVES);
                            if (rnd.NextDouble() > 0.4) chunk.SetBlock(bx, y + h + 1, bz2, BlockType.LEAVES);
                        }
                    }
                return;
            }

            // ===== ОБЫЧНЫЙ ЛЕС (УЛУЧШЕННЫЕ ДУБЫ) =====
            int hOak = rnd.Next(7, 13); // высота 7-12 (было 4-7, теперь внушительнее)
            bool isBigOak = rnd.NextDouble() < 0.20; // 20% шанс большого дуба
            if (isBigOak) hOak += rnd.Next(4, 7);

            if (y + hOak + 4 >= Chunk.HEIGHT) return;

            // Ствол — иногда чуть наклоняем для естественности
            int trunkOffX = 0, trunkOffZ = 0;
            if (isBigOak && rnd.NextDouble() > 0.5)
            {
                trunkOffX = rnd.Next(2) == 0 ? 1 : -1;
                trunkOffZ = rnd.Next(2) == 0 ? 1 : -1;
            }
            for (int i = 0; i < hOak; i++)
            {
                int tx = x + (i > hOak / 2 ? trunkOffX : 0);
                int tz = z + (i > hOak / 2 ? trunkOffZ : 0);
                if (tx >= 0 && tx < Chunk.SIZE && tz >= 0 && tz < Chunk.SIZE)
                    chunk.SetBlock(tx, y + i, tz, BlockType.LOG);
            }

            // Ветки у большого дуба — торчат в стороны
            if (isBigOak)
            {
                int branchCount = rnd.Next(2, 5);
                for (int i = 0; i < branchCount; i++)
                {
                    int bDirX = rnd.Next(2) == 0 ? 1 : -1;
                    int bDirZ = rnd.Next(2) == 0 ? 1 : -1;
                    int bLen = rnd.Next(2, 4);
                    int bYStart = y + rnd.Next(hOak - 4, hOak - 1);
                    for (int s = 1; s <= bLen; s++)
                    {
                        int bx = x + bDirX * s;
                        int bz = z + bDirZ * s;
                        int bby = bYStart + (s > 1 ? 1 : 0);
                        if (bx >= 0 && bx < Chunk.SIZE && bz >= 0 && bz < Chunk.SIZE && bby < Chunk.HEIGHT)
                            chunk.SetBlock(bx, bby, bz, BlockType.LOG);
                    }
                    // Листья на конце ветки
                    int tipX = x + bDirX * bLen;
                    int tipZ = z + bDirZ * bLen;
                    int tipY = bYStart + 1;
                    for (int lx = -2; lx <= 2; lx++)
                        for (int lz = -2; lz <= 2; lz++)
                            for (int ly = -1; ly <= 1; ly++)
                            {
                                float dist = MathF.Sqrt(lx * lx + lz * lz + ly * ly * 2f);
                                if (dist > 2.2f) continue;
                                if (dist > 1.8f && rnd.NextDouble() > 0.5) continue;
                                int px = tipX + lx, pz = tipZ + lz, py = tipY + ly;
                                if (px >= 0 && px < Chunk.SIZE && pz >= 0 && pz < Chunk.SIZE && py >= 0 && py < Chunk.HEIGHT)
                                    if (chunk.GetBlockType(px, py, pz) == BlockType.AIR)
                                        chunk.SetBlock(px, py, pz, BlockType.LEAVES);
                            }
                }
            }

            // Крона — эллипсоид с рваными краями
            int topOak = y + hOak;
            int crownH = isBigOak ? 6 : 4;
            float crownRX = isBigOak ? rnd.Next(3, 5) : rnd.Next(2, 4); // горизонтальный радиус
            float crownRY = crownH * 0.5f;                                // вертикальный радиус

            for (int ly = topOak - crownH + 1; ly <= topOak + 1; ly++)
            {
                float ty = (ly - (topOak - crownH * 0.5f)) / crownRY;
                // На каждом уровне свой горизонтальный радиус — эллипс
                float layerR = crownRX * MathF.Sqrt(MathF.Max(0f, 1f - ty * ty));
                // Немного шума на радиус для неровности
                float noiseR = layerR + (float)(rnd.NextDouble() - 0.5) * 0.7f;
                int r = (int)Math.Ceiling(noiseR);

                for (int lx = x - r; lx <= x + r; lx++)
                    for (int lz = z - r; lz <= z + r; lz++)
                    {
                        int dx = lx - x, dz = lz - z;
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        if (dist > noiseR) continue;

                        // Рваные края — выбиваем ~30% крайних листьев
                        if (dist > noiseR - 0.8f && rnd.NextDouble() > 0.6) continue;

                        // Не затираем ствол
                        if (lx == x && lz == z && ly < y + hOak) continue;

                        if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE && ly >= 0 && ly < Chunk.HEIGHT)
                            if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                                chunk.SetBlock(lx, ly, lz, BlockType.LEAVES);
                    }
            }

            // Свисающие листья вниз по краям кроны (для "пышности")
            int hangLevel = topOak - crownH + 2;
            for (int lx = x - (int)crownRX; lx <= x + (int)crownRX; lx++)
                for (int lz = z - (int)crownRX; lz <= z + (int)crownRX; lz++)
                {
                    float dist = MathF.Sqrt((lx - x) * (lx - x) + (lz - z) * (lz - z));
                    if (dist < crownRX * 0.5f || dist > crownRX + 0.5f) continue;
                    if (rnd.NextDouble() > 0.35) continue; // только 35% позиций
                    int hangY = hangLevel - rnd.Next(1, 3); // свисают на 1-2 блока
                    if (hangY >= 0 && hangY < Chunk.HEIGHT && lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                        if (chunk.GetBlockType(lx, hangY, lz) == BlockType.AIR)
                            chunk.SetBlock(lx, hangY, lz, BlockType.LEAVES);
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
            // (биомы в ~3 раза крупнее, ~5000 блоков):
            float v = GetNoise(x + m_temperatureOffset.X, z + m_temperatureOffset.Y, 0.0002f, 3);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.6f) * 16f), 0, 15);
        }

        private int CalculateHumidity(float x, float z)
        {
            float v = GetNoise(x + m_humidityOffset.X, z + m_humidityOffset.Y, 0.00018f, 3);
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

        // --- WRAPPERS (ПОТОКОБЕЗОПАСНЫЕ) ---
        [ThreadStatic] private static FastNoiseLite _noise2D_2oct;
        [ThreadStatic] private static FastNoiseLite _noise2D_3oct; [ThreadStatic] private static FastNoiseLite _noise2D_4oct;
        [ThreadStatic] private static FastNoiseLite _noise3D_1oct;
        [ThreadStatic] private static FastNoiseLite _noise3D_2oct;
        [ThreadStatic] private static bool _noisesInitialized;

        // <-- ДОБАВЛЯЕМ ПАМЯТЬ СИДА ДЛЯ ПОТОКА -->
        [ThreadStatic] private static int _currentThreadSeed = -1;

        private void EnsureNoises()
        {
            // Теперь мы проверяем, не остался ли в этом потоке мусор от ПРОШЛОГО мира!
            if (_noisesInitialized && _currentThreadSeed == m_seed) return;

            _noise2D_2oct = new FastNoiseLite(m_seed);
            _noise2D_2oct.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _noise2D_2oct.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise2D_2oct.SetFractalOctaves(2);

            _noise2D_3oct = new FastNoiseLite(m_seed);
            _noise2D_3oct.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _noise2D_3oct.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise2D_3oct.SetFractalOctaves(3);

            _noise2D_4oct = new FastNoiseLite(m_seed);
            _noise2D_4oct.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _noise2D_4oct.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise2D_4oct.SetFractalOctaves(4);

            _noise3D_1oct = new FastNoiseLite(m_seed);
            _noise3D_1oct.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _noise3D_1oct.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise3D_1oct.SetFractalOctaves(1);

            _noise3D_2oct = new FastNoiseLite(m_seed);
            _noise3D_2oct.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            _noise3D_2oct.SetFractalType(FastNoiseLite.FractalType.FBm);
            _noise3D_2oct.SetFractalOctaves(2);

            _currentThreadSeed = m_seed; // <-- Запоминаем, с каким сидом работает поток
            _noisesInitialized = true;
        }

        private float GetNoise(float x, float z, float freq, int octaves)
        {
            EnsureNoises();
            var n = octaves <= 2 ? _noise2D_2oct : (octaves <= 3 ? _noise2D_3oct : _noise2D_4oct);
            n.SetFrequency(freq);
            return (n.GetNoise(x, z) + 1f) * 0.5f;
        }

        private float GetNoiseSC(float x, float z, float freq, int octaves)
        {
            EnsureNoises();
            var n = octaves <= 2 ? _noise2D_2oct : (octaves <= 3 ? _noise2D_3oct : _noise2D_4oct);
            n.SetFrequency(freq);
            return n.GetNoise(x, z);
        }

        private float GetNoise3D(float x, float y, float z, float freq, int octaves)
        {
            EnsureNoises();
            var n = octaves <= 1 ? _noise3D_1oct : _noise3D_2oct;
            n.SetFrequency(freq);
            return (n.GetNoise(x, y, z) + 1f) * 0.5f;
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