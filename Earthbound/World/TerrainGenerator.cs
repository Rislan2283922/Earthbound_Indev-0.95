using EarthBound.World.Blocks;
using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public class TerrainGenerator
    {
        private int m_seed;
        private FastNoiseLite m_noise;

        // Константы из Survivalcraft (Active Provider)
        public const int OceanLevel = 64;
        private const float TGOceanSlope = 0.006f;
        private const float TGOceanSlopeVariation = 0.004f;
        private const float TGIslandsFrequency = 0.01f;
        private const float TGHillsStrength = 32f;
        private const float TGMountainsStrength = 220f;
        private const float TGTurbulenceStrength = 20f;

        // Смещения
        private Vector2 m_mountainsOffset;
        private Vector2 m_temperatureOffset;
        private Vector2 m_humidityOffset;
        private Vector2 m_oceanCorner = new Vector2(-200, -200);

        public TerrainGenerator(int seed)
        {
            m_seed = seed;
            m_noise = new FastNoiseLite(seed);

            Random rnd = new Random(seed);
            m_mountainsOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_temperatureOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_humidityOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
        }

        // === ПУБЛИЧНЫЕ МЕТОДЫ ДЛЯ WorldClass ===
        public float CalculateHeight(float x, float z) => CalculateHeightSC(x, z);
        public float GetTemperature(float x, float z) => CalculateTemperature(x, z) / 15f;
        public float GetHumidity(float x, float z) => CalculateHumidity(x, z) / 15f;

        // === ГЛАВНЫЙ МЕТОД ЗАПОЛНЕНИЯ ===
        public void FillChunk(Chunk chunk)
        {
            // 1. Генерируем ландшафт методом Density Grid (SC Style)
            GenerateTerrainDensity(chunk);

            // 2. Пещеры-черви (отдельный проход, чтобы не было цунами)
            CarveCaves(chunk);

            // 3. Биомы и поверхность
            GenerateSurface(chunk);

            // 4. Деревья и растения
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

            // Интерполяция 4x4x8 (как в SC)
            int stepX = 4;
            int stepZ = 4;
            int stepY = 8;

            int nodesX = sizeX / stepX + 1;
            int nodesZ = sizeZ / stepZ + 1;
            int nodesY = sizeY / stepY + 1;

            float[,,] densityGrid = new float[nodesX, nodesY, nodesZ];

            // Заполняем узлы сетки
            for (int x = 0; x < nodesX; x++)
            {
                for (int z = 0; z < nodesZ; z++)
                {
                    int wx = chunkX + x * stepX;
                    int wz = chunkZ + z * stepZ;

                    float height = CalculateHeightSC(wx, wz);
                    float mountainFactor = CalculateMountainRangeFactor(wx, wz);

                    // Турбулентность (создает навесы и искажения)
                    float turbulenceZero = 0.84f;
                    float minTurbulence = 0.04f;
                    float turbulenceFactor = MathUtils.Lerp(minTurbulence, 1f, MathUtils.Squish(mountainFactor, turbulenceZero, 1f));

                    for (int y = 0; y < nodesY; y++)
                    {
                        int wy = y * stepY;

                        // 3D шум для турбулентности
                        float noiseVal = GetNoise3D(wx, wy, wz, 0.03f, 4) * 2f - 1f;
                        float turbulence = TGTurbulenceStrength * turbulenceFactor * MathUtils.Saturate(height - wy) * noiseVal;

                        // Главная формула плотности SC
                        float density = height - (wy + turbulence);

                        // Уплотнение дна
                        density += MathUtils.Max(4f * (30f - wy), 0f);

                        densityGrid[x, y, z] = density;
                    }
                }
            }

            // Трилинейная интерполяция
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

                        // УСТАНОВКА БЛОКОВ
                        BlockType type = BlockType.AIR;

                        if (density > 0)
                        {
                            type = BlockType.STONE;
                        }
                        else
                        {
                            // Если плотность низкая (воздух), но мы ниже уровня моря -> ВОДА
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

                    for (int y = 5; y < Chunk.HEIGHT; y++)
                    {
                        BlockType current = chunk.GetBlockType(x, y, z);
                        if (current != BlockType.STONE) continue;

                        float n1 = GetNoise3D(wx, y * 1.5f, wz, 0.02f, 1);
                        float n2 = GetNoise3D(wx + 123, y * 1.5f, wz + 456, 0.02f, 1);

                        float threshold = 0.82f;
                        if (y > 60) threshold = 0.9f;

                        if (n1 > threshold && n2 > threshold)
                        {
                            chunk.SetBlock(x, y, z, BlockType.AIR);
                            if (y < 12) chunk.SetBlock(x, y, z, BlockType.LAVA);
                        }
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

                    // --- ИСПРАВЛЕНИЕ: ЛЕДЯНЫЕ ОКЕАНЫ ---
                    // Увеличили порог холода для воды до 0.45 (для земли он 0.3).
                    // Это значит, что вода замерзнет ДАЖЕ если берег еще зеленый (переходная зона).
                    // Вокруг снежного биома теперь всегда будет лед.
                    if (underwater && temp < 0.45f && surfaceY + 1 == OceanLevel)
                    {
                        chunk.SetBlock(x, OceanLevel, z, BlockType.ICE);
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

            for (int i = 0; i < treeCount; i++)
            {
                int x = rnd.Next(3, Chunk.SIZE - 3);
                int z = rnd.Next(3, Chunk.SIZE - 3);

                for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
                {
                    BlockType b = chunk.GetBlockType(x, y, z);
                    BlockType up = chunk.GetBlockType(x, y + 1, z);

                    if ((b == BlockType.GRASS || b == BlockType.DIRT || b == BlockType.SNOW) && up == BlockType.AIR)
                    {
                        GenerateTree(chunk, x, y + 1, z, rnd, snowy);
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
            for (int i = 0; i < h; i++) chunk.SetBlock(x, y + i, z, BlockType.LOG);

            int start = y + h - 2;
            int end = y + h + 1;
            for (int ly = start; ly <= end; ly++)
            {
                int r = (ly == end) ? 1 : 2;
                if (ly == start) r = 2;
                for (int lx = x - r; lx <= x + r; lx++)
                {
                    for (int lz = z - r; lz <= z + r; lz++)
                    {
                        if (Math.Abs(lx - x) == r && Math.Abs(lz - z) == r && rnd.NextDouble() > 0.5) continue;
                        if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                        {
                            if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                            {
                                chunk.SetBlock(lx, ly, lz, BlockType.LEAVES);
                                if (snowy && ly + 1 < Chunk.HEIGHT && chunk.GetBlockType(lx, ly + 1, lz) == BlockType.AIR && rnd.NextDouble() < 0.4)
                                    chunk.SetBlock(lx, ly + 1, lz, BlockType.SNOW_LAYER);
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
            float slope = TGOceanSlope + TGOceanSlopeVariation * MathUtils.PowSign(2f * GetNoise(x + 123, z + 456, 0.01f, 1) - 1f, 0.5f);

            float sx = CalculateOceanShoreX(z);
            float sz = CalculateOceanShoreZ(x);
            float dist = MathUtils.Min(x - sx, z - sz);

            float islands = MathUtils.Saturate(MathUtils.Sin(TGIslandsFrequency * dist));
            float baseH = -50f * MathUtils.Saturate(MathUtils.Saturate((0f - slope) * dist) - 0.85f * islands) + OceanLevel + 2;

            float mountainFactor = CalculateMountainRangeFactor(x, z);
            float hills = TGHillsStrength * GetNoise(x, z, 0.014f, 1);
            float mountains = TGMountainsStrength * MathUtils.Squish(mountainFactor, 0.85f, 1f) * (GetNoise(x, z, 0.003f, 3) * 2f - 1f);

            if (dist < -50) baseH -= 20;

            return baseH + hills + mountains;
        }

        private float CalculateMountainRangeFactor(float x, float z)
        {
            return GetNoise(x + m_mountainsOffset.X, z + m_mountainsOffset.Y, 0.0006f, 3) * 1.91f;
        }

        private int CalculateTemperature(float x, float z)
        {
            float v = GetNoise(x + m_temperatureOffset.X, z + m_temperatureOffset.Y, 0.0015f, 2);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.6f) * 16f), 0, 15);
        }

        private int CalculateHumidity(float x, float z)
        {
            float v = GetNoise(x + m_humidityOffset.X, z + m_humidityOffset.Y, 0.0012f, 2);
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
        private float GetNoise(float x, float z, float freq, int octaves)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            return (m_noise.GetNoise(x, z) + 1f) * 0.5f;
        }

        private float GetNoise3D(float x, float y, float z, float freq, int octaves)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            return (m_noise.GetNoise(x, y, z) + 1f) * 0.5f;
        }
    }
}