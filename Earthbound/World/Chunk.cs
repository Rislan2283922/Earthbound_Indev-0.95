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

        // --- НОВЫЕ ПОЛЯ ДЛЯ ХРАНЕНИЯ МЕША ---
        private EarthBound.Graphics.TerrainVertex[] solidVertexData;
        private uint[] solidIndexData;
        private EarthBound.Graphics.TerrainVertex[] waterVertexData;
        private uint[] waterIndexData;

        // --- ПУЛЫ ПАМЯТИ ДЛЯ ПОТОКОВ (Без GC мусора!) ---
        [ThreadStatic] private static List<Vector3> ts_solidVerts;
        [ThreadStatic] private static List<Vector3> ts_solidUVs;
        [ThreadStatic] private static List<Vector3> ts_solidColors;
        [ThreadStatic] private static List<Vector2> ts_solidLights;
        [ThreadStatic] private static List<uint> ts_solidIndices;

        [ThreadStatic] private static List<Vector3> ts_waterVerts;
        [ThreadStatic] private static List<Vector3> ts_waterUVs;
        [ThreadStatic] private static List<Vector3> ts_waterColors;
        [ThreadStatic] private static List<Vector2> ts_waterLights;
        [ThreadStatic] private static List<uint> ts_waterIndices;

        private ChunkBlock[] chunkBlocks;
        // --- Оптимизированные OpenGL Объекты ---
        private VAO vaoSolid, vaoWater;
        private int vboSolidID = -1, vboWaterID = -1; // Теперь используем сырые ID для скорости
        private IBO iboSolid, iboWater;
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
            // 1. Инициализируем пулы для текущего потока (Один раз за всё время игры!)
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
            }

            // 2. Очищаем списки (память не удаляется, просто сбрасывается счетчик)
            ts_solidVerts.Clear();
            ts_solidUVs.Clear();
            ts_solidColors.Clear();
            ts_solidLights.Clear();
            ts_solidIndices.Clear();

            ts_waterVerts.Clear();
            ts_waterUVs.Clear();
            ts_waterColors.Clear();
            ts_waterLights.Clear();
            ts_waterIndices.Clear();

            bool tHasFire = false;
            uint tSolidIndexCount = 0;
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

                        if (blockLogic.IsTransparent && (data.Type == BlockType.WATER || data.Type == BlockType.LAVA || data.Type == BlockType.ICE || data.Type == BlockType.GLASS))
                        {
                            int startV = ts_waterVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, ts_waterVerts, ts_waterUVs, ts_waterColors, ts_waterLights, world);
                            int added = ts_waterVerts.Count - startV;

                            for (int i = 0; i < added; i += 4)
                            {
                                ts_waterIndices.Add(tWaterIndexCount + 0);
                                ts_waterIndices.Add(tWaterIndexCount + 1);
                                ts_waterIndices.Add(tWaterIndexCount + 2);
                                ts_waterIndices.Add(tWaterIndexCount + 2);
                                ts_waterIndices.Add(tWaterIndexCount + 3);
                                ts_waterIndices.Add(tWaterIndexCount + 0);
                                tWaterIndexCount += 4;
                            }
                        }
                        else
                        {
                            int startV = ts_solidVerts.Count;
                            blockLogic.GenerateTerrainVertices(this, lPos, wPos, ts_solidVerts, ts_solidUVs, ts_solidColors, ts_solidLights, world);
                            int added = ts_solidVerts.Count - startV;

                            for (int i = 0; i < added; i += 4)
                            {
                                ts_solidIndices.Add(tSolidIndexCount + 0);
                                ts_solidIndices.Add(tSolidIndexCount + 1);
                                ts_solidIndices.Add(tSolidIndexCount + 2);
                                ts_solidIndices.Add(tSolidIndexCount + 2);
                                ts_solidIndices.Add(tSolidIndexCount + 3);
                                ts_solidIndices.Add(tSolidIndexCount + 0);
                                tSolidIndexCount += 4;
                            }
                        }
                    }
                }
            }

            // 3. Упаковываем в Interleaved формат
            EarthBound.Graphics.TerrainVertex[] finalSolidVerts = new EarthBound.Graphics.TerrainVertex[ts_solidVerts.Count];
            for (int i = 0; i < ts_solidVerts.Count; i++)
            {
                finalSolidVerts[i].Position = ts_solidVerts[i];
                finalSolidVerts[i].TexCoord = ts_solidUVs[i];
                finalSolidVerts[i].Color = ts_solidColors[i];
                finalSolidVerts[i].Light = ts_solidLights[i];
            }
            uint[] finalSolidIndices = ts_solidIndices.ToArray();

            EarthBound.Graphics.TerrainVertex[] finalWaterVerts = new EarthBound.Graphics.TerrainVertex[ts_waterVerts.Count];
            for (int i = 0; i < ts_waterVerts.Count; i++)
            {
                finalWaterVerts[i].Position = ts_waterVerts[i];
                finalWaterVerts[i].TexCoord = ts_waterUVs[i];
                finalWaterVerts[i].Color = ts_waterColors[i];
                finalWaterVerts[i].Light = ts_waterLights[i];
            }
            uint[] finalWaterIndices = ts_waterIndices.ToArray();

            // 4. Безопасно передаем готовые массивы
            lock (meshLock)
            {
                solidVertexData = finalSolidVerts;
                solidIndexData = finalSolidIndices;
                waterVertexData = finalWaterVerts;
                waterIndexData = finalWaterIndices;
                HasFire = tHasFire;
            }
        }

        public static void BindChunkTexture(TextureArray array) { array.Bind(); }

        public void UploadBuffers()
        {
            lock (meshLock)
            {
                HasSolidMesh = solidIndexData != null && solidIndexData.Length > 0;
                HasWaterMesh = waterIndexData != null && waterIndexData.Length > 0;

                if (HasSolidMesh)
                {
                    if (vaoSolid == null)
                    {
                        vaoSolid = new VAO();
                        vaoSolid.Bind();

                        int vboID = GL.GenBuffer();
                        GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
                        GL.BufferData(BufferTarget.ArrayBuffer, solidVertexData.Length * EarthBound.Graphics.TerrainVertex.SizeInBytes, solidVertexData, BufferUsageHint.DynamicDraw);

                        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 0);
                        GL.EnableVertexAttribArray(0);
                        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 12);
                        GL.EnableVertexAttribArray(1);
                        GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 24);
                        GL.EnableVertexAttribArray(2);
                        GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 36);
                        GL.EnableVertexAttribArray(3);

                        // Чтобы не ломать твой класс IBO, передаем массив как List
                        iboSolid = new IBO(new List<uint>(solidIndexData));
                        vaoSolid.Unbind();
                    }
                    else
                    {
                        vaoSolid.Bind();
                        // Обновляем буфер. В OpenTK нет прямого доступа к VBO ID из твоего класса VAO, 
                        // поэтому лучше пересоздавать VAO/VBO для чанка при обновлении. Это надежнее для твоего кода.
                        vaoSolid.Delete();
                        iboSolid.Delete();

                        vaoSolid = new VAO();
                        vaoSolid.Bind();
                        int vboID = GL.GenBuffer();
                        GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
                        GL.BufferData(BufferTarget.ArrayBuffer, solidVertexData.Length * EarthBound.Graphics.TerrainVertex.SizeInBytes, solidVertexData, BufferUsageHint.DynamicDraw);
                        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 0);
                        GL.EnableVertexAttribArray(0);
                        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 12);
                        GL.EnableVertexAttribArray(1);
                        GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 24);
                        GL.EnableVertexAttribArray(2);
                        GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 36);
                        GL.EnableVertexAttribArray(3);
                        iboSolid = new IBO(new List<uint>(solidIndexData));
                        vaoSolid.Unbind();
                    }
                }

                // АНАЛОГИЧНО ДЛЯ ВОДЫ (waterVertexData и waterIndexData)
                if (HasWaterMesh)
                {
                    if (vaoWater != null)
                    {
                        vaoWater.Delete();
                        iboWater.Delete();
                    }

                    vaoWater = new VAO();
                    vaoWater.Bind();
                    int vboID = GL.GenBuffer();
                    GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
                    GL.BufferData(BufferTarget.ArrayBuffer, waterVertexData.Length * EarthBound.Graphics.TerrainVertex.SizeInBytes, waterVertexData, BufferUsageHint.DynamicDraw);

                    GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 0);
                    GL.EnableVertexAttribArray(0);
                    GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 12);
                    GL.EnableVertexAttribArray(1);
                    GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 24);
                    GL.EnableVertexAttribArray(2);
                    GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, EarthBound.Graphics.TerrainVertex.SizeInBytes, 36);
                    GL.EnableVertexAttribArray(3);

                    iboWater = new IBO(new List<uint>(waterIndexData));
                    vaoWater.Unbind();
                }
            }
        }

        public void RenderSolid(ShaderProgram program)
        {
            if (!HasSolidMesh || vaoSolid == null) return;
            vaoSolid.Bind(); iboSolid.Bind();
            GL.DrawElements(PrimitiveType.Triangles, solidIndexData.Length, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderWater(ShaderProgram program)
        {
            if (!HasWaterMesh || vaoWater == null) return;
            vaoWater.Bind(); iboWater.Bind();
            GL.DrawElements(PrimitiveType.Triangles, waterIndexData.Length, DrawElementsType.UnsignedInt, 0);
        }
    }
}