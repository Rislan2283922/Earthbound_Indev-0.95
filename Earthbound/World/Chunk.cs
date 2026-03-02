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
    public class Chunk // <--- Changed to PUBLIC
    {
        // Быстрый расчет индекса в 1D массиве[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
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

        // Mesh Data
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

        private ChunkBlock[] chunkBlocks;
        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            // Одномерный массив размером 16 * 256 * 16 = 65536
            chunkBlocks = new ChunkBlock[SIZE * HEIGHT * SIZE];
            AABB = new Box3(Position, Position + new Vector3(SIZE, HEIGHT, SIZE));
        }

        public bool HasFire = false;

        public bool HasSolidMesh = false;
        public bool HasWaterMesh = false;

        public bool IsQueuedForRemesh = false; // Защита от бесконечного обновления
        private readonly object meshLock = new object(); // Блокировка для потоков

        private BlockType[] CreateLocalCache(WorldClass world)
        {
            int cacheWidth = SIZE + 2; // 18
            int cacheHeight = HEIGHT + 2; // 258
            int cacheDepth = SIZE + 2; // 18
            BlockType[] cache = new BlockType[cacheWidth * cacheHeight * cacheDepth];

            // Заполняем воздухом по умолчанию
            for (int i = 0; i < cache.Length; i++) cache[i] = BlockType.AIR;

            int wpx = (int)Position.X;
            int wpz = (int)Position.Z;

            // Запрашиваем мир ТОЛЬКО по краям (соседи)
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
                            // Края берем из мира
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
            // Теперь всю работу делает TerrainGenerator
            // Он сам рассчитает плотность, пещеры, биомы и поставит деревья.
            world.Generator.FillChunk(this);
        }


        private void GenerateTree(int x, int y, int z, Random rnd, bool snowy)
        {
            int height = rnd.Next(4, 7);
            for (int i = 0; i < height; i++)
                if (y + i < HEIGHT) chunkBlocks[GetIndex(x, y + i, z)] = new ChunkBlock(BlockType.LOG);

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
                            int idx1 = GetIndex(lx, ly, lz);
                            if (chunkBlocks[idx1].Type == BlockType.AIR || chunkBlocks[idx1].Type == BlockType.SNOW_LAYER)
                            {
                                chunkBlocks[idx1] = new ChunkBlock(BlockType.LEAVES);
                                if (snowy && ly + 1 < HEIGHT)
                                {
                                    int idx2 = GetIndex(lx, ly + 1, lz);
                                    if (chunkBlocks[idx2].Type == BlockType.AIR)
                                    {
                                        if (rnd.NextDouble() < 0.3)
                                            chunkBlocks[idx2] = new ChunkBlock(BlockType.SNOW_LAYER);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        public void BuildMesh(WorldClass world)
        {
            // Создаем временные списки, чтобы не сломать рендер в главном потоке
            List<Vector3> tSolidVerts = new List<Vector3>();
            List<Vector3> tSolidUVs = new List<Vector3>();
            List<Vector3> tSolidColors = new List<Vector3>();
            List<Vector2> tSolidLightLevels = new List<Vector2>();
            List<uint> tSolidIndices = new List<uint>();
            uint tSolidIndexCount = 0;

            List<Vector3> tWaterVerts = new List<Vector3>();
            List<Vector3> tWaterUVs = new List<Vector3>();
            List<Vector3> tWaterColors = new List<Vector3>();
            List<Vector2> tWaterLightLevels = new List<Vector2>();
            List<uint> tWaterIndices = new List<uint>();
            uint tWaterIndexCount = 0;

            bool tHasFire = false;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        ChunkBlock data = chunkBlocks[GetIndex(x, y, z)];
                        if (data.Type == BlockType.AIR) continue;
                        if (data.Type == BlockType.FIRE) tHasFire = true;

                        Block blockLogic = BlocksManager.GetBlock(data.Type);
                        Vector3 wPos = Position + new Vector3(x, y, z);
                        Vector3i lPos = new Vector3i(x, y, z);

                        if (blockLogic.IsTransparent && (data.Type == BlockType.WATER || data.Type == BlockType.LAVA || data.Type == BlockType.ICE || data.Type == BlockType.GLASS))

                        {
                            int startV = tWaterVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, tWaterVerts, tWaterUVs, tWaterColors, tWaterLightLevels, world);
                            int added = tWaterVerts.Count - startV;
                            for (int i = 0; i < added; i += 4)
                            {
                                tWaterIndices.Add(tWaterIndexCount + 0);
                                tWaterIndices.Add(tWaterIndexCount + 1);
                                tWaterIndices.Add(tWaterIndexCount + 2);
                                tWaterIndices.Add(tWaterIndexCount + 2);
                                tWaterIndices.Add(tWaterIndexCount + 3);
                                tWaterIndices.Add(tWaterIndexCount + 0);
                                tWaterIndexCount += 4;
                            }
                        }
                        else
                        {
                            int startV = tSolidVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, tSolidVerts, tSolidUVs, tSolidColors, tSolidLightLevels, world);
                            int added = tSolidVerts.Count - startV;
                            for (int i = 0; i < added; i += 4)
                            {
                                tSolidIndices.Add(tSolidIndexCount + 0);
                                tSolidIndices.Add(tSolidIndexCount + 1);
                                tSolidIndices.Add(tSolidIndexCount + 2);
                                tSolidIndices.Add(tSolidIndexCount + 2);
                                tSolidIndices.Add(tSolidIndexCount + 3);
                                tSolidIndices.Add(tSolidIndexCount + 0);
                                tSolidIndexCount += 4;
                            }
                        }
                    }

            // БЕЗОПАСНАЯ ПОДМЕНА ДАННЫХ (Блокируем поток на долю секунды)
            lock (meshLock)
            {
                solidVerts = tSolidVerts;
                solidUVs = tSolidUVs;
                solidColors = tSolidColors;
                solidLightLevels = tSolidLightLevels;
                solidIndices = tSolidIndices;
                solidIndexCount = tSolidIndexCount;

                waterVerts = tWaterVerts;
                waterUVs = tWaterUVs;
                waterColors = tWaterColors;
                waterLightLevels = tWaterLightLevels;
                waterIndices = tWaterIndices;
                waterIndexCount = tWaterIndexCount;

                HasFire = tHasFire;
            }
        }

        public static void BindChunkTexture(TextureArray array) { array.Bind(); }

        public void UploadBuffers()
        {
            lock (meshLock)
            {
                HasSolidMesh = solidIndices.Count > 0;
                HasWaterMesh = waterIndices.Count > 0;

                if (HasSolidMesh)
                {
                    if (vaoSolid == null)
                    {
                        vaoSolid = new VAO();
                        vaoSolid.Bind();
                        vboSolidPos = new VBO(solidVerts); vaoSolid.LinkToVAO(0, 3, vboSolidPos);
                        vboSolidUV = new VBO(solidUVs); vaoSolid.LinkToVAO(1, 3, vboSolidUV);
                        vboSolidColor = new VBO(solidColors); vaoSolid.LinkToVAO(2, 3, vboSolidColor);
                        vboSolidLight = new VBO(solidLightLevels); vaoSolid.LinkToVAO(3, 2, vboSolidLight);
                        iboSolid = new IBO(solidIndices);
                        vaoSolid.Unbind();
                    }
                    else
                    {
                        // Обновляем существующие буферы без перевыделения (Гораздо быстрее!)
                        vboSolidPos.UpdateData(solidVerts);
                        vboSolidUV.UpdateData(solidUVs);
                        vboSolidColor.UpdateData(solidColors);
                        vboSolidLight.UpdateData(solidLightLevels);
                        iboSolid.UpdateData(solidIndices);
                    }
                }

                if (HasWaterMesh)
                {
                    if (vaoWater == null)
                    {
                        vaoWater = new VAO();
                        vaoWater.Bind();
                        vboWaterPos = new VBO(waterVerts); vaoWater.LinkToVAO(0, 3, vboWaterPos);
                        vboWaterUV = new VBO(waterUVs); vaoWater.LinkToVAO(1, 3, vboWaterUV);
                        vboWaterColor = new VBO(waterColors); vaoWater.LinkToVAO(2, 3, vboWaterColor);
                        vboWaterLight = new VBO(waterLightLevels); vaoWater.LinkToVAO(3, 2, vboWaterLight);
                        iboWater = new IBO(waterIndices);
                        vaoWater.Unbind();
                    }
                    else
                    {
                        vboWaterPos.UpdateData(waterVerts);
                        vboWaterUV.UpdateData(waterUVs);
                        vboWaterColor.UpdateData(waterColors);
                        vboWaterLight.UpdateData(waterLightLevels);
                        iboWater.UpdateData(waterIndices);
                    }
                }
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