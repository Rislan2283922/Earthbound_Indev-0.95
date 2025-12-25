using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
namespace EarthBound.World
{
    internal class Chunk
    {
        public byte[] Serialize()
        {
            using (MemoryStream output = new MemoryStream())
            {
                byte[] rawData = new byte[SIZE * HEIGHT * SIZE * 2];
                int i = 0;
                for (int x = 0; x < SIZE; x++)
                {
                    for (int z = 0; z < SIZE; z++)
                    {
                        for (int y = 0; y < HEIGHT; y++)
                        {
                            rawData[i] = (byte)chunkBlocks[x, y, z].type;
                            rawData[i + 1] = chunkBlocks[x, y, z].Data;
                            i += 2;
                        }
                    }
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
                    byte[] rawData = output.ToArray();
                    ApplyRawData(rawData);
                }
            }
            catch
            {
                ApplyRawData(data);
            }
        }

        private void ApplyRawData(byte[] data)
        {
            int i = 0;
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    for (int y = 0; y < HEIGHT; y++)
                    {
                        if (i + 1 >= data.Length) break;
                        BlockType type = (BlockType)data[i];
                        byte meta = data[i + 1];
                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, meta);
                        i += 2;
                    }
                }
            }
        }

        public const int SIZE = 16;
        public const int HEIGHT = 128;
        public const int SEA_LEVEL = 40;

        public Vector2i Coord;
        public Vector3 Position;

        private List<Vector3> solidVerts = new List<Vector3>();
        private List<Vector3> solidUVs = new List<Vector3>(); // Changed to Vector3 (U, V, Layer)
        private List<Vector3> solidColors = new List<Vector3>();
        private List<uint> solidIndices = new List<uint>();
        private uint solidIndexCount = 0;

        private List<Vector3> waterVerts = new List<Vector3>();
        private List<Vector3> waterUVs = new List<Vector3>(); // Changed to Vector3
        private List<Vector3> waterColors = new List<Vector3>();
        private List<uint> waterIndices = new List<uint>();
        private uint waterIndexCount = 0;

        private VAO vaoSolid, vaoWater;
        // The VBO for UVs now holds Vector3 instead of Vector2
        private VBO vboSolidPos, vboSolidUV, vboSolidColor;
        private VBO vboWaterPos, vboWaterUV, vboWaterColor;
        private IBO iboSolid, iboWater;

        private Block[,,] chunkBlocks;
        public bool HasFire = false;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            chunkBlocks = new Block[SIZE, HEIGHT, SIZE];
        }

        public void SetBlock(int x, int y, int z, BlockType type, byte data = 0)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
            {
                chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, data);
            }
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

        public void GenerateBlocks(WorldClass world)
        {
            Random rnd = new Random(Coord.GetHashCode());

            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    float baseHeight = world.TerrainNoise.GetNoise(gx, gz);
                    float hills = world.BiomeNoise.GetNoise(gx * 2f, gz * 2f);
                    int h = (int)(45 + (baseHeight * 20) + (hills > 0.5f ? hills * 30 : 0));

                    float lakeNoise = world.RiverNoise.GetNoise(gx * 1.5f, gz * 1.5f);
                    bool isLake = (h > 55 && lakeNoise > 0.75f);

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        byte data = 0;

                        if (isLake && y <= h && y > h - 4)
                        {
                            if (y == h) type = BlockType.AIR;
                            else { type = BlockType.WATER; data = 8; }
                        }
                        else if (y <= h)
                        {
                            if (y == 0) type = BlockType.STONE;
                            else
                            {
                                type = BlockType.DIRT;
                                if (y == h)
                                {
                                    if (y < SEA_LEVEL - 1) type = BlockType.SAND;
                                    else if (y < SEA_LEVEL + 2) type = BlockType.SAND;
                                    else type = BlockType.GRASS;
                                }
                                else if (y < h - 4) type = BlockType.STONE;
                            }
                        }
                        else if (y <= SEA_LEVEL)
                        {
                            type = BlockType.WATER; data = 8;
                        }
                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, data);
                    }
                }
            }
            int treeCount = rnd.Next(1, 4);
            for (int t = 0; t < treeCount; t++)
            {
                int tx = rnd.Next(3, SIZE - 3);
                int tz = rnd.Next(3, SIZE - 3);
                int groundY = -1;
                for (int y = HEIGHT - 1; y > 0; y--)
                {
                    BlockType bt = chunkBlocks[tx, y, tz].type;
                    if (bt == BlockType.GRASS) { groundY = y; break; }
                    if (bt == BlockType.WATER || bt == BlockType.SAND) break;
                }
                if (groundY != -1) GenerateTree(tx, groundY + 1, tz, rnd);
            }
        }

        private void GenerateTree(int x, int y, int z, Random rnd)
        {
            int height = rnd.Next(5, 8);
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
                            if (chunkBlocks[lx, ly, lz].type == BlockType.AIR)
                                chunkBlocks[lx, ly, lz] = new Block(new Vector3(lx, ly, lz), BlockType.LEAVES);
                        }
                    }
                }
            }
        }

        public void BuildMesh(WorldClass world)
        {
            solidVerts.Clear(); solidUVs.Clear(); solidColors.Clear(); solidIndices.Clear();
            solidIndexCount = 0;
            waterVerts.Clear(); waterUVs.Clear(); waterColors.Clear(); waterIndices.Clear();
            waterIndexCount = 0;

            HasFire = false;
            int fireFrame = (int)(DateTime.Now.TimeOfDay.TotalSeconds / 0.15) % 2;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;
                        Vector3 wPos = Position + new Vector3(x, y, z);
                        BlockType current = chunkBlocks[x, y, z].type;
                        byte data = chunkBlocks[x, y, z].Data;

                        if (current == BlockType.FIRE)
                        {
                            HasFire = true;
                            // Retrieve texture layer from registry
                            int layer = TextureData.BlockLayerIndices[BlockType.FIRE][Faces.FRONT];

                            List<Vector3> uv = new List<Vector3> {
                            new Vector3(0, 0, layer), new Vector3(1, 0, layer),
                            new Vector3(1, 1, layer), new Vector3(0, 1, layer)
                        };

                            Vector3 tint = new Vector3(1.2f, 1.1f, 1.0f);

                            if (data == 0)
                            {
                                Random rnd = new Random(x * 342 + y * 532 + z * 12321);
                                for (int p = 0; p < 2; p++)
                                {
                                    float ox = (float)(rnd.NextDouble() * 0.4 - 0.2);
                                    float oz = (float)(rnd.NextDouble() * 0.4 - 0.2);
                                    float yOff = 0.005f;

                                    AddFirePlate(
                                        new Vector3(-0.4f + ox, -0.5f + yOff, -0.4f + oz),
                                        new Vector3(0.4f + ox, -0.5f + yOff, 0.4f + oz),
                                        new Vector3(0.4f + ox, 0.5f + yOff, 0.4f + oz),
                                        new Vector3(-0.4f + ox, 0.5f + yOff, -0.4f + oz),
                                        uv, tint, x, y, z
                                    );

                                    AddFirePlate(
                                        new Vector3(-0.4f + ox, -0.5f + yOff, 0.4f + oz),
                                        new Vector3(0.4f + ox, -0.5f + yOff, -0.4f + oz),
                                        new Vector3(0.4f + ox, 0.5f + yOff, -0.4f + oz),
                                        new Vector3(-0.4f + ox, 0.5f + yOff, 0.4f + oz),
                                        uv, tint, x, y, z
                                    );
                                }
                            }
                            else
                            {
                                float offset = 0.52f;
                                Vector3 p1, p2, p3, p4;

                                if (data == 1)
                                {
                                    p1 = new Vector3(0.5f, -0.5f, -offset); p2 = new Vector3(-0.5f, -0.5f, -offset);
                                    p3 = new Vector3(-0.5f, 0.5f, -offset); p4 = new Vector3(0.5f, 0.5f, -offset);
                                }
                                else if (data == 2)
                                {
                                    p1 = new Vector3(-0.5f, -0.5f, offset); p2 = new Vector3(0.5f, -0.5f, offset);
                                    p3 = new Vector3(0.5f, 0.5f, offset); p4 = new Vector3(-0.5f, 0.5f, offset);
                                }
                                else if (data == 3)
                                {
                                    p1 = new Vector3(-offset, -0.5f, -0.5f); p2 = new Vector3(-offset, -0.5f, 0.5f);
                                    p3 = new Vector3(-offset, 0.5f, 0.5f); p4 = new Vector3(-offset, 0.5f, -0.5f);
                                }
                                else
                                {
                                    p1 = new Vector3(offset, -0.5f, 0.5f); p2 = new Vector3(offset, -0.5f, -0.5f);
                                    p3 = new Vector3(offset, 0.5f, -0.5f); p4 = new Vector3(offset, 0.5f, 0.5f);
                                }
                                AddFirePlate(p1, p2, p3, p4, uv, tint, x, y, z);
                            }
                            continue;
                        }

                        CheckFace(x, y, z, wPos, Faces.FRONT, 0, 0, 1, world);
                        CheckFace(x, y, z, wPos, Faces.BACK, 0, 0, -1, world);
                        CheckFace(x, y, z, wPos, Faces.LEFT, -1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.RIGHT, 1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.TOP, 0, 1, 0, world);
                        CheckFace(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0, world);
                    }
        }

        private void AddFirePlate(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, List<Vector3> uv, Vector3 color, int x, int y, int z)
        {
            Vector3 blockLocal = new Vector3(x, y, z);
            waterVerts.Add(p1 + blockLocal + Position);
            waterVerts.Add(p2 + blockLocal + Position);
            waterVerts.Add(p3 + blockLocal + Position);
            waterVerts.Add(p4 + blockLocal + Position);

            waterUVs.AddRange(uv);
            for (int i = 0; i < 4; i++) waterColors.Add(color);

            waterIndices.Add(waterIndexCount + 0);
            waterIndices.Add(waterIndexCount + 1);
            waterIndices.Add(waterIndexCount + 2);
            waterIndices.Add(waterIndexCount + 2);
            waterIndices.Add(waterIndexCount + 3);
            waterIndices.Add(waterIndexCount + 0);

            waterIndices.Add(waterIndexCount + 0);
            waterIndices.Add(waterIndexCount + 3);
            waterIndices.Add(waterIndexCount + 2);
            waterIndices.Add(waterIndexCount + 2);
            waterIndices.Add(waterIndexCount + 1);
            waterIndices.Add(waterIndexCount + 0);

            waterIndexCount += 4;
        }

        private void CheckFace(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz, WorldClass world)
        {
            BlockType current = chunkBlocks[x, y, z].type;
            byte currentData = chunkBlocks[x, y, z].Data;
            BlockType neighbor;
            byte neighborData = 0;

            int nx = x + ox, ny = y + oy, nz = z + oz;
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
            {
                neighbor = chunkBlocks[nx, ny, nz].type;
                neighborData = chunkBlocks[nx, ny, nz].Data;
            }
            else
            {
                Vector3 nPos = wPos + new Vector3(ox, oy, oz);
                neighbor = world.GetBlock(nPos);
                neighborData = world.GetBlockData(nPos);
            }

            bool draw = false;
            if (current == BlockType.WATER || current == BlockType.LAVA)
            {
                if (neighbor == BlockType.AIR || neighbor == BlockType.LEAVES || neighbor == BlockType.GLASS || neighbor == BlockType.DEAD_BUSH || neighbor == BlockType.FIRE)
                    draw = true;
                else if (neighbor == current)
                {
                    if (face == Faces.TOP) draw = false;
                    else if (neighborData < currentData) draw = true;
                }
                else if (neighbor == BlockType.WATER || neighbor == BlockType.LAVA) draw = true;
            }
            else if (!IsOpaque(current))
            {
                if (!IsOpaque(neighbor)) draw = true;
            }
            else
            {
                if (!IsOpaque(neighbor)) draw = true;
            }

            if (draw)
            {
                // Retrieve vertices (local space)
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);

                // Retrieve Layer Index for this specific BlockType and Face
                int layer = 0;
                if (TextureData.BlockLayerIndices.ContainsKey(current) &&
                    TextureData.BlockLayerIndices[current].ContainsKey(face))
                {
                    layer = TextureData.BlockLayerIndices[current][face];
                }

                // Construct UVs for this face (U, V, Layer)
                // Standard quad mapping: (0,0), (1,0), (1,1), (0,1)
                List<Vector3> uvs3D = new List<Vector3>
            {
                new Vector3(0, 0, layer),
                new Vector3(1, 0, layer),
                new Vector3(1, 1, layer),
                new Vector3(0, 1, layer)
            };

                Vector3 color = Vector3.One;
                if (current == BlockType.GRASS)
                {
                    if (face == Faces.TOP) color = new Vector3(0.35f, 0.85f, 0.25f);
                    else if (face == Faces.BOTTOM) color = new Vector3(0.5f, 0.5f, 0.5f);
                    else color = new Vector3(0.45f, 0.85f, 0.35f);
                }
                else if (current == BlockType.LEAVES) color = new Vector3(0.2f, 0.6f, 0.1f);
                else if (current == BlockType.WATER) color = new Vector3(0.8f, 0.9f, 1.0f);

                if (current != BlockType.LAVA && current != BlockType.FIRE)
                {
                    float lightLevel = 1.0f;
                    if (face == Faces.BOTTOM) lightLevel = 0.5f;
                    else if (face != Faces.TOP) lightLevel = 0.8f;
                    if (y < HEIGHT - 1)
                    {
                        BlockType above = GetBlockType(x, y + 1, z);
                        if (above != BlockType.AIR && above != BlockType.WATER && above != BlockType.LAVA && above != BlockType.GLASS && above != BlockType.LEAVES && above != BlockType.FIRE)
                            lightLevel *= 0.6f;
                    }
                    color *= lightLevel;
                }

                if (current == BlockType.WATER)
                {
                    foreach (var v in faceData.vertices) waterVerts.Add(v + Position);
                    waterUVs.AddRange(uvs3D);
                    for (int i = 0; i < 4; i++) waterColors.Add(color);
                    AddIndices(waterIndices, ref waterIndexCount);
                }
                else
                {
                    foreach (var v in faceData.vertices) solidVerts.Add(v + Position);
                    solidUVs.AddRange(uvs3D);
                    for (int i = 0; i < 4; i++) solidColors.Add(color);
                    AddIndices(solidIndices, ref solidIndexCount);
                }
            }
        }

        private bool IsOpaque(BlockType t)
        {
            return t != BlockType.AIR && t != BlockType.WATER && t != BlockType.LAVA &&
                   t != BlockType.LEAVES && t != BlockType.GLASS &&
                   t != BlockType.DEAD_BUSH && t != BlockType.FIRE;
        }

        private void AddIndices(List<uint> indices, ref uint count)
        {
            indices.Add(count + 0); indices.Add(count + 1); indices.Add(count + 2);
            indices.Add(count + 2); indices.Add(count + 3); indices.Add(count + 0);
            count += 4;
        }

        public void UploadBuffers()
        {
            if (solidVerts.Count > 0)
            {
                if (vaoSolid == null) vaoSolid = new VAO();
                vaoSolid.Bind();
                if (vboSolidPos != null) vboSolidPos.Delete(); vboSolidPos = new VBO(solidVerts); vaoSolid.LinkToVAO(0, 3, vboSolidPos);
                // VBO for UVs now takes Vector3
                if (vboSolidUV != null) vboSolidUV.Delete(); vboSolidUV = new VBO(solidUVs); vaoSolid.LinkToVAO(1, 3, vboSolidUV);
                if (vboSolidColor != null) vboSolidColor.Delete(); vboSolidColor = new VBO(solidColors); vaoSolid.LinkToVAO(2, 3, vboSolidColor);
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
                if (iboWater != null) iboWater.Delete(); iboWater = new IBO(waterIndices);
                vaoWater.Unbind();
            }
        }

        public static void BindChunkTexture(TextureArray array)
        {
            array.Bind();
        }

        public void RenderSolid(ShaderProgram program)
        {
            if (solidIndices.Count == 0 || vaoSolid == null) return;
            vaoSolid.Bind();
            iboSolid.Bind();
            GL.DrawElements(PrimitiveType.Triangles, solidIndices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderWater(ShaderProgram program)
        {
            if (waterIndices.Count == 0 || vaoWater == null) return;
            vaoWater.Bind();
            iboWater.Bind();
            GL.DrawElements(PrimitiveType.Triangles, waterIndices.Count, DrawElementsType.UnsignedInt, 0);
        }
    }
}