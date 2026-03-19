using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using EarthBound.World.Blocks;

namespace EarthBound.World
{
    public class Chunk
    {
        // Fast 1D array index calculation[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private int GetIndex(int x, int y, int z)
        {
            return (y * SIZE * SIZE) + (z * SIZE) + x;
        }
        public const int SIZE = 16;
        public const int HEIGHT = 256;
        public const int SEA_LEVEL = 64;

        public Vector2i Coord;
        public Vector3 Position;
        public Box3 AABB;
        public int SolidIndexCount = 0;
        public int WaterIndexCount = 0;
        // Now storing compressed uints instead of heavy Vertex structs
        private uint[] solidVertexData;
        private uint[] solidIndexData;
        private uint[] waterVertexData;
        private uint[] waterIndexData;
        public int MinSolidY = 0;
        public int MaxSolidY = 255;
        // (СЛОИ) ---
        public int[] SolidBandCounts = new int[16];
        public IntPtr[] SolidBandOffsets = new IntPtr[16];
        // Среднее sunLight в каждом band (считается при BuildMesh)
        public byte[] BandAvgSunLight = new byte[16];
        public int[] WaterBandCounts = new int[16];
        public IntPtr[] WaterBandOffsets = new IntPtr[16];
        [ThreadStatic] private static List<uint>[] ts_waterBandIndices;

        [ThreadStatic] private static List<uint>[] ts_solidBandIndices;
        public int ssboSolid = -1;
        public int ssboWater = -1;
        private VAO dummyVAO; // Empty VAO needed by OpenGL for SSBO

        // --- ДЛЯ 3D МОДЕЛЕЙ В ЧАНКЕ --- и для прочей пизды
        internal VAO modelVAO;
        internal VBO modelVBO_Pos, modelVBO_UV, modelVBO_Color, modelVBO_Light;
        internal IBO modelIBO;
        public int modelIndexCount = 0;
        public bool HasModelMesh = false;
        public int SurfaceY = 0; // Максимальная Y поверхности в этом чанке

        private List<Vector3> threadModelVerts, threadModelUVs, threadModelColors;
        private List<Vector2> threadModelLights;
        private List<uint> threadModelIndices; [ThreadStatic] private static List<Vector3> ts_modelVerts;
        [ThreadStatic] private static List<Vector3> ts_modelUVs;
        [ThreadStatic] private static List<Vector3> ts_modelColors;
        [ThreadStatic] private static List<Vector2> ts_modelLights;
        [ThreadStatic] private static List<uint> ts_modelIndices;

        // --- THREAD MEMORY POOLS (No GC garbage!) ---
        [ThreadStatic] private static List<Vector3> ts_solidVerts;
        [ThreadStatic] private static List<Vector3> ts_solidUVs; [ThreadStatic] private static List<Vector3> ts_solidColors;
        [ThreadStatic] private static List<Vector2> ts_solidLights;
        [ThreadStatic] private static List<uint> ts_solidIndices;

        [ThreadStatic] private static List<Vector3> ts_waterVerts; [ThreadStatic] private static List<Vector3> ts_waterUVs;
        [ThreadStatic] private static List<Vector3> ts_waterColors;
        [ThreadStatic] private static List<Vector2> ts_waterLights;
        [ThreadStatic] private static List<uint> ts_waterIndices;

        internal IBO iboSolid, iboWater;
            private ChunkBlock[] chunkBlocks;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            // 1D array of size 16 * 256 * 16 = 65536
            chunkBlocks = new ChunkBlock[SIZE * HEIGHT * SIZE];
            AABB = new Box3(Position, Position + new Vector3(SIZE, HEIGHT, SIZE));
        }

        public bool HasFire = false;
        public bool HasSolidMesh = false;
        public bool HasWaterMesh = false;
        // 3D Flood Fill: Битовые маски для КАЖДОЙ из 16 секций в высоту
        // Биты: 0=X+, 1=X-, 2=Z+, 3=Z-, 4=Y+ (Вверх), 5=Y- (Вниз)
        // 3D Flood Fill: 36-БИТНАЯ МАТРИЦА СВЯЗНОСТИ
        public ulong[] BandOpenFaces = new ulong[16];
        public bool IsOcclusionReady = false;

