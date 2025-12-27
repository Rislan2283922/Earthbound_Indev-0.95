using EarthBound.World.Blocks;
using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public class TerrainGenerator
    {
        private int m_seed;
        private FastNoiseLite m_noise;

        // Настройки генерации
        public const int OceanLevel = 60; // Чуть ниже середины (64), чтобы было больше суши, но глубокие океаны
        private const int WorldHeight = Chunk.HEIGHT;

        // Смещения шумов
        private Vector2 m_offsetContinental;
        private Vector2 m_offsetErosion;
        private Vector2 m_offsetPV; // Peaks & Valleys
        private Vector2 m_offsetTemp;
        private Vector2 m_offsetHum;

        public TerrainGenerator(int seed)
        {
            m_seed = seed;
            m_noise = new FastNoiseLite(seed);

            Random rnd = new Random(seed);
            m_offsetContinental = new Vector2(rnd.Next(-10000, 10000), rnd.Next(-10000, 10000));
            m_offsetErosion = new Vector2(rnd.Next(-10000, 10000), rnd.Next(-10000, 10000));
            m_offsetPV = new Vector2(rnd.Next(-10000, 10000), rnd.Next(-10000, 10000));
            m_offsetTemp = new Vector2(rnd.Next(-10000, 10000), rnd.Next(-10000, 10000));
            m_offsetHum = new Vector2(rnd.Next(-10000, 10000), rnd.Next(-10000, 10000));
        }

        public void FillChunk(Chunk chunk)
        {
            // 1. Ландшафт (Density)
            GenerateTerrainDensity(chunk);

            // 2. Биомы и Поверхность (Трава, Песок, Снег)
            GenerateSurface(chunk);

            // 3. Растительность (Деревья, Кактусы)
            DecorateChunk(chunk);
        }

        // --- ЭТАП 1: ФОРМА МИРА (DENSITY) ---
        private void GenerateTerrainDensity(Chunk chunk)
        {
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            // Интерполяция 4x4x8 для оптимизации
            int stepX = 4;
            int stepZ = 4;
            int stepY = 8;

            int nodesX = Chunk.SIZE / stepX + 1;
            int nodesZ = Chunk.SIZE / stepZ + 1;
            int nodesY = Chunk.HEIGHT / stepY + 1;

            float[,,] densityGrid = new float[nodesX, nodesY, nodesZ];

            for (int x = 0; x < nodesX; x++)
            {
                for (int z = 0; z < nodesZ; z++)
                {
                    int wx = chunkX + x * stepX;
                    int wz = chunkZ + z * stepZ;

                    // Расчет высоты поверхности в этой колонне
                    float terrainHeight = CalculateBaseHeight(wx, wz);

                    // Шум пещер (Cheese Noise)
                    float caveNoiseFreq = 0.025f;

                    for (int y = 0; y < nodesY; y++)
                    {
                        int wy = y * stepY;

                        // Базовая плотность: (ВысотаПоверхности - ТекущаяВысота)
                        // Если > 0, то мы под землей. Если < 0, то в воздухе.
                        float density = terrainHeight - wy;

                        // Добавляем 3D шум для навесов и пещер
                        // Используем Ridged для "дырявости"
                        float noise3D = GetNoise3D(wx, wy, wz, 0.04f, 2) * 20.0f; // Амплитуда искажений

                        // Пещеры: вырезаем плотность, если мы не на дне океана
                        float caveVal = GetNoise3D(wx, wy * 1.5f, wz, caveNoiseFreq, 1);
                        if (caveVal > 0.6f && wy > 5) // Порог пещер
                        {
                            density -= 100f; // Резко уменьшаем плотность -> воздух
                        }
                        else
                        {
                            density += noise3D;
                        }

                        densityGrid[x, y, z] = density;
                    }
                }
            }

            // Заполнение блоков по интерполированной сетке
            for (int x = 0; x < Chunk.SIZE; x++)
            {
                int gX = x / stepX; float fX = (float)(x % stepX) / stepX;
                for (int z = 0; z < Chunk.SIZE; z++)
                {
                    int gZ = z / stepZ; float fZ = (float)(z % stepZ) / stepZ;
                    for (int y = 0; y < Chunk.HEIGHT; y++)
                    {
                        int gY = y / stepY; float fY = (float)(y % stepY) / stepY;

                        // Трилинейная интерполяция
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
                            // ВОДА: Если плотность <= 0 (воздух) И высота ниже уровня моря -> Вода
                            if (y <= OceanLevel)
                                type = BlockType.WATER;
                        }

                        if (y == 0) type = BlockType.BEDROCK;

                        chunk.SetBlock(x, y, z, type);
                    }
                }
            }
        }

        // --- ЭТАП 2: БИОМЫ И ПОВЕРХНОСТЬ ---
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

                    // Параметры биома
                    float temp = GetTemperature(wx, wz);
                    float hum = GetHumidity(wx, wz);

                    // Ищем поверхность (самый верхний камень)
                    int surfaceY = -1;
                    int waterDepth = 0; // Для определения пляжей

                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType t = chunk.GetBlockType(x, y, z);
                        if (t == BlockType.STONE)
                        {
                            surfaceY = y;
                            break;
                        }
                        if (t == BlockType.WATER) waterDepth++;
                    }

                    if (surfaceY == -1) continue; // Бездна

                    // --- ОПРЕДЕЛЕНИЕ БИОМА ---
                    BlockType topBlock = BlockType.GRASS;
                    BlockType fillerBlock = BlockType.DIRT;

                    // 1. Пляж (если рядом вода и высота низкая)
                    bool isBeach = (surfaceY >= OceanLevel - 2 && surfaceY <= OceanLevel + 2);

                    if (isBeach)
                    {
                        // В холодном климате пляж каменистый или ледяной
                        if (temp < 0.2f) { topBlock = BlockType.GRAVEL; fillerBlock = BlockType.GRAVEL; }
                        else { topBlock = BlockType.SAND; fillerBlock = BlockType.SAND; }
                    }
                    else
                    {
                        // Обычные биомы
                        if (temp < 0.3f) // SNOW BIOME
                        {
                            topBlock = BlockType.SNOW;
                            // ФИКС ГРЯЗНЫХ СКЛОНОВ: Под снегом кладем камень или снег, чтобы сбоку не было земли
                            fillerBlock = BlockType.STONE;
                        }
                        else if (temp > 0.7f && hum < 0.3f) // DESERT
                        {
                            topBlock = BlockType.SAND;
                            fillerBlock = BlockType.SAND;
                        }
                        else if (hum < 0.2f) // SAVANNA / PLAINS
                        {
                            topBlock = BlockType.GRASS; // Цвет травы поменяет шейдер
                            fillerBlock = BlockType.DIRT;
                        }
                        else if (hum > 0.6f) // FOREST / SWAMP
                        {
                            topBlock = BlockType.GRASS;
                            fillerBlock = BlockType.DIRT;
                        }
                        // Default Plains
                    }

                    // Замена блоков поверхности
                    chunk.SetBlock(x, surfaceY, z, topBlock);

                    // Замена подслоя (3-4 блока вниз)
                    for (int d = 1; d < 4; d++)
                    {
                        if (surfaceY - d > 0 && chunk.GetBlockType(x, surfaceY - d, z) == BlockType.STONE)
                        {
                            chunk.SetBlock(x, surfaceY - d, z, fillerBlock);
                        }
                    }

                    // Ледяная корка на воде
                    if (temp < 0.15f && surfaceY < OceanLevel)
                    {
                        // Если над твердым блоком сразу вода, и мы на уровне моря -> Лед
                        if (chunk.GetBlockType(x, OceanLevel, z) == BlockType.WATER)
                            chunk.SetBlock(x, OceanLevel, z, BlockType.ICE);
                    }

                    // Дно океана (песок/гравий вместо травы)
                    if (surfaceY < OceanLevel - 2)
                    {
                        chunk.SetBlock(x, surfaceY, z, BlockType.GRAVEL);
                    }
                }
            }
        }

        // --- ЭТАП 3: РАСТИТЕЛЬНОСТЬ (ДЕРЕВЬЯ) ---
        private void DecorateChunk(Chunk chunk)
        {
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;
            Random rnd = new Random(chunk.Coord.GetHashCode() * 12345);

            // Количество попыток посадить дерево в чанке
            int attempts = 5;

            // Определяем биом центра чанка для плотности
            float centerTemp = GetTemperature(chunkX + 8, chunkZ + 8);
            float centerHum = GetHumidity(chunkX + 8, chunkZ + 8);

            if (centerTemp < 0.3f) attempts = 2; // Snow (редкие елки)
            else if (centerTemp > 0.7f && centerHum < 0.3f) attempts = 20; // Desert (кактусы/кусты)
            else if (centerHum > 0.6f) attempts = 15; // Forest (много деревьев)
            else attempts = 1; // Plains (мало)

            for (int i = 0; i < attempts; i++)
            {
                int x = rnd.Next(2, Chunk.SIZE - 2); // Отступ от края, чтобы листва не резалась
                int z = rnd.Next(2, Chunk.SIZE - 2);
                int wx = chunkX + x;
                int wz = chunkZ + z;

                // Находим поверхность
                int y = -1;
                for (int h = Chunk.HEIGHT - 2; h > OceanLevel; h--)
                {
                    BlockType t = chunk.GetBlockType(x, h, z);
                    if (t != BlockType.AIR && t != BlockType.WATER && t != BlockType.LOG && t != BlockType.LEAVES)
                    {
                        y = h + 1; // Блок над землей
                        break;
                    }
                }

                if (y == -1) continue;

                BlockType soil = chunk.GetBlockType(x, y - 1, z);

                // --- ГЕНЕРАЦИЯ ПО БИОМАМ ---
                float localTemp = GetTemperature(wx, wz);
                float localHum = GetHumidity(wx, wz);

                // 1. Пустыня (Кактусы / Мертвые кусты)
                if (localTemp > 0.7f && localHum < 0.3f)
                {
                    if (soil == BlockType.SAND)
                    {
                        if (rnd.NextDouble() < 0.3)
                            chunk.SetBlock(x, y, z, BlockType.DEAD_BUSH);
                        else
                        {
                            // "Кактус" из зеленой шерсти или листвы (заглушка, если нет блока кактуса)
                            // Используем DEAD_BUSH как заглушку, либо ChristmasTree как "пальму"
                        }
                    }
                }
                // 2. Снежный биом (Елки)
                else if (localTemp < 0.3f)
                {
                    if (soil == BlockType.SNOW || soil == BlockType.DIRT || soil == BlockType.STONE)
                    {
                        // Рождественская елка (если есть блок) или обычное дерево
                        if (rnd.NextDouble() < 0.1) // Редкие елки
                        {
                            // Генерируем структуру елки
                            GrowTree(chunk, x, y, z, 5, BlockType.LOG, BlockType.LEAVES, true);
                        }
                    }
                }
                // 3. Лес / Равнины (Дубы)
                else
                {
                    if (soil == BlockType.GRASS || soil == BlockType.DIRT)
                    {
                        GrowTree(chunk, x, y, z, rnd.Next(4, 7), BlockType.LOG, BlockType.LEAVES, false);
                    }
                }
            }
        }

        private void GrowTree(Chunk chunk, int x, int y, int z, int height, BlockType log, BlockType leaves, bool snowy)
        {
            // Проверка места (ствол)
            for (int i = 0; i < height; i++)
                if (chunk.GetBlockType(x, y + i, z) != BlockType.AIR) return;

            // Ствол
            for (int i = 0; i < height; i++)
                chunk.SetBlock(x, y + i, z, log);

            // Листва
            int leafStart = height - 2;
            for (int ly = y + leafStart; ly <= y + height + 1; ly++)
            {
                int r = (ly > y + height) ? 1 : 2; // Верхушка уже

                for (int lx = x - r; lx <= x + r; lx++)
                {
                    for (int lz = z - r; lz <= z + r; lz++)
                    {
                        // Скругление углов
                        if (Math.Abs(lx - x) == r && Math.Abs(lz - z) == r && r > 1) continue;

                        if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE && ly < Chunk.HEIGHT)
                        {
                            if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                            {
                                chunk.SetBlock(lx, ly, lz, leaves);
                                // Снег на листве
                                if (snowy && ly + 1 < Chunk.HEIGHT && chunk.GetBlockType(lx, ly + 1, lz) == BlockType.AIR)
                                    chunk.SetBlock(lx, ly + 1, lz, BlockType.SNOW_LAYER);
                            }
                        }
                    }
                }
            }
        }

        // --- МАТЕМАТИКА ЛАНДШАФТА ---

        public float CalculateBaseHeight(float x, float z)
        {
            // 1. Континентальность (Океан vs Суша)
            // Используем очень низкую частоту для больших океанов
            float continental = GetNoise(x, z, 0.002f, 3, m_offsetContinental);

            // 2. Эрозия (Горы vs Равнины)
            float erosion = GetNoise(x, z, 0.005f, 4, m_offsetErosion); // Ridged? Нет, обычный шум тут проще контролировать

            // 3. Peaks & Valleys (Детали)
            float pv = GetNoise(x, z, 0.02f, 2, m_offsetPV);

            // --- ФОРМИРОВАНИЕ ВЫСОТЫ ---

            // Базовый уровень дна океана и суши
            float height = 50;

            // continental: -1 (глубокий океан) ... 0 (берег) ... 1 (высокие горы)

            if (continental < -0.2f)
            {
                // ОКЕАН
                // Плавно спускаемся от 60 до 30
                float depth = MathUtils.Squish(continental, -0.2f, -1.0f); // 0 (берег) -> 1 (дно)
                height = MathUtils.Lerp(OceanLevel - 2, 30, depth);
            }
            else
            {
                // СУША
                // Базовая равнина
                height = OceanLevel + 2 + (erosion * 10f); // 62..72

                // Горы: если continental высокий И erosion высокий
                if (continental > 0.4f)
                {
                    float mountainFactor = (continental - 0.4f) * 2.0f; // 0..1.2
                    // Ridged noise effect manually
                    float jagged = Math.Abs(pv);
                    height += mountainFactor * 60f * jagged; // + до 60 блоков высоты
                }
                else
                {
                    // Холмы
                    height += pv * 5f;
                }
            }

            return height;
        }

        // Хелперы для биомов
        public float GetTemperature(float x, float z)
        {
            // Используем шум + зависимость от координат (на юге теплее, лол, или просто рандом)
            return (GetNoise(x, z, 0.001f, 2, m_offsetTemp) + 1f) * 0.5f; // 0..1
        }

        public float GetHumidity(float x, float z)
        {
            return (GetNoise(x, z, 0.001f, 2, m_offsetHum) + 1f) * 0.5f; // 0..1
        }

        // Обертки для шума
        private float GetNoise(float x, float z, float freq, int octaves, Vector2 offset)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            return m_noise.GetNoise(x + offset.X, z + offset.Y);
        }

        private float GetNoise3D(float x, float y, float z, float freq, int octaves)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            return m_noise.GetNoise(x, y, z);
        }
    }
}