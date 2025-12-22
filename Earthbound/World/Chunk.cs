using EarthBound.Graphics;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using System.Collections.Generic;
using System;

namespace EarthBound.World
{
    internal class Chunk
    {
        public byte[] Serialize()
        {
            byte[] data = new byte[SIZE * HEIGHT * SIZE];
            int i = 0;
            // Порядок: X -> Z -> Y
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    for (int y = 0; y < HEIGHT; y++)
                    {
                        data[i] = (byte)chunkBlocks[x, y, z].type;
                        i++;
                    }
                }
            }
            return data;
        }

        public void Deserialize(byte[] data)
        {
            int i = 0;
            // Порядок должен быть ТАКИМ ЖЕ: X -> Z -> Y
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = (BlockType)data[i];
                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                        i++;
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

        public void SetBlock(int x, int y, int z, BlockType type)
        {
            if (x >= 0 && x < SIZE && z >= 0 && z < SIZE && y >= 0 && y < HEIGHT)
            {
                chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
            }
        }

        public void GenerateBlocks(WorldClass world)
        {
            // 1. Ландшафт
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    float terrainHeight = world.TerrainNoise.GetNoise(gx, gz);
                    int h = (int)(50 + terrainHeight * 20);

                    float river = world.RiverNoise.GetNoise(gx, gz);
                    if (river > 0.6f) h -= 8;

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        if (y <= h)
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
                                else if (y < h - 3) type = BlockType.STONE;
                            }
                        }
                        else if (y <= SEA_LEVEL) type = BlockType.WATER;
                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                    }
                }
            }

            // 2. Деревья (Простая генерация)
            Random rnd = new Random(Coord.GetHashCode()); // Детерминированный рандом для чанка
            int treeCount = rnd.Next(2, 6); // 2-5 деревьев на чанк

            for (int t = 0; t < treeCount; t++)
            {
                int tx = rnd.Next(2, SIZE - 2); // Отступ от края, чтобы листва не обрезалась жестко
                int tz = rnd.Next(2, SIZE - 2);

                // Ищем высоту земли
                int groundY = -1;
                for (int y = HEIGHT - 1; y > 0; y--)
                {
                    BlockType bt = chunkBlocks[tx, y, tz].type;
                    if (bt == BlockType.GRASS)
                    {
                        groundY = y;
                        break;
                    }
                    if (bt == BlockType.WATER || bt == BlockType.SAND) break; // Не сажаем на воду/песок
                }

                if (groundY != -1)
                {
                    // Сажаем дерево
                    int treeH = rnd.Next(4, 6);

                    // Ствол
                    for (int i = 1; i <= treeH; i++)
                        SetBlock(tx, groundY + i, tz, BlockType.LOG);

                    // Листва
                    for (int ly = groundY + treeH - 2; ly <= groundY + treeH + 1; ly++)
                    {
                        for (int lx = tx - 2; lx <= tx + 2; lx++)
                        {
                            for (int lz = tz - 2; lz <= tz + 2; lz++)
                            {
                                if (lx == tx && lz == tz && ly < groundY + treeH) continue; // Не заменяем ствол

                                // Проверка границ чанка для листвы (обрежется, но для туториала сойдет)
                                if (lx >= 0 && lx < SIZE && lz >= 0 && lz < SIZE && ly < HEIGHT)
                                {
                                    if (chunkBlocks[lx, ly, lz].type == BlockType.AIR)
                                    {
                                        // Шанс убрать углы для округлости
                                        if (Math.Abs(lx - tx) == 2 && Math.Abs(lz - tz) == 2 && rnd.NextDouble() > 0.4) continue;
                                        if (ly == groundY + treeH + 1 && (Math.Abs(lx - tx) > 1 || Math.Abs(lz - tz) > 1)) continue;

                                        SetBlock(lx, ly, lz, BlockType.LEAVES);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        // Helper to check if a block is exposed to sky
        private float CalculateAO(int x, int y, int z, Faces face)
        {
            // Simple Voxel Light approximation:
            // If we are deep down, it's dark.
            // Ideally, we need a light map propagation, but for this snippet:

            // Check blocks above (up to a limit)
            int castDistance = 5;
            float light = 1.0f;


            return 1.0f;
        }
        public void BuildMesh(WorldClass world)
        {
            solidVerts.Clear(); solidUVs.Clear(); solidColors.Clear(); solidIndices.Clear();
            solidIndexCount = 0;

            waterVerts.Clear(); waterUVs.Clear(); waterColors.Clear(); waterIndices.Clear();
            waterIndexCount = 0;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;
                        Vector3 wPos = Position + new Vector3(x, y, z);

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

            BlockType neighbor;
            int nx = x + ox, ny = y + oy, nz = z + oz;

            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz));

            bool draw = false;

            if (current == BlockType.WATER)
            {
                if (neighbor == BlockType.WATER) draw = false;
                else if (neighbor == BlockType.AIR || neighbor == BlockType.LEAVES) draw = true;
                else draw = false;
            }
            else if (current == BlockType.LEAVES)
            {
                if (neighbor == BlockType.AIR || neighbor == BlockType.WATER) draw = true;
            }
            else
            {
                if (neighbor == BlockType.AIR || neighbor == BlockType.WATER || neighbor == BlockType.LEAVES) draw = true;
                else draw = false;
            }

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);
                Vector3 color = Vector3.One;

                if (current == BlockType.GRASS)
                {
                    if (face == Faces.TOP) color = new Vector3(0.35f, 0.85f, 0.25f);
                    else if (face == Faces.BOTTOM) color = new Vector3(0.5f, 0.5f, 0.5f);
                }
                else if (current == BlockType.LEAVES)
                {
                    color = new Vector3(0.2f, 0.6f, 0.1f);
                }

                // --- ADVANCED LIGHTING (SKY CHECK) ---
                // No simplifications. We check shadows properly.

                float lightLevel = 1.0f;

                // 1. Directional shading (Standard voxel look)
                if (face == Faces.BOTTOM) lightLevel *= 0.5f;
                else if (face == Faces.LEFT || face == Faces.RIGHT) lightLevel *= 0.8f;
                else if (face == Faces.FRONT || face == Faces.BACK) lightLevel *= 0.8f;

                // 2. Sky Access / Shadow Casting
                // We check the block directly above the FACE being drawn.
                // For a side face, the "neighbor" is the air block next to it. We check above THAT air.

                int checkX = nx;
                int checkY = ny;
                int checkZ = nz;

                // If looking UP, we check above the neighbor (which is already above)
                // If looking SIDE, we check above the empty space next to the block.

                // We raycast up to 8 blocks to find shade
                float shadowFactor = 1.0f;
                int maxCheckDist = 8;

                // Start checking from the block ABOVE the face
                for (int i = 1; i <= maxCheckDist; i++)
                {
                    int ly = checkY + i;
                    if (ly >= HEIGHT) break; // Sky reached

                    // Handle boundary checks for X/Z inside the chunk logic is tricky, 
                    // so we use world.GetBlock to be safe across chunk borders.
                    // This is heavier but accurate.

                    Vector3 checkPos = Position + new Vector3(checkX, ly, checkZ);
                    BlockType bAbove = world.GetBlock(checkPos);

                    if (bAbove != BlockType.AIR && bAbove != BlockType.WATER)
                    {
                        // Found a solid block above!
                        if (bAbove == BlockType.LEAVES) shadowFactor = 0.7f; // Leaves cast soft shadow
                        else shadowFactor = 0.2f; // Solid block casts hard shadow
                        break; // Stop checking, we found the roof
                    }
                }

                lightLevel *= shadowFactor;
                // -------------------------------------

                color *= lightLevel;

                if (current == BlockType.WATER)
                {
                    foreach (var v in faceData.vertices) waterVerts.Add(v + Position);
                    waterUVs.AddRange(faceData.uv);
                    for (int i = 0; i < 4; i++) waterColors.Add(color);

                    waterIndices.Add(waterIndexCount + 0); waterIndices.Add(waterIndexCount + 1); waterIndices.Add(waterIndexCount + 2);
                    waterIndices.Add(waterIndexCount + 2); waterIndices.Add(waterIndexCount + 3); waterIndices.Add(waterIndexCount + 0);
                    waterIndexCount += 4;
                }
                else
                {
                    foreach (var v in faceData.vertices) solidVerts.Add(v + Position);
                    solidUVs.AddRange(faceData.uv);
                    for (int i = 0; i < 4; i++) solidColors.Add(color);

                    solidIndices.Add(solidIndexCount + 0); solidIndices.Add(solidIndexCount + 1); solidIndices.Add(solidIndexCount + 2);
                    solidIndices.Add(solidIndexCount + 2); solidIndices.Add(solidIndexCount + 3); solidIndices.Add(solidIndexCount + 0);
                    solidIndexCount += 4;
                }
            }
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

        public void RenderSolid(ShaderProgram program)
        {
            if (solidIndices.Count == 0 || vaoSolid == null) return;
            program.Bind();
            vaoSolid.Bind();
            iboSolid.Bind();
            texture.Bind();
            GL.DrawElements(PrimitiveType.Triangles, solidIndices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderWater(ShaderProgram program)
        {
            if (waterIndices.Count == 0 || vaoWater == null) return;
            program.Bind();
            vaoWater.Bind();
            iboWater.Bind();
            texture.Bind();
            GL.DrawElements(PrimitiveType.Triangles, waterIndices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public BlockType GetBlockType(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return BlockType.AIR;
            return chunkBlocks[x, y, z].type;
        }
    }
}