        public void ComputeOpenFaces()
        {
            IsOcclusionReady = false;
            int[] dx = { 1, -1, 0, 0, 0, 0 };
            int[] dy = { 0, 0, 0, 0, 1, -1 };
            int[] dz = { 0, 0, 1, -1, 0, 0 };

            for (int band = 0; band < 16; band++)
            {
                int startY = band * 16;
                ulong matrix = 0;

                // Для каждой из 6 граней запускаем поиск путей
                for (int face = 0; face < 6; face++)
                {
                    bool[,,] visited = new bool[16, 16, 16];
                    Queue<(int, int, int)> q = new Queue<(int, int, int)>();

                    // Заходим только с ОДНОЙ грани
                    for (int a = 0; a < 16; a++)
                    {
                        for (int b = 0; b < 16; b++)
                        {
                            if (face == 0) TryAdd(15, a, b, visited, q, startY);
                            else if (face == 1) TryAdd(0, a, b, visited, q, startY);
                            else if (face == 2) TryAdd(a, b, 15, visited, q, startY);
                            else if (face == 3) TryAdd(a, b, 0, visited, q, startY);
                            else if (face == 4) TryAdd(a, 15, b, visited, q, startY);
                            else if (face == 5) TryAdd(a, 0, b, visited, q, startY);
                        }
                    }

                    bool[] reached = new bool[6];

                    while (q.Count > 0)
                    {
                        var (x, y, z) = q.Dequeue();

                        if (x == 15) reached[0] = true;
                        if (x == 0) reached[1] = true;
                        if (z == 15) reached[2] = true;
                        if (z == 0) reached[3] = true;
                        if (y == 15) reached[4] = true;
                        if (y == 0) reached[5] = true;

                        for (int d = 0; d < 6; d++)
                        {
                            int nx = x + dx[d];
                            int ny = y + dy[d];
                            int nz = z + dz[d];
                            if (nx < 0 || nx > 15 || ny < 0 || ny > 15 || nz < 0 || nz > 15) continue;
                            TryAdd(nx, ny, nz, visited, q, startY);
                        }
                    }

                    // Записываем до каких граней мы смогли дойти из ЭТОЙ грани
                    for (int outFace = 0; outFace < 6; outFace++)
                    {
                        if (reached[outFace])
                        {
                            matrix |= (1UL << (face * 6 + outFace));
                        }
                    }
                }
                BandOpenFaces[band] = matrix;
            }
            IsOcclusionReady = true;
        }

        private void TryAdd(int x, int y, int z, bool[,,] visited, Queue<(int, int, int)> q, int startY)
        {
            if (visited[x, y, z]) return;
            if (BlocksManager.GetBlock(GetBlockType(x, startY + y, z)).IsSolid) return;
            visited[x, y, z] = true;
            q.Enqueue((x, y, z));
        }

        // Стадии жизни чанк
        public enum ChunkState
        {
            Empty,       // Только создан, данных нет
            Generated,   // Блоки сгенерированы
            Lit,         // Освещение рассчитано
            Meshed,      // Меш построен
            Ready        // Загружен в GPU, готов к рендеру
        }

        public ChunkState State = ChunkState.Empty;
        public bool HasTransparentMesh => HasWaterMesh; // алиас — оба теперь одно поле

        public bool IsQueuedForRemesh = false; // Protection against infinite updates
        private readonly object meshLock = new object(); // Lock for threads

