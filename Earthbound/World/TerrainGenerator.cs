using EarthBound.World.Blocks;
using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public class TerrainGenerator
    {
        private int m_seed;
        private FastNoiseLite m_noise;

        // Параметры генерации (Survivalcraft настройки)
        private Vector2 m_oceanCorner;
        private Vector2 m_mountainsOffset;
        private Vector2 m_temperatureOffset;
        private Vector2 m_humidityOffset;

        private const float TGOceanSlope = 0.006f;
        private const float TGOceanSlopeVariation = 0.004f;
        private const float TGIslandsFrequency = 0.01f;
        private const float TGHillsStrength = 32f;
        private const float TGMountainsStrength = 220f;
        private const float TGTurbulenceStrength = 25f; // Чуть меньше для высоты 128

        public const int OceanLevel = 64;

        public TerrainGenerator(int seed)
        {
            m_seed = seed;
            m_noise = new FastNoiseLite(seed);

            Random rnd = new Random(seed);
            // Смещения для разнообразия мира
            m_oceanCorner = new Vector2(-200f, -200f);
            m_mountainsOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_temperatureOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
            m_humidityOffset = new Vector2(rnd.Next(-5000, 5000), rnd.Next(-5000, 5000));
        }

        // --- ГЛАВНЫЙ МЕТОД ГЕНЕРАЦИИ ЧАНКА ---
        public void FillChunk(Chunk chunk)
        {
            // 1. Формирование ландшафта (Density Grid)
            GenerateTerrainDensity(chunk);

            // 2. Покраска поверхности (Камень -> Трава/Песок)
            GenerateSurface(chunk);

            // 3. Декорации (Деревья, Растения)
            DecorateChunk(chunk);
        }

        private void GenerateTerrainDensity(Chunk chunk)
        {
            int sizeX = Chunk.SIZE;
            int sizeZ = Chunk.SIZE;
            int sizeY = Chunk.HEIGHT;
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            // Оптимизация: считаем плотность в сетке 4x4x8, затем интерполируем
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

                    float height = CalculateHeight(wx, wz);
                    float mountainFactor = CalculateMountainRangeFactor(wx, wz);

                    float turbulenceFactor = MathUtils.Lerp(0.04f, 1f, MathUtils.Squish(mountainFactor, 0.84f, 1f));

                    for (int y = 0; y < nodesY; y++)
                    {
                        int wy = y * stepY;

                        // 3D шум для пещер и навесов
                        float noiseVal = OctavedNoise(wx, wy, wz, 0.03f, 4, 2f, 0.5f);
                        float turbulence = TGTurbulenceStrength * turbulenceFactor * MathUtils.Saturate(height - wy) * (2f * noiseVal - 1f);

                        float density = height - (wy + turbulence);
                        density += MathUtils.Max(4f * (55f - wy), 0f); // Дно океана

                        densityGrid[x, y, z] = density;
                    }
                }
            }

            // Интерполяция и установка блоков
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
                        if (density > 0) type = BlockType.STONE;
                        else if (y <= OceanLevel) type = BlockType.WATER;
                        if (y == 0) type = BlockType.BEDROCK;

                        chunk.SetBlock(x, y, z, type);
                    }
                }
            }
        }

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

                    int temp = CalculateTemperature(wx, wz);
                    int hum = CalculateHumidity(wx, wz);

                    // Находим верхний блок земли
                    int topY = -1;
                    for (int y = Chunk.HEIGHT - 1; y >= 0; y--)
                    {
                        BlockType t = chunk.GetBlockType(x, y, z);
                        if (t == BlockType.STONE) { topY = y; break; }
                        if (t == BlockType.WATER) break; // Под водой не меняем (пока что)
                    }

                    if (topY < 0) continue;

                    // Определение биома по SC
                    BlockType surface = BlockType.GRASS;
                    BlockType sub = BlockType.DIRT;

                    // Пустыня
                    if (temp > 10 && hum < 8) { surface = BlockType.SAND; sub = BlockType.SAND; }
                    // Снега
                    else if (temp < 4) { surface = BlockType.SNOW; sub = BlockType.DIRT; }
                    // Пляж
                    if (topY >= OceanLevel - 2 && topY <= OceanLevel + 2) { surface = BlockType.SAND; sub = BlockType.SAND; }

                    chunk.SetBlock(x, topY, z, surface);
                    // Пара слоев под поверхностью
                    for (int d = 1; d < 4; d++)
                    {
                        if (topY - d > 0 && chunk.GetBlockType(x, topY - d, z) == BlockType.STONE)
                            chunk.SetBlock(x, topY - d, z, sub);
                    }

                    // Лед
                    if (temp < 2 && chunk.GetBlockType(x, OceanLevel, z) == BlockType.WATER)
                        chunk.SetBlock(x, OceanLevel, z, BlockType.ICE);
                }
            }
        }

        private void DecorateChunk(Chunk chunk)
        {
            Random rnd = new Random(chunk.Coord.GetHashCode() + 12345);
            int chunkX = (int)chunk.Position.X;
            int chunkZ = (int)chunk.Position.Z;

            // Определяем биом в центре чанка
            int temp = CalculateTemperature(chunkX + 8, chunkZ + 8);
            int hum = CalculateHumidity(chunkX + 8, chunkZ + 8);

            // Логика растительности
            int treeCount = 0;
            BlockType treeType = BlockType.LOG;
            BlockType leavesType = BlockType.LEAVES;
            bool snowy = false;

            if (temp < 4) // Snow Biome
            {
                snowy = true;
                if (hum > 8) treeCount = rnd.Next(2, 6); // Snowy Forest
                else treeCount = rnd.Next(0, 1); // Snowy Plains
                // Тут можно было бы использовать ChristmasTree, если логика готова
            }
            else if (temp > 10 && hum < 6) // Desert
            {
                // Кактусы (Dead Bush пока)
                int bushCount = rnd.Next(2, 8);
                for (int i = 0; i < bushCount; i++) PlacePlant(chunk, rnd, BlockType.DEAD_BUSH, BlockType.SAND);
                return;
            }
            else // Temperate
            {
                if (hum > 8) treeCount = rnd.Next(6, 12); // Forest
                else treeCount = rnd.Next(0, 2); // Plains
            }

            // Сажаем деревья
            for (int i = 0; i < treeCount; i++)
            {
                int x = rnd.Next(2, Chunk.SIZE - 2);
                int z = rnd.Next(2, Chunk.SIZE - 2);
                // Ищем Y
                for (int y = Chunk.HEIGHT - 5; y > OceanLevel; y--)
                {
                    BlockType under = chunk.GetBlockType(x, y, z);
                    if (under == BlockType.GRASS || under == BlockType.DIRT || under == BlockType.SNOW)
                    {
                        GenerateTree(chunk, x, y + 1, z, rnd, snowy);
                        break;
                    }
                }
            }

            // Трава и цветы
            if (temp > 4 && hum > 4)
            {
                int flowerCount = rnd.Next(5, 15);
                for (int i = 0; i < flowerCount; i++)
                {
                    BlockType flower = rnd.Next(2) == 0 ? BlockType.FLOWER_RED : BlockType.FLOWER_YELLOW;
                    PlacePlant(chunk, rnd, flower, BlockType.GRASS);
                }
            }
        }

        private void PlacePlant(Chunk chunk, Random rnd, BlockType plant, BlockType soil)
        {
            int x = rnd.Next(Chunk.SIZE);
            int z = rnd.Next(Chunk.SIZE);
            for (int y = Chunk.HEIGHT - 2; y > OceanLevel; y--)
            {
                if (chunk.GetBlockType(x, y, z) == soil && chunk.GetBlockType(x, y + 1, z) == BlockType.AIR)
                {
                    chunk.SetBlock(x, y + 1, z, plant);
                    break;
                }
            }
        }

        private void GenerateTree(Chunk chunk, int x, int y, int z, Random rnd, bool snowy)
        {
            int h = rnd.Next(4, 7);
            // Ствол
            for (int i = 0; i < h; i++) chunk.SetBlock(x, y + i, z, BlockType.LOG);

            // Листва
            int leafStart = y + h - 3;
            int leafTop = y + h + 1;
            for (int ly = leafStart; ly <= leafTop; ly++)
            {
                int r = (ly == leafTop) ? 2 : 3;
                if (ly == leafStart) r = 2;
                for (int lx = x - r; lx <= x + r; lx++)
                {
                    for (int lz = z - r; lz <= z + r; lz++)
                    {
                        if (Math.Abs(lx - x) > 1 && Math.Abs(lz - z) > 1 && (lx - x) * (lx - x) + (lz - z) * (lz - z) > r * r + 1) continue;

                        if (chunk.GetBlockType(lx, ly, lz) == BlockType.AIR)
                        {
                            chunk.SetBlock(lx, ly, lz, BlockType.LEAVES);
                            if (snowy && rnd.NextDouble() < 0.4 && chunk.GetBlockType(lx, ly + 1, lz) == BlockType.AIR)
                                chunk.SetBlock(lx, ly + 1, lz, BlockType.SNOW_LAYER);
                        }
                    }
                }
            }
        }

        // --- MATH HELPERS (Survivalcraft Logic) ---
        public float CalculateHeight(float x, float z)
        {
            float sx = m_oceanCorner.X + 100f * OctavedNoise(z, 0f, 0.005f, 4, 1.95f, 1f);
            float sz = m_oceanCorner.Y + 100f * OctavedNoise(0f, x, 0.005f, 4, 1.95f, 1f);
            float dist = MathUtils.Min(x - sx, z - sz);

            float slope = TGOceanSlope + TGOceanSlopeVariation * MathUtils.PowSign(2f * OctavedNoise(x, z, 0.01f, 1, 2f, 0.5f) - 1f, 0.5f);
            float islands = MathUtils.Saturate(MathUtils.Sin(TGIslandsFrequency * dist));

            float baseH = -50f * MathUtils.Saturate(MathUtils.Saturate((0f - slope) * dist) - 0.85f * islands) + 64f;

            float mountainFactor = CalculateMountainRangeFactor(x, z);
            float hills = TGHillsStrength * OctavedNoise(x, z, 0.014f, 1, 2f, 0.5f);
            float mountains = TGMountainsStrength * MathUtils.Squish(mountainFactor, 0.85f, 1f) * (OctavedNoise(x, z, 0.003f, 3, 2f, 0.55f) * 2f - 1f);

            return baseH + hills + mountains;
        }

        public float CalculateMountainRangeFactor(float x, float z) => OctavedNoise(x + m_mountainsOffset.X, z + m_mountainsOffset.Y, 0.0006f, 3, 1.91f, 0.75f);

        public int CalculateTemperature(float x, float z)
        {
            float v = OctavedNoise(x + m_temperatureOffset.X, z + m_temperatureOffset.Y, 0.0015f, 2, 2f, 0.6f);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.6f) * 16f), 0, 15);
        }

        public int CalculateHumidity(float x, float z)
        {
            float v = OctavedNoise(x + m_humidityOffset.X, z + m_humidityOffset.Y, 0.0012f, 2, 2f, 0.6f);
            return MathUtils.Clamp((int)(MathUtils.Saturate(3f * v - 0.4f) * 16f), 0, 15);
        }

        private float OctavedNoise(float x, float z, float freq, int octaves, float lacunarity, float persistence)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            m_noise.SetFractalLacunarity(lacunarity);
            m_noise.SetFractalGain(persistence);
            return (m_noise.GetNoise(x, z) + 1f) * 0.5f;
        }

        private float OctavedNoise(float x, float y, float z, float freq, int octaves, float lacunarity, float persistence)
        {
            m_noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            m_noise.SetFrequency(freq);
            m_noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            m_noise.SetFractalOctaves(octaves);
            m_noise.SetFractalLacunarity(lacunarity);
            m_noise.SetFractalGain(persistence);
            return (m_noise.GetNoise(x, y, z) + 1f) * 0.5f;
        }
    }
}