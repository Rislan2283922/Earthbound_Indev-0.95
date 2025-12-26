using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace EarthBound.World
{
    internal class Chunk
    {
        public const int SIZE = 16;
        public const int HEIGHT = 128;
        public const int SEA_LEVEL = 40;

        public Vector2i Coord;
        public Vector3 Position;

        private List<Vector3> solidVerts = new List<Vector3>();
        private List<Vector3> solidUVs = new List<Vector3>();
        private List<Vector3> solidColors = new List<Vector3>();
        private List<Vector2> solidLightLevels = new List<Vector2>();
        private List<uint> solidIndices = new List<uint>();
        private uint solidIndexCount = 0;

        private List<Vector3> waterVerts = new List<Vector3>();
        private List<Vector3> waterUVs = new List<Vector3>();
        private List<Vector3> waterColors = new List<Vector3>();
        private List<Vector2> waterLightLevels = new List<Vector2>();
        private List<uint> waterIndices = new List<uint>();
        private uint waterIndexCount = 0;

        private VAO vaoSolid, vaoWater;
        private VBO vboSolidPos, vboSolidUV, vboSolidColor, vboSolidLight;
        private VBO vboWaterPos, vboWaterUV, vboWaterColor, vboWaterLight;
        private IBO iboSolid, iboWater;

        private Block[,,] chunkBlocks;
        public bool HasFire = false;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            chunkBlocks = new Block[SIZE, HEIGHT, SIZE];
        }

        public byte[] Serialize()
        {
            using (MemoryStream output = new MemoryStream())
            {
                byte[] rawData = new byte[SIZE * HEIGHT * SIZE * 3];
                int i = 0;
                for (int x = 0; x < SIZE; x++)
                    for (int z = 0; z < SIZE; z++)
                        for (int y = 0; y < HEIGHT; y++)
                        {
                            rawData[i] = (byte)chunkBlocks[x, y, z].type;
                            rawData[i + 1] = chunkBlocks[x, y, z].Data;
                            rawData[i + 2] = chunkBlocks[x, y, z].Light;
                            i += 3;
                        }
                using (GZipStream dstream = new GZipStream(output, CompressionLevel.Optimal))
                {
                    dstream.Write(rawData, 0, rawData.Length);
                }
                return output.ToArray();
            }
        }

        public void Deserialize(byte[] data)
        {
            try
            {
                using (MemoryStream input = new MemoryStream(data))
                using (GZipStream dstream = new GZipStream(input, CompressionMode.Decompress))
                using (MemoryStream output = new MemoryStream())
                {
                    dstream.CopyTo(output);
                    ApplyRawData(output.ToArray());
                }
            }
            catch { ApplyRawData(data); }
        }

        private void ApplyRawData(byte[] data)
        {
            int i = 0;
            bool hasLight = data.Length >= (SIZE * HEIGHT * SIZE * 3);
            int step = hasLight ? 3 : 2;
            for (int x = 0; x < SIZE; x++)
                for (int z = 0; z < SIZE; z++)
                    for (int y = 0; y < HEIGHT; y++)
                    {
                        if (i + 1 >= data.Length) break;
                        BlockType type = (BlockType)data[i];
                        byte meta = data[i + 1];
                        byte light = hasLight ? data[i + 2] : (byte)0;
                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, meta);
                        chunkBlocks[x, y, z].Light = light;
                        i += step;
                    }
        }

        public void SetBlock(int x, int y, int z, BlockType type, byte data = 0)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
                chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, data);
        }

        public BlockType GetBlockType(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return BlockType.AIR;
            return chunkBlocks[x, y, z].type;
        }

        public byte GetBlockData(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 0;
            return chunkBlocks[x, y, z].Data;
        }

        public void SetSunLight(int x, int y, int z, int val)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT) chunkBlocks[x, y, z].SetSunLight(val);
        }
        public int GetSunLight(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 15;
            return chunkBlocks[x, y, z].GetSunLight();
        }
        public void SetBlockLight(int x, int y, int z, int val)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT) chunkBlocks[x, y, z].SetBlockLight(val);
        }
        public int GetBlockLight(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 0;
            return chunkBlocks[x, y, z].GetBlockLight();
        }

        public void GenerateBlocks(WorldClass world)
        {
            Random rnd = new Random(Coord.GetHashCode());

            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    BiomeType biome;
                    float height = world.GetTerrainHeight(gx, gz, out biome);
                    int h = (int)height;

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        byte data = 0;

                        if (y <= h)
                        {
                            if (y == 0) type = BlockType.BEDROCK;
                            else if (y < h - 4) type = BlockType.STONE;
                            else
                            {
                                // Верхний слой (грязь/песок/снег)
                                if (biome == BiomeType.DESERT) type = BlockType.SAND;
                                else if (biome == BiomeType.SNOWY_PLAINS || biome == BiomeType.SNOWY_FOREST)
                                {
                                    // Снежные биомы: Верх СНЕГ, под ним грязь
                                    if (y == h) type = BlockType.SNOW;
                                    else type = BlockType.DIRT;
                                }
                                else if (biome == BiomeType.MOUNTAINS)
                                {
                                    if (y == h && y > 95) type = BlockType.SNOW; // Пики
                                    else type = BlockType.STONE;
                                }
                                else // Лес, Равнина
                                {
                                    if (y == h) type = BlockType.GRASS;
                                    else type = BlockType.DIRT;
                                }
                            }
                        }
                        else if (y <= SEA_LEVEL)
                        {
                            // Вода или Лед
                            if (biome == BiomeType.FROZEN_OCEAN || biome == BiomeType.SNOWY_PLAINS || biome == BiomeType.SNOWY_FOREST)
                            {
                                // Верхний слой воды - лед
                                if (y == SEA_LEVEL) type = BlockType.ICE;
                                else { type = BlockType.WATER; data = 8; }
                            }
                            else
                            {
                                type = BlockType.WATER; data = 8;
                            }
                        }
                        else
                        {
                            // Surface Decoration
                            if (y == h + 1)
                            {
                                // Snow Layers
                                if ((biome == BiomeType.SNOWY_PLAINS || biome == BiomeType.SNOWY_FOREST || biome == BiomeType.MOUNTAINS) && h >= SEA_LEVEL)
                                {
                                    // Smooth snow coverage (noise based + random)
                                    // Make it almost everywhere but with holes
                                    if (rnd.NextDouble() < 0.95)
                                    {
                                        type = BlockType.SNOW_LAYER;
                                        data = (byte)rnd.Next(0, 2); // Thin layers usually (0-1)
                                    }
                                }
                                // Flowers and Grass (Much Rarer now)
                                else if ((biome == BiomeType.FOREST || biome == BiomeType.PLAINS) && h >= SEA_LEVEL)
                                {
                                    double roll = rnd.NextDouble();
                                    if (roll < 0.008) // 0.008 chance (was 5%)
                                    {
                                        type = (rnd.Next(2) == 0) ? BlockType.FLOWER_RED : BlockType.FLOWER_YELLOW;
                                    }
                                    else if (biome == BiomeType.FOREST && roll < 0.018) // Mushrooms rare in forest
                                    {
                                        type = (rnd.Next(2) == 0) ? BlockType.MUSHROOM_RED : BlockType.MUSHROOM_BROWN;
                                    }
                                }
                            }
                        }

                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, data);
                    }
                }
            }

            // Деревья
            int treeCount = 0;
            // Кол-во деревьев от биома
            BiomeType centerBiome = world.GetBiome(world.TemperatureNoise.GetNoise(Position.X + 8, Position.Z + 8), 0, 0);

            if (centerBiome == BiomeType.FOREST) treeCount = rnd.Next(4, 9);
            else if (centerBiome == BiomeType.SNOWY_FOREST) treeCount = rnd.Next(4, 9);
            else if (centerBiome == BiomeType.PLAINS || centerBiome == BiomeType.SNOWY_PLAINS) treeCount = rnd.Next(0, 2);

            for (int t = 0; t < treeCount; t++)
            {
                int tx = rnd.Next(3, SIZE - 3);
                int tz = rnd.Next(3, SIZE - 3);
                int groundY = -1;
                for (int y = HEIGHT - 2; y > 0; y--)
                {
                    BlockType bt = chunkBlocks[tx, y, tz].type;
                    if (bt == BlockType.GRASS || bt == BlockType.DIRT || bt == BlockType.SNOW) { groundY = y; break; }
                    if (bt == BlockType.WATER || bt == BlockType.SAND) break;
                }

                // Проверяем биом в точке дерева
                if (groundY != -1)
                {
                    float gx = Position.X + tx;
                    float gz = Position.Z + tz;
                    BiomeType b = world.GetBiome(world.TemperatureNoise.GetNoise(gx, gz), 0, 0); // Упрощенно
                    bool snowy = (b == BiomeType.SNOWY_FOREST || b == BiomeType.SNOWY_PLAINS);

                    if (b != BiomeType.DESERT) // В пустыне нет деревьев
                    {
                        GenerateTree(tx, groundY + 1, tz, rnd, snowy);
                    }
                }
            }
        }

        private void GenerateTree(int x, int y, int z, Random rnd, bool snowy)
        {
            int height = rnd.Next(4, 7);
            for (int i = 0; i < height; i++) SetBlock(x, y + i, z, BlockType.LOG);

            int leafStart = y + height - 3;
            int leafTop = y + height + 1;

            for (int ly = leafStart; ly <= leafTop; ly++)
            {
                int radius = (ly == leafTop) ? 2 : 3;
                if (ly == leafStart) radius = 2;
                for (int lx = x - radius; lx <= x + radius; lx++)
                {
                    for (int lz = z - radius; lz <= z + radius; lz++)
                    {
                        if (Vector2.Distance(new Vector2(lx, lz), new Vector2(x, z)) > radius - 0.3f) continue;
                        if (lx == x && lz == z && ly < y + height) continue;

                        if (lx >= 0 && lx < SIZE && lz >= 0 && lz < SIZE && ly < HEIGHT)
                        {
                            if (chunkBlocks[lx, ly, lz].type == BlockType.AIR || chunkBlocks[lx, ly, lz].type == BlockType.SNOW_LAYER)
                            {
                                chunkBlocks[lx, ly, lz] = new Block(new Vector3(lx, ly, lz), BlockType.LEAVES);
                                // Если снежный биом, на листву можно положить снег (если есть место сверху)
                                if (snowy && ly + 1 < HEIGHT && chunkBlocks[lx, ly + 1, lz].type == BlockType.AIR)
                                {
                                    // 30% шанс снега на дереве
                                    if (rnd.NextDouble() < 0.3)
                                        chunkBlocks[lx, ly + 1, lz] = new Block(new Vector3(lx, ly + 1, lz), BlockType.SNOW_LAYER, 0);
                                }
                            }
                        }
                    }
                }
            }
        }

        public void BuildMesh(WorldClass world)
        {
            solidVerts.Clear(); solidUVs.Clear(); solidColors.Clear(); solidIndices.Clear(); solidLightLevels.Clear();
            solidIndexCount = 0;
            waterVerts.Clear(); waterUVs.Clear(); waterColors.Clear(); waterIndices.Clear(); waterLightLevels.Clear();
            waterIndexCount = 0;
            HasFire = false;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;

                        BlockType current = chunkBlocks[x, y, z].type;
                        if (current == BlockType.FIRE) HasFire = true;

                        // Для неполных блоков (слой снега) или спец. блоков
                        if (current == BlockType.SNOW_LAYER || current == BlockType.FLOWER_RED ||
                            current == BlockType.FLOWER_YELLOW || current == BlockType.MUSHROOM_RED ||
                            current == BlockType.MUSHROOM_BROWN || current == BlockType.DEAD_BUSH)
                        {
                            BuildSpecialBlock(x, y, z, current, chunkBlocks[x, y, z].Data, world);
                            continue;
                        }

                        Vector3 wPos = Position + new Vector3(x, y, z);
                        CheckFace(x, y, z, wPos, Faces.FRONT, 0, 0, 1, world);
                        CheckFace(x, y, z, wPos, Faces.BACK, 0, 0, -1, world);
                        CheckFace(x, y, z, wPos, Faces.LEFT, -1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.RIGHT, 1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.TOP, 0, 1, 0, world);
                        CheckFace(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0, world);
                    }
        }

        private void BuildSpecialBlock(int x, int y, int z, BlockType type, byte data, WorldClass world)
        {
            Vector3 wPos = Position + new Vector3(x, y, z);

            // --- CROSS MODEL (Flowers & Mushrooms) ---
            if (type == BlockType.FLOWER_RED || type == BlockType.FLOWER_YELLOW || type == BlockType.DEAD_BUSH ||
                type == BlockType.MUSHROOM_RED || type == BlockType.MUSHROOM_BROWN)
            {
                int layer = TextureData.BlockLayerIndices[type][Faces.FRONT];
                Vector3 tint = Vector3.One;
                Vector2 light = new Vector2(GetSunLight(x, y, z), GetBlockLight(x, y, z));

                // Рандомное смещение
                long seed = (x * 3129871) ^ (z * 116129781L) ^ (y);
                float ox = ((seed & 15) / 15.0f - 0.5f) * 0.3f;
                float oz = (((seed >> 4) & 15) / 15.0f - 0.5f) * 0.3f;

                // Важно: координаты внутри чанка относительные. Центр блока x + 0.5
                // Модель креста: диагонали от (0,0) до (1,1) внутри блока
                // Но мы рисуем относительно (x,y,z)

                // Центр блока
                Vector3 center = wPos; // wPos уже x,y,z + Position
                // Сдвигаем модель в 0..1
                Vector3 basePos = new Vector3(x, y, z) + Position;

                // Диагональ 1 (0.15 -> 0.85)
                AddQuadCustom(
                    basePos + new Vector3(0.15f + ox, 0, 0.15f + oz),
                    basePos + new Vector3(0.85f + ox, 0, 0.85f + oz),
                    basePos + new Vector3(0.85f + ox, 1, 0.85f + oz),
                    basePos + new Vector3(0.15f + ox, 1, 0.15f + oz),
                    Vector3.Zero, layer, tint, light
                );
                // Диагональ 2 (0.15 -> 0.85 инвертированная)
                AddQuadCustom(
                    basePos + new Vector3(0.15f + ox, 0, 0.85f + oz),
                    basePos + new Vector3(0.85f + ox, 0, 0.15f + oz),
                    basePos + new Vector3(0.85f + ox, 1, 0.15f + oz),
                    basePos + new Vector3(0.15f + ox, 1, 0.85f + oz),
                    Vector3.Zero, layer, tint, light
                );
                return;
            }

            // --- SNOW LAYER ---
            if (type == BlockType.SNOW_LAYER)
            {
                float h = ((data & 7) + 1) * 0.125f; // Layer height
                AddFace(x, y, z, wPos, Faces.TOP, h, world, type);
                CheckFaceSpecial(x, y, z, wPos, Faces.FRONT, 0, 0, 1, world, h);
                CheckFaceSpecial(x, y, z, wPos, Faces.BACK, 0, 0, -1, world, h);
                CheckFaceSpecial(x, y, z, wPos, Faces.LEFT, -1, 0, 0, world, h);
                CheckFaceSpecial(x, y, z, wPos, Faces.RIGHT, 1, 0, 0, world, h);
                CheckFaceSpecial(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0, world, h);
            }
        }

        // Helper for Cross Model
        private void AddQuadCustom(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 offset, int layer, Vector3 color, Vector2 light)
        {
            solidVerts.Add(p1 + offset); solidVerts.Add(p2 + offset);
            solidVerts.Add(p3 + offset); solidVerts.Add(p4 + offset);

            solidUVs.Add(new Vector3(0, 0, layer)); solidUVs.Add(new Vector3(1, 0, layer));
            solidUVs.Add(new Vector3(1, 1, layer)); solidUVs.Add(new Vector3(0, 1, layer));

            for (int i = 0; i < 4; i++) { solidColors.Add(color); solidLightLevels.Add(light); }
            AddIndices(solidIndices, ref solidIndexCount);

            // Back face for cross (double sided)
            solidVerts.Add(p4 + offset); solidVerts.Add(p3 + offset);
            solidVerts.Add(p2 + offset); solidVerts.Add(p1 + offset);
            solidUVs.Add(new Vector3(0, 1, layer)); solidUVs.Add(new Vector3(1, 1, layer));
            solidUVs.Add(new Vector3(1, 0, layer)); solidUVs.Add(new Vector3(0, 0, layer));
            for (int i = 0; i < 4; i++) { solidColors.Add(color); solidLightLevels.Add(light); }
            AddIndices(solidIndices, ref solidIndexCount);
        }

        private void CheckFaceSpecial(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz, WorldClass world, float height)
        {
            // Similar to CheckFace but handles partial block height for UVs and vertices
            BlockType neighbor;
            int nx = x + ox, ny = y + oy, nz = z + oz;
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz));

            // Draw if neighbor is not solid or is another snow layer (maybe)
            // If neighbor is snow layer, we only draw if we are taller? 
            // For simplicity, always draw sides of snow layer unless neighbor is full solid
            if (!BlockStats.IsSolid(neighbor) || neighbor == BlockType.SNOW_LAYER)
            {
                // Draw the face up to 'height'
                // Logic to modify Y coord of vertices based on height
                var raw = FaceDataRaw.rawVertexData[face];
                int layer = TextureData.BlockLayerIndices[BlockType.SNOW_LAYER][face];

                foreach (var v in raw)
                {
                    float vy = v.Y;
                    // Bottom (-0.5) stays, Top (0.5) becomes (-0.5 + height)
                    if (vy > 0) vy = -0.5f + height;

                    solidVerts.Add(new Vector3(v.X, vy, v.Z) + new Vector3(x, y, z) + Position);
                }

                // UVs (Partial texture if we want, or stretch. Stretching is easier)
                List<Vector3> uvs = new List<Vector3> {
                    new Vector3(0, 0, layer), new Vector3(1, 0, layer),
                    new Vector3(1, 1, layer), new Vector3(0, 1, layer)
                 };
                solidUVs.AddRange(uvs);

                Vector2 light = new Vector2(GetSunLight(x, y, z), GetBlockLight(x, y, z));
                for (int i = 0; i < 4; i++) { solidColors.Add(Vector3.One); solidLightLevels.Add(light); }
                AddIndices(solidIndices, ref solidIndexCount);
            }
        }
        private void AddFace(int x, int y, int z, Vector3 wPos, Faces face, float heightLimit, WorldClass world, BlockType type)
        {
            var raw = FaceDataRaw.rawVertexData[face];
            int layer = TextureData.BlockLayerIndices[type][face];

            List<Vector3> finalVerts = new List<Vector3>();
            foreach (var v in raw)
            {
                float vy = v.Y;
                if (vy > 0) vy = -0.5f + heightLimit;
                finalVerts.Add(new Vector3(v.X, vy, v.Z) + new Vector3(x, y, z) + Position);
            }

            List<Vector3> uvs = new List<Vector3> {
                new Vector3(0, 0, layer), new Vector3(1, 0, layer),
                new Vector3(1, 1, layer), new Vector3(0, 1, layer)
            };

            int sunL = GetSunLight(x, y, z);
            int blockL = GetBlockLight(x, y, z);
            Vector2 light = new Vector2(sunL, blockL);
            Vector3 color = Vector3.One;

            foreach (var v in finalVerts) solidVerts.Add(v);
            solidUVs.AddRange(uvs);
            for (int i = 0; i < 4; i++) { solidColors.Add(color); solidLightLevels.Add(light); }
            AddIndices(solidIndices, ref solidIndexCount);
        }
        private void CheckFace(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz, WorldClass world)
        {
            BlockType current = chunkBlocks[x, y, z].type;
            BlockType neighbor;
            int nx = x + ox, ny = y + oy, nz = z + oz;

            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz));

            bool draw = false;

            // Логика видимости граней
            if (!BlockStats.IsSolid(neighbor)) draw = true;
            else if (neighbor == BlockType.SNOW_LAYER) draw = true; // Рисуем, если сосед - слой снега
            else if (current == BlockType.LEAVES || current == BlockType.ICE || current == BlockType.GLASS)
            {
                if (!BlockStats.IsSolid(neighbor)) draw = true;
            }

            // Вода не рисует грани к воде, но рисует к воздуху/снегу/другим блокам
            if (current == BlockType.WATER)
            {
                draw = false;
                if (neighbor != BlockType.WATER && (!BlockStats.IsSolid(neighbor) || neighbor == BlockType.SNOW_LAYER))
                    draw = true;
            }

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);
                int layer = TextureData.BlockLayerIndices[current][face];

                // ВОТ ЭТА СТРОКА БЫЛА ПОТЕРЯНА, ВЕРНУЛ ЕЁ:
                List<Vector3> uvs3D = new List<Vector3> {
                    new Vector3(0, 0, layer), new Vector3(1, 0, layer),
                    new Vector3(1, 1, layer), new Vector3(0, 1, layer)
                };

                Vector3 color = Vector3.One;

                // --- BIOME LOGIC ---
                if (current == BlockType.GRASS)
                {
                    BiomeType biome = world.GetBiome(world.TemperatureNoise.GetNoise(wPos.X, wPos.Z), 0, 0);
                    bool isSnowy = (biome == BiomeType.SNOWY_PLAINS || biome == BiomeType.SNOWY_FOREST || biome == BiomeType.MOUNTAINS);

                    if (face == Faces.TOP)
                    {
                        color = world.GetBiomeColor(wPos.X, wPos.Z);
                    }
                    else if (face == Faces.BOTTOM)
                    {
                        color = new Vector3(0.5f, 0.5f, 0.5f);
                    }
                    else
                    {
                        // SIDE FACES
                        if (isSnowy)
                        {
                            // Снежная трава сбоку
                            layer = TextureData.BlockLayerIndices[BlockType.SNOW][Faces.FRONT];
                            // Обновляем UV, так как сменили текстуру на снег
                            uvs3D = new List<Vector3> {
                                new Vector3(0, 0, layer), new Vector3(1, 0, layer),
                                new Vector3(1, 1, layer), new Vector3(0, 1, layer)
                            };
                            color = Vector3.One;
                        }
                        else
                        {
                            color = world.GetBiomeColor(wPos.X, wPos.Z) * 0.85f;
                        }
                    }
                }
                else if (current == BlockType.LEAVES)
                {
                    color = world.GetBiomeColor(wPos.X, wPos.Z);
                }
                else if (current == BlockType.WATER) color = new Vector3(0.8f, 0.9f, 1.0f);

                // --- LIGHTING ---
                int sunL, blockL;
                if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                {
                    sunL = chunkBlocks[nx, ny, nz].GetSunLight();
                    blockL = chunkBlocks[nx, ny, nz].GetBlockLight();
                }
                else
                {
                    Vector3 nWorldPos = wPos + new Vector3(ox, oy, oz);
                    sunL = world.GetSunLight((int)nWorldPos.X, (int)nWorldPos.Y, (int)nWorldPos.Z);
                    blockL = world.GetBlockLight((int)nWorldPos.X, (int)nWorldPos.Y, (int)nWorldPos.Z);
                }

                if (BlockStats.GetLightEmission(current) > 0) blockL = 15;
                if (face == Faces.BOTTOM) color *= 0.5f;
                else if (face != Faces.TOP) color *= 0.8f;

                Vector2 lightVec = new Vector2(sunL, blockL);

                // ЛЕД И ВОДА В ОДНУ ОЧЕРЕДЬ (Прозрачные)
                if (current == BlockType.WATER || current == BlockType.ICE)
                {
                    foreach (var v in faceData.vertices) waterVerts.Add(v + Position);
                    waterUVs.AddRange(uvs3D);
                    for (int i = 0; i < 4; i++) { waterColors.Add(color); waterLightLevels.Add(lightVec); }
                    AddIndices(waterIndices, ref waterIndexCount);
                }
                else
                {
                    foreach (var v in faceData.vertices) solidVerts.Add(v + Position);
                    solidUVs.AddRange(uvs3D);
                    for (int i = 0; i < 4; i++) { solidColors.Add(color); solidLightLevels.Add(lightVec); }
                    AddIndices(solidIndices, ref solidIndexCount);
                }
            }
        }

        private void AddIndices(List<uint> indices, ref uint count)
        {
            indices.Add(count + 0); indices.Add(count + 1); indices.Add(count + 2);
            indices.Add(count + 2); indices.Add(count + 3); indices.Add(count + 0);
            count += 4;
        }

        public static void BindChunkTexture(TextureArray array) { array.Bind(); }

        public void UploadBuffers()
        {
            if (solidVerts.Count > 0)
            {
                if (vaoSolid == null) vaoSolid = new VAO();
                vaoSolid.Bind();
                if (vboSolidPos != null) vboSolidPos.Delete(); vboSolidPos = new VBO(solidVerts); vaoSolid.LinkToVAO(0, 3, vboSolidPos);
                if (vboSolidUV != null) vboSolidUV.Delete(); vboSolidUV = new VBO(solidUVs); vaoSolid.LinkToVAO(1, 3, vboSolidUV);
                if (vboSolidColor != null) vboSolidColor.Delete(); vboSolidColor = new VBO(solidColors); vaoSolid.LinkToVAO(2, 3, vboSolidColor);
                if (vboSolidLight != null) vboSolidLight.Delete(); vboSolidLight = new VBO(solidLightLevels); vaoSolid.LinkToVAO(3, 2, vboSolidLight);
                if (iboSolid != null) iboSolid.Delete(); iboSolid = new IBO(solidIndices);
                vaoSolid.Unbind();
            }
            if (waterVerts.Count > 0)
            {
                if (vaoWater == null) vaoWater = new VAO();
                vaoWater.Bind();
                if (vboWaterPos != null) vboWaterPos.Delete(); vboWaterPos = new VBO(waterVerts); vaoWater.LinkToVAO(0, 3, vboWaterPos);
                if (vboWaterUV != null) vboWaterUV.Delete(); vboWaterUV = new VBO(waterUVs); vaoWater.LinkToVAO(1, 3, vboWaterUV);
                if (vboWaterColor != null) vboWaterColor.Delete(); vboWaterColor = new VBO(waterColors); vaoWater.LinkToVAO(2, 3, vboWaterColor);
                if (vboWaterLight != null) vboWaterLight.Delete(); vboWaterLight = new VBO(waterLightLevels); vaoWater.LinkToVAO(3, 2, vboWaterLight);
                if (iboWater != null) iboWater.Delete(); iboWater = new IBO(waterIndices);
                vaoWater.Unbind();
            }
        }

        public void RenderSolid(ShaderProgram program)
        {
            if (solidIndices.Count == 0 || vaoSolid == null) return;
            vaoSolid.Bind(); iboSolid.Bind();
            GL.DrawElements(PrimitiveType.Triangles, solidIndices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderWater(ShaderProgram program)
        {
            if (waterIndices.Count == 0 || vaoWater == null) return;
            vaoWater.Bind(); iboWater.Bind();
            GL.DrawElements(PrimitiveType.Triangles, waterIndices.Count, DrawElementsType.UnsignedInt, 0);
        }
    }
}