        private BlockType[] CreateLocalCache(WorldClass world)
        {
            int cacheWidth = SIZE + 2;
            int cacheHeight = HEIGHT + 2;
            int cacheDepth = SIZE + 2;
            BlockType[] cache = new BlockType[cacheWidth * cacheHeight * cacheDepth];

            // Fill with air by default
            for (int i = 0; i < cache.Length; i++) cache[i] = BlockType.AIR;

            int wpx = (int)Position.X;
            int wpz = (int)Position.Z;

            // Query world ONLY at edges (neighbors)
            for (int x = -1; x <= SIZE; x++)
            {
                for (int y = -1; y <= HEIGHT; y++)
                {
                    for (int z = -1; z <= SIZE; z++)
                    {
                        bool isInside = x >= 0 && x < SIZE && y >= 0 && y < HEIGHT && z >= 0 && z < SIZE;

                        BlockType type;
                        if (isInside)
                        {
                            type = GetBlockType(x, y, z);
                        }
                        else
                        {
                            // Take edges from the world
                            if (y < 0 || y >= HEIGHT) type = BlockType.AIR;
                            else type = world.GetBlock(new Vector3(wpx + x, y, wpz + z));
                        }

                        int cacheIdx = ((y + 1) * cacheWidth * cacheDepth) + ((z + 1) * cacheWidth) + (x + 1);
                        cache[cacheIdx] = type;
                    }
                }
            }
            return cache;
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
                            int idx = GetIndex(x, y, z);
                            rawData[i] = (byte)chunkBlocks[idx].Type;
                            rawData[i + 1] = chunkBlocks[idx].Data;
                            rawData[i + 2] = chunkBlocks[idx].Light;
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

                        int idx = GetIndex(x, y, z);
                        chunkBlocks[idx] = new ChunkBlock(type, meta);
                        chunkBlocks[idx].Light = light;
                        i += step;
                    }
        }

        public void SetBlock(int x, int y, int z, BlockType type, byte data = 0)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
                chunkBlocks[GetIndex(x, y, z)] = new ChunkBlock(type, data);
        }

        public ChunkBlock GetChunkBlockData(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return new ChunkBlock(BlockType.AIR);
            return chunkBlocks[GetIndex(x, y, z)];
        }

        public BlockType GetBlockType(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return BlockType.AIR;
            return chunkBlocks[GetIndex(x, y, z)].Type;
        }

        public byte GetBlockData(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 0;
            return chunkBlocks[GetIndex(x, y, z)].Data;
        }

        public void SetSunLight(int x, int y, int z, int val)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
                chunkBlocks[GetIndex(x, y, z)].SetSunLight(val);
        }

        public int GetSunLight(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 15;
            return chunkBlocks[GetIndex(x, y, z)].GetSunLight();
        }

        public void SetBlockLight(int x, int y, int z, int val)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
                chunkBlocks[GetIndex(x, y, z)].SetBlockLight(val);
        }

        public int GetBlockLight(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return 0;
            return chunkBlocks[GetIndex(x, y, z)].GetBlockLight();
        }

        public void GenerateBlocks(WorldClass world)
        {
            // Now TerrainGenerator does all the work
            // It will calculate density, caves, biomes and place trees itself.
            world.Generator.FillChunk(this);
        }

        public void BuildMesh(WorldClass world)
        {
            int minY = Chunk.HEIGHT, maxY = 0;
            for (int bx = 0; bx < SIZE; bx++)
                for (int bz = 0; bz < SIZE; bz++)
                    for (int by = 0; by < HEIGHT; by++)
                        if (GetBlockType(bx, by, bz) != BlockType.AIR)
                        { if (by < minY) minY = by; if (by > maxY) maxY = by; }

            MinSolidY = minY == HEIGHT ? 0 : minY;
            MaxSolidY = maxY;

            // Ищем поверхность — первый блок сверху с sunLight > 0 снизу которого sunLight == 0
            int surfaceY = 0;
            for (int bx = 0; bx < SIZE; bx++)
                for (int bz = 0; bz < SIZE; bz++)
                    for (int by = HEIGHT - 1; by > 0; by--)
                        if (GetBlockType(bx, by, bz) != BlockType.AIR &&
                            GetChunkBlockData(bx, by, bz).GetSunLight() == 0 &&
                            GetChunkBlockData(bx, by + 1 < HEIGHT ? by + 1 : by, bz).GetSunLight() > 0)
                        {
                            if (by > surfaceY) surfaceY = by;
                            break;
                        }
            SurfaceY = surfaceY;

            // Считаем среднее sunLight каждого band
            for (int band = 0; band < 16; band++)
            {
                int bandY0 = band * 16;
                int total = 0, count = 0;
                for (int bx = 0; bx < SIZE; bx++)
                    for (int bz = 0; bz < SIZE; bz++)
                        for (int by = bandY0; by < bandY0 + 16; by++)
                        {
                            total += GetChunkBlockData(bx, by, bz).GetSunLight();
                            count++;
                        }
                BandAvgSunLight[band] = (byte)(total / count);
            }

            if (ts_solidVerts == null)
            {
                ts_solidVerts = new List<Vector3>(8192);
                ts_solidUVs = new List<Vector3>(8192);
                ts_solidColors = new List<Vector3>(8192);
                ts_solidLights = new List<Vector2>(8192);
                ts_solidIndices = new List<uint>(12288);

                ts_waterVerts = new List<Vector3>(4096);
                ts_waterUVs = new List<Vector3>(4096);
                ts_waterColors = new List<Vector3>(4096);
                ts_waterLights = new List<Vector2>(4096);
                ts_waterIndices = new List<uint>(6144);

                ts_modelVerts = new List<Vector3>(1024); ts_modelUVs = new List<Vector3>(1024);
                ts_modelColors = new List<Vector3>(1024); ts_modelLights = new List<Vector2>(1024);
                ts_modelIndices = new List<uint>(3072);

                // Инициализация слоев для оптимизации пещер
                ts_solidBandIndices = new List<uint>[16];
                for (int i = 0; i < 16; i++) ts_solidBandIndices[i] = new List<uint>(2048);
                ts_waterBandIndices = new List<uint>[16];
                for (int i = 0; i < 16; i++) ts_waterBandIndices[i] = new List<uint>(1024);
            }

            ts_modelVerts.Clear(); ts_modelUVs.Clear(); ts_modelColors.Clear(); ts_modelLights.Clear(); ts_modelIndices.Clear();
            ts_solidVerts.Clear(); ts_solidUVs.Clear(); ts_solidColors.Clear(); ts_solidLights.Clear(); ts_solidIndices.Clear();
            ts_waterVerts.Clear(); ts_waterUVs.Clear(); ts_waterColors.Clear(); ts_waterLights.Clear(); ts_waterIndices.Clear();
            for (int i = 0; i < 16; i++) ts_solidBandIndices[i].Clear();
            for (int i = 0; i < 16; i++) ts_waterBandIndices[i].Clear();

            bool tHasFire = false;
            uint tSolidVertexCount = 0; // Считаем ВЕРШИНЫ, а не индексы
            uint tWaterIndexCount = 0;

            for (int x = 0; x < SIZE; x++)
            {
                for (int y = 0; y < HEIGHT; y++)
                {
                    for (int z = 0; z < SIZE; z++)
                    {
                        ChunkBlock data = chunkBlocks[GetIndex(x, y, z)];
                        if (data.Type == BlockType.AIR) continue;
                        if (data.Type == BlockType.FIRE) tHasFire = true;

                        Block blockLogic = BlocksManager.GetBlock(data.Type);
                        Vector3 wPos = Position + new Vector3(x, y, z);
                        Vector3i lPos = new Vector3i(x, y, z);

                        if (blockLogic.IsModel)
                        {
                            uint startV = (uint)ts_modelVerts.Count;
                            blockLogic.GenerateModelVertices(this, lPos, wPos, ts_modelVerts, ts_modelUVs, ts_modelColors, ts_modelLights, ts_modelIndices, startV, world);
                        }
                        else if (blockLogic.IsTransparent && (data.Type == BlockType.WATER || data.Type == BlockType.LAVA || data.Type == BlockType.ICE || data.Type == BlockType.GLASS))
                        {
                            int startV = ts_waterVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, ts_waterVerts, ts_waterUVs, ts_waterColors, ts_waterLights, world);
                            int added = ts_waterVerts.Count - startV;

                            int band = y / 16;
                            for (int i = 0; i < added; i += 4)
                            {
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 0);
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 1);
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 2);
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 2);
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 3);
                                ts_waterBandIndices[band].Add(tWaterIndexCount + 0);
                                tWaterIndexCount += 4;
                            }
                        }
                        else
                        {
                            int startV = ts_solidVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, ts_solidVerts, ts_solidUVs, ts_solidColors, ts_solidLights, world);
                            int added = ts_solidVerts.Count - startV;

                            // === ХИТРАЯ РАСКИДКА ПО СЛОЯМ (SUB-CHUNKS) ===
                            int band = y / 16;
                            for (int i = 0; i < added; i += 4)
                            {
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 0);
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 1);
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 2);
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 2);
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 3);
                                ts_solidBandIndices[band].Add(tSolidVertexCount + 0);
                                tSolidVertexCount += 4;
                            }
                        }
                    }
                }
            }

            // Упаковка Solid
            uint[] finalSolidVerts = new uint[ts_solidVerts.Count * 2];
            for (int i = 0; i < ts_solidVerts.Count; i++)
            {
                Vector3 p = ts_solidVerts[i]; Vector3 uv = ts_solidUVs[i];
                Vector3 c = ts_solidColors[i]; Vector2 l = ts_solidLights[i];

                uint x = (uint)Math.Clamp(MathF.Round((p.X - Position.X + 1.0f) * 8f), 0, 255);
                uint y = (uint)Math.Clamp(MathF.Round(p.Y * 8f), 0, 4095);
                uint z = (uint)Math.Clamp(MathF.Round((p.Z - Position.Z + 1.0f) * 8f), 0, 255);
                uint u = uv.X > 0.5f ? 1u : 0u; uint v = uv.Y > 0.5f ? 1u : 0u;

                uint layer = (uint)MathF.Floor((float)Math.Round(uv.Z, 2));
                uint r = (uint)Math.Clamp(c.X * 15f, 0, 15); uint g = (uint)Math.Clamp(c.Y * 15f, 0, 15);
                uint b = (uint)Math.Clamp(c.Z * 15f, 0, 15); uint sl = (uint)Math.Clamp(l.X, 0, 15);
                uint bl = (uint)Math.Clamp(l.Y, 0, 15);

                finalSolidVerts[i * 2] = x | (y << 8) | (z << 20) | (u << 28) | (v << 29);
                finalSolidVerts[i * 2 + 1] = r | (g << 4) | (b << 8) | (sl << 12) | (bl << 16) | (layer << 20);
            }

            // Склеиваем слои индексов в один массив, запоминая смещения
            int[] tBandCounts = new int[16];
            IntPtr[] tBandOffsets = new IntPtr[16];
            int currentOffset = 0;
            List<uint> flatIndices = new List<uint>(ts_solidVerts.Count * 6 / 4);

            for (int i = 0; i < 16; i++)
            {
                tBandCounts[i] = ts_solidBandIndices[i].Count;
                tBandOffsets[i] = (IntPtr)(currentOffset * sizeof(uint));
                flatIndices.AddRange(ts_solidBandIndices[i]);
                currentOffset += ts_solidBandIndices[i].Count;
            }
            uint[] finalSolidIndices = flatIndices.ToArray();

            // Упаковка Water
            uint[] finalWaterVerts = new uint[ts_waterVerts.Count * 2];
            for (int i = 0; i < ts_waterVerts.Count; i++)
            {
                Vector3 p = ts_waterVerts[i]; Vector3 uv = ts_waterUVs[i];
                Vector3 c = ts_waterColors[i]; Vector2 l = ts_waterLights[i];

                uint x = (uint)Math.Clamp(MathF.Round((p.X - Position.X + 1.0f) * 8f), 0, 255);
                uint y = (uint)Math.Clamp(MathF.Round(p.Y * 8f), 0, 4095);
                uint z = (uint)Math.Clamp(MathF.Round((p.Z - Position.Z + 1.0f) * 8f), 0, 255);
                uint u = uv.X > 0.5f ? 1u : 0u; uint v = uv.Y > 0.5f ? 1u : 0u;

                float cleanZ = (float)Math.Round(uv.Z, 2);
                uint layer = (uint)MathF.Floor(cleanZ);
                uint isWater = (cleanZ - layer > 0.05f) ? 1u : 0u;

                uint flowData = 5;
                if (isWater == 1u)
                {
                    int bx = (int)MathF.Floor(p.X - Position.X); int by = (int)MathF.Floor(p.Y); int bz = (int)MathF.Floor(p.Z - Position.Z);
                    if (bx >= 0 && bx < SIZE && by >= 0 && by < HEIGHT && bz >= 0 && bz < SIZE)
                    {
                        byte myData = chunkBlocks[GetIndex(bx, by, bz)].Data;
                        byte myLvl = (myData == 0 || myData == 8) ? (byte)8 : (myData > 8 ? (byte)(myData - 8) : myData);
                        if (myLvl < 8)
                        {
                            int fx = 0, fz = 0;
                            byte pX = bx > 0 ? chunkBlocks[GetIndex(bx - 1, by, bz)].Data : (byte)0;
                            byte nX = bx < SIZE - 1 ? chunkBlocks[GetIndex(bx + 1, by, bz)].Data : (byte)0;
                            byte pZ = bz > 0 ? chunkBlocks[GetIndex(bx, by, bz - 1)].Data : (byte)0;
                            byte nZ = bz < SIZE - 1 ? chunkBlocks[GetIndex(bx, by, bz + 1)].Data : (byte)0;
                            if ((pX == 0 && chunkBlocks[GetIndex(bx - 1, by, bz)].Type == BlockType.WATER) || pX > 8) pX = 8;
                            if ((nX == 0 && chunkBlocks[GetIndex(bx + 1, by, bz)].Type == BlockType.WATER) || nX > 8) nX = 8;
                            if ((pZ == 0 && chunkBlocks[GetIndex(bx, by, bz - 1)].Type == BlockType.WATER) || pZ > 8) pZ = 8;
                            if ((nZ == 0 && chunkBlocks[GetIndex(bx, by, bz + 1)].Type == BlockType.WATER) || nZ > 8) nZ = 8;
                            if (pX > myLvl) fx += 1; if (nX > myLvl) fx -= 1;
                            if (pZ > myLvl) fz += 1; if (nZ > myLvl) fz -= 1;
                            flowData = (uint)((fx + 1) | ((fz + 1) << 2));
                        }
                    }
                }

                uint r = (uint)Math.Clamp(c.X * 15f, 0, 15); uint g = (uint)Math.Clamp(c.Y * 15f, 0, 15);
                uint b = (uint)Math.Clamp(c.Z * 15f, 0, 15); uint sl = (uint)Math.Clamp(l.X, 0, 15);
                uint bl = (uint)Math.Clamp(l.Y, 0, 15);
                uint isLava = (chunkBlocks[GetIndex((int)(p.X - Position.X), (int)p.Y, (int)(p.Z - Position.Z))].Type == BlockType.LAVA) ? 1u : 0u;

                finalWaterVerts[i * 2] = x | (y << 8) | (z << 20) | (u << 28) | (v << 29) | (isWater << 30) | (isLava << 31);
                finalWaterVerts[i * 2 + 1] = r | (g << 4) | (b << 8) | (sl << 12) | (bl << 16) | (layer << 20) | (flowData << 28);
            }
            // Склеиваем water bands
            int[] tWaterBandCounts = new int[16];
            IntPtr[] tWaterBandOffsets = new IntPtr[16];
            int waterOffset = 0;
            List<uint> flatWaterIndices = new List<uint>();
            for (int i = 0; i < 16; i++)
            {
                tWaterBandCounts[i] = ts_waterBandIndices[i].Count;
                tWaterBandOffsets[i] = (IntPtr)(waterOffset * sizeof(uint));
                flatWaterIndices.AddRange(ts_waterBandIndices[i]);
                waterOffset += ts_waterBandIndices[i].Count;
            }
            uint[] finalWaterIndices = flatWaterIndices.ToArray();

            lock (meshLock)
            {
                SolidBandCounts = tBandCounts;
                SolidBandOffsets = tBandOffsets;
                WaterBandCounts = tWaterBandCounts;
                WaterBandOffsets = tWaterBandOffsets;
                solidVertexData = finalSolidVerts;
                solidIndexData = finalSolidIndices;
                waterVertexData = finalWaterVerts;
                waterIndexData = finalWaterIndices;
                HasFire = tHasFire;
                this.threadModelVerts = new List<Vector3>(ts_modelVerts);
                this.threadModelUVs = new List<Vector3>(ts_modelUVs);
                this.threadModelColors = new List<Vector3>(ts_modelColors);
                this.threadModelLights = new List<Vector2>(ts_modelLights);
                this.threadModelIndices = new List<uint>(ts_modelIndices);
            }
        }

        public static void BindChunkTexture(TextureArray array) { array.Bind(); }

        public void UploadBuffers(WorldClass world)
        {
            lock (meshLock)
            {
                HasSolidMesh = solidIndexData != null && solidIndexData.Length > 0;
                HasWaterMesh = waterIndexData != null && waterIndexData.Length > 0;

                // --- SOLID: индивидуальный SSBO без лимитов ---
                if (HasSolidMesh)
                {
                    if (ssboSolid == -1) ssboSolid = GL.GenBuffer();
                    GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboSolid);
                    GL.BufferData(BufferTarget.ShaderStorageBuffer,
                        solidVertexData.Length * sizeof(uint), solidVertexData,
                        BufferUsageHint.DynamicDraw);

                    if (iboSolid == null) iboSolid = new IBO(new List<uint>(solidIndexData));
                    else iboSolid.UpdateData(new List<uint>(solidIndexData));
                    SolidIndexCount = solidIndexData.Length;
                }
                else
                {
                    if (ssboSolid != -1) { GL.DeleteBuffer(ssboSolid); ssboSolid = -1; }
                    SolidIndexCount = 0;
                }

                // --- WATER: индивидуальный SSBO без лимитов ---
                if (HasWaterMesh)
                {
                    if (ssboWater == -1) ssboWater = GL.GenBuffer();
                    GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboWater);
                    GL.BufferData(BufferTarget.ShaderStorageBuffer,
                        waterVertexData.Length * sizeof(uint), waterVertexData,
                        BufferUsageHint.DynamicDraw);

                    if (iboWater == null) iboWater = new IBO(new List<uint>(waterIndexData));
                    else iboWater.UpdateData(new List<uint>(waterIndexData));
                    WaterIndexCount = waterIndexData.Length;
                }
                else
                {
                    if (ssboWater != -1) { GL.DeleteBuffer(ssboWater); ssboWater = -1; }
                    WaterIndexCount = 0;
                }

                // --- МОДЕЛИ (VAO, без изменений) ---
                HasModelMesh = threadModelIndices != null && threadModelIndices.Count > 0;
                if (HasModelMesh)
                {
                    if (modelVAO == null)
                    {
                        modelVAO = new VAO(); modelVAO.Bind();
                        modelVBO_Pos = new VBO(threadModelVerts); modelVAO.LinkToVAO(0, 3, modelVBO_Pos);
                        modelVBO_UV = new VBO(threadModelUVs); modelVAO.LinkToVAO(1, 3, modelVBO_UV);
                        modelVBO_Color = new VBO(threadModelColors); modelVAO.LinkToVAO(2, 3, modelVBO_Color);
                        modelVBO_Light = new VBO(threadModelLights); modelVAO.LinkToVAO(3, 2, modelVBO_Light);
                        modelIBO = new IBO(threadModelIndices);
                        modelVAO.Unbind();
                    }
                    else
                    {
                        modelVBO_Pos.UpdateData(threadModelVerts); modelVBO_UV.UpdateData(threadModelUVs);
                        modelVBO_Color.UpdateData(threadModelColors); modelVBO_Light.UpdateData(threadModelLights);
                        modelIBO.UpdateData(threadModelIndices);
                    }
                    modelIndexCount = threadModelIndices.Count;
                }

                State = ChunkState.Ready;
            }
        }

        public void RenderModels(ShaderProgram program)
        {
            if (!HasModelMesh || modelVAO == null) return;
            Matrix4 modelMat = Matrix4.Identity; // Координаты уже мировые
            GL.UniformMatrix4(GL.GetUniformLocation(program.ID, "model"), true, ref modelMat);
            modelVAO.Bind();
            modelIBO.Bind();
            GL.DrawElements(PrimitiveType.Triangles, modelIndexCount, DrawElementsType.UnsignedInt, 0);
            modelVAO.Unbind();
        }
    }
}

