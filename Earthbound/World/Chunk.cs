using EarthBound.Graphics;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using System.Collections.Generic;
using System;
using System.IO;
using System.IO.Compression;
namespace EarthBound.World
{
    internal class Chunk
    {
        // --- COMPRESSION UPDATE ---
        public byte[] Serialize()
        {
            // 1. Create raw byte array (Old way)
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

            // 2. Compress using GZip
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream dstream = new GZipStream(output, CompressionLevel.Optimal))
                {
                    dstream.Write(rawData, 0, rawData.Length);
                }
                return output.ToArray();
            }
        }

        public void Deserialize(byte[] data)
        {
            // 1. Try to Decompress (New Format)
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
                // 2. If decompression fails, it's an Old Save (Raw Bytes)
                // Load it directly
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
                        // Safety check in case array size changed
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
        private List<Vector2> solidUVs = new List<Vector2>();
        private List<Vector3> solidColors = new List<Vector3>();
        private List<uint> solidIndices = new List<uint>();
        private uint solidIndexCount = 0;

        private List<Vector3> waterVerts = new List<Vector3>();
        private List<Vector2> waterUVs = new List<Vector2>();
        private List<Vector3> waterColors = new List<Vector3>();
        private List<uint> waterIndices = new List<uint>();
        private uint waterIndexCount = 0;

        private VAO vaoSolid, vaoWater;
        private VBO vboSolidPos, vboSolidUV, vboSolidColor;
        private VBO vboWaterPos, vboWaterUV, vboWaterColor;
        private IBO iboSolid, iboWater;

        private static Texture texture;
        private Block[,,] chunkBlocks;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            chunkBlocks = new Block[SIZE, HEIGHT, SIZE];
        }

        // Updated SetBlock to accept Data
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

        // --- NEW GENERATION LOGIC ---
        public void GenerateBlocks(WorldClass world)
        {
            Random rnd = new Random(Coord.GetHashCode());

            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    // 1. Terrain Height (Base + Hills)
                    float baseHeight = world.TerrainNoise.GetNoise(gx, gz);
                    float hills = world.BiomeNoise.GetNoise(gx * 2f, gz * 2f);

                    int h = (int)(45 + (baseHeight * 20) + (hills > 0.5f ? hills * 30 : 0));

                    // 2. Mountain Lakes Logic
                    float lakeNoise = world.RiverNoise.GetNoise(gx * 1.5f, gz * 1.5f);
                    bool isLake = (h > 55 && lakeNoise > 0.75f);

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        byte data = 0;

                        if (isLake && y <= h && y > h - 4)
                        {
                            // Lake basin high in the mountains
                            if (y == h) type = BlockType.AIR;
                            else type = BlockType.WATER;

                            data = 8; // Full water source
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
                            type = BlockType.WATER;
                            data = 8; // Full water source
                        }

                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type, data);
                    }
                }
            }

            // 3. Better Trees
            int treeCount = rnd.Next(1, 4); // Fewer but higher quality trees
            for (int t = 0; t < treeCount; t++)
            {
                int tx = rnd.Next(3, SIZE - 3);
                int tz = rnd.Next(3, SIZE - 3);

                int groundY = -1;
                for (int y = HEIGHT - 1; y > 0; y--)
                {
                    BlockType bt = chunkBlocks[tx, y, tz].type;
                    if (bt == BlockType.GRASS)
                    {
                        groundY = y;
                        break;
                    }
                    if (bt == BlockType.WATER || bt == BlockType.SAND) break;
                }

                if (groundY != -1)
                {
                    GenerateTree(tx, groundY + 1, tz, rnd);
                }
            }
        }

        private void GenerateTree(int x, int y, int z, Random rnd)
        {
            int height = rnd.Next(5, 8);

            // Trunk
            for (int i = 0; i < height; i++)
                SetBlock(x, y + i, z, BlockType.LOG);

            // Leaves (Sphere-like)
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

            // Animation frame for fire (changes every rebuild based on time)
            int fireFrame = (int)(DateTime.Now.TimeOfDay.TotalSeconds / 0.5) % 3;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;
                        Vector3 wPos = Position + new Vector3(x, y, z);
                        BlockType current = chunkBlocks[x, y, z].type;

                        // --- FIRE MESH GENERATION (Hashtag / 6 Plates) ---
                        if (current == BlockType.FIRE)
                        {
                            // 3 textures animation offset
                            List<Vector2> uv = TextureData.GetUVs(3 + fireFrame, 10);
                            Vector3 tint = Vector3.One;

                            // Offset to center
                            float o = 0.5f; // Center of block
                            float s = 0.3f; // Spacing from center
                            float h = 0.5f; // Half height

                            // We need 6 plates. 
                            // 3 facing Forward/Back (Z-axis normal logic) -> Plates along X
                            // 3 facing Left/Right (X-axis normal logic) -> Plates along Z

                            // To make them "look forward and right", we rotate them.
                            // Plate 1, 2, 3 (Parallel to X axis) at different Z offsets
                            // Plate 4, 5, 6 (Parallel to Z axis) at different X offsets

                            // Helper for adding a double-sided quad
                            void AddFirePlate(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4)
                            {
                                solidVerts.Add(wPos + p1); solidVerts.Add(wPos + p2); solidVerts.Add(wPos + p3); solidVerts.Add(wPos + p4);
                                solidUVs.AddRange(uv); for (int i = 0; i < 4; i++) solidColors.Add(tint);
                                AddIndices(solidIndices, ref solidIndexCount);

                                // Backside
                                solidVerts.Add(wPos + p4); solidVerts.Add(wPos + p3); solidVerts.Add(wPos + p2); solidVerts.Add(wPos + p1);
                                solidUVs.AddRange(uv); for (int i = 0; i < 4; i++) solidColors.Add(tint);
                                AddIndices(solidIndices, ref solidIndexCount);
                            }

                            // 3 Plates along Z (Offset X)
                            // Center
                            AddFirePlate(new Vector3(0, -h, -h), new Vector3(0, -h, h), new Vector3(0, h, h), new Vector3(0, h, -h));
                            // Left (-s)
                            AddFirePlate(new Vector3(-s, -h, -h), new Vector3(-s, -h, h), new Vector3(-s, h, h), new Vector3(-s, h, -h));
                            // Right (+s)
                            AddFirePlate(new Vector3(s, -h, -h), new Vector3(s, -h, h), new Vector3(s, h, h), new Vector3(s, h, -h));

                            // 3 Plates along X (Offset Z)
                            // Center
                            AddFirePlate(new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0));
                            // Front (-s)
                            AddFirePlate(new Vector3(-h, -h, -s), new Vector3(h, -h, -s), new Vector3(h, h, -s), new Vector3(-h, h, -s));
                            // Back (+s)
                            AddFirePlate(new Vector3(-h, -h, s), new Vector3(h, -h, s), new Vector3(h, h, s), new Vector3(-h, h, s));

                            continue; // Skip standard cube generation
                        }
                        // --------------------------------------------------

                        CheckFace(x, y, z, wPos, Faces.FRONT, 0, 0, 1, world);
                        CheckFace(x, y, z, wPos, Faces.BACK, 0, 0, -1, world);
                        CheckFace(x, y, z, wPos, Faces.LEFT, -1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.RIGHT, 1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.TOP, 0, 1, 0, world);
                        CheckFace(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0, world);
                    }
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

            // --- ЛОГИКА ВИДИМОСТИ ЖИДКОСТЕЙ ---
            if (current == BlockType.WATER || current == BlockType.LAVA)
            {
                if (neighbor == BlockType.AIR || neighbor == BlockType.LEAVES || neighbor == BlockType.GLASS || neighbor == BlockType.DEAD_BUSH)
                {
                    draw = true;
                }
                else if (neighbor == current) // Если сосед та же жидкость
                {
                    if (face == Faces.TOP) draw = false;
                    else if (neighborData < currentData) draw = true;
                    else draw = false;
                }
                else if (neighbor == BlockType.WATER || neighbor == BlockType.LAVA)
                {
                    draw = true; // Видим границу между водой и лавой
                }
                else
                {
                    draw = false; // Твердый блок
                }
            }
            // --- ЛОГИКА ПРОЗРАЧНЫХ БЛОКОВ (Листва, Стекло, Кусты) ---
            else if (!IsOpaque(current))
            {
                // Если сосед прозрачный - рисуем (упрощенно)
                // Или если сосед воздух/жидкость
                if (!IsOpaque(neighbor)) draw = true;
            }
            // --- ТВЕРДЫЕ БЛОКИ ---
            else
            {
                if (!IsOpaque(neighbor)) draw = true;
                else draw = false;
            }

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);
                Vector3 color = Vector3.One;

                // --- ЦВЕТА БИОМОВ ---
                if (current == BlockType.GRASS)
                {
                    // ВАЖНО: Красим верх И бока в зеленый
                    if (face == Faces.TOP) color = new Vector3(0.35f, 0.85f, 0.25f);
                    else if (face == Faces.BOTTOM) color = new Vector3(0.5f, 0.5f, 0.5f); // Низ - земля
                    else color = new Vector3(0.45f, 0.85f, 0.35f); // <--- БОКА ТЕПЕРЬ ТОЖЕ ЗЕЛЕНЫЕ (чуть светлее верха)
                }
                else if (current == BlockType.LEAVES)
                {
                    color = new Vector3(0.2f, 0.6f, 0.1f);
                }
                else if (current == BlockType.WATER)
                {
                    color = new Vector3(0.8f, 0.9f, 1.0f);
                }

                // --- ЗАТЕНЕНИЕ (LIGHTING) ---
                // Лава СВЕТИТСЯ, поэтому для неё lightLevel всегда 1.0
                if (current != BlockType.LAVA)
                {
                    float lightLevel = 1.0f;
                    if (face == Faces.BOTTOM) lightLevel = 0.5f;
                    else if (face != Faces.TOP) lightLevel = 0.8f;

                    if (y < HEIGHT - 1)
                    {
                        BlockType above = GetBlockType(x, y + 1, z);
                        if (above != BlockType.AIR && above != BlockType.WATER && above != BlockType.LAVA && above != BlockType.GLASS && above != BlockType.LEAVES)
                            lightLevel *= 0.6f;
                    }
                    color *= lightLevel;
                }
                // ---------------------------

                if (current == BlockType.WATER)
                {
                    foreach (var v in faceData.vertices) waterVerts.Add(v + Position);
                    waterUVs.AddRange(faceData.uv);
                    for (int i = 0; i < 4; i++) waterColors.Add(color);
                    AddIndices(waterIndices, ref waterIndexCount);
                }
                else
                {
                    foreach (var v in faceData.vertices) solidVerts.Add(v + Position);
                    solidUVs.AddRange(faceData.uv);
                    for (int i = 0; i < 4; i++) solidColors.Add(color);
                    AddIndices(solidIndices, ref solidIndexCount);
                }
            }
        }

        private bool IsOpaque(BlockType t)
        {
            // Убрали && t != BlockType.SAPLING, так как саженца пока нет
            return t != BlockType.AIR && t != BlockType.WATER && t != BlockType.LAVA &&
                   t != BlockType.LEAVES && t != BlockType.GLASS &&
                   t != BlockType.DEAD_BUSH;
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
                if (vboSolidUV != null) vboSolidUV.Delete(); vboSolidUV = new VBO(solidUVs); vaoSolid.LinkToVAO(1, 2, vboSolidUV);
                if (vboSolidColor != null) vboSolidColor.Delete(); vboSolidColor = new VBO(solidColors); vaoSolid.LinkToVAO(2, 3, vboSolidColor);
                if (iboSolid != null) iboSolid.Delete(); iboSolid = new IBO(solidIndices);
                vaoSolid.Unbind();
            }

            if (waterVerts.Count > 0)
            {
                if (vaoWater == null) vaoWater = new VAO();
                vaoWater.Bind();
                if (vboWaterPos != null) vboWaterPos.Delete(); vboWaterPos = new VBO(waterVerts); vaoWater.LinkToVAO(0, 3, vboWaterPos);
                if (vboWaterUV != null) vboWaterUV.Delete(); vboWaterUV = new VBO(waterUVs); vaoWater.LinkToVAO(1, 2, vboWaterUV);
                if (vboWaterColor != null) vboWaterColor.Delete(); vboWaterColor = new VBO(waterColors); vaoWater.LinkToVAO(2, 3, vboWaterColor);
                if (iboWater != null) iboWater.Delete(); iboWater = new IBO(waterIndices);
                vaoWater.Unbind();
            }

            if (texture == null) texture = new Texture("atlas.png");
        }

        // Expose texture binding so WorldClass can do it ONCE
        public static void BindChunkTexture()
        {
            if (texture == null) texture = new Texture("atlas.png");
            texture.Bind();
        }

        // REMOVED texture.Bind() from here to reduce draw calls overhead
        public void RenderSolid(ShaderProgram program)
        {
            if (solidIndices.Count == 0 || vaoSolid == null) return;
            // Texture is already bound by WorldClass

            // Note: Program and VAO binding still needed per chunk
            // but removing Texture bind saves a lot of state changes.
            // program.Bind() is redundant if WorldClass already bound it, 
            // but we keep it safe or move it out too. 
            // Better optimization: assume program is bound.

            vaoSolid.Bind();
            iboSolid.Bind();
            GL.DrawElements(PrimitiveType.Triangles, solidIndices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderWater(ShaderProgram program)
        {
            if (waterIndices.Count == 0 || vaoWater == null) return;
            // Texture is already bound by WorldClass

            vaoWater.Bind();
            iboWater.Bind();
            GL.DrawElements(PrimitiveType.Triangles, waterIndices.Count, DrawElementsType.UnsignedInt, 0);
        }
    }
}