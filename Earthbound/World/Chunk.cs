using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class Chunk
    {
        public const int SIZE = 16;
        public const int HEIGHT = 128;

        // Базовый уровень воды для рек
        public const int SEA_LEVEL = 40;

        public Vector2i Coord;
        public Vector3 Position;

        private List<Vector3> chunkVerts = new List<Vector3>();
        private List<Vector2> chunkUVs = new List<Vector2>();
        private List<uint> chunkIndices = new List<uint>();
        private uint indexCount = 0;

        private VAO vao;
        private VBO vboPos, vboUV;
        private IBO ibo;
        private static Texture texture;
        private Block[,,] chunkBlocks;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            chunkBlocks = new Block[SIZE, HEIGHT, SIZE];
        }

        public void GenerateBlocks()
        {
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    // 1. Основной ландшафт
                    float terrainHeight = WorldClass.TerrainNoise.GetNoise(gx, gz); // -1 to 1
                    int h = (int)(50 + terrainHeight * 20);

                    // 2. Реки (Ridged Noise дает значения близкие к 1 на "хребтах". Инвертируем или берем порог)
                    float riverVal = WorldClass.RiverNoise.GetNoise(gx, gz);
                    // Если riverVal > 0.6, копаем русло
                    bool isRiver = riverVal > 0.6f;

                    // Если это река, опускаем высоту земли
                    if (isRiver) h -= 8;

                    // 3. Биомы (0..1)
                    float biome = WorldClass.BiomeNoise.GetNoise(gx, gz);
                    bool isDesert = biome > 0.4f;

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;

                        // -- Земля --
                        if (y <= h)
                        {
                            if (y == 0) type = BlockType.STONE; // Бедрок
                            else
                            {
                                if (isDesert)
                                {
                                    type = BlockType.SAND; // Вся пустыня из песка
                                    if (y < h - 4) type = BlockType.STONE;
                                }
                                else
                                {
                                    // Обычный биом
                                    type = BlockType.DIRT;
                                    if (y == h) type = BlockType.GRASS;
                                    if (y < h - 3) type = BlockType.STONE;

                                    // Пляж: Если рядом вода (высота близка к уровню моря) и мы не высоко
                                    if (y >= SEA_LEVEL - 2 && y <= SEA_LEVEL + 2 && h <= SEA_LEVEL + 2)
                                    {
                                        type = BlockType.SAND;
                                    }
                                }
                            }
                        }
                        // -- Вода --
                        // Заполняем водой все пустоты ниже уровня моря
                        else if (y <= SEA_LEVEL)
                        {
                            type = BlockType.WATER;
                        }

                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                    }
                }
            }
        }

        public void BuildMesh(WorldClass world)
        {
            chunkVerts.Clear(); chunkUVs.Clear(); chunkIndices.Clear(); indexCount = 0;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;
                        Vector3 wPos = Position + new Vector3(x, y, z);

                        // Передаем wPos для проверки глобальных соседей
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
            int nx = x + ox;
            int ny = y + oy;
            int nz = z + oz;

            BlockType neighbor = BlockType.AIR;
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz));

            BlockType current = chunkBlocks[x, y, z].type;

            bool draw = false;

            // 1. Сосед - воздух -> рисуем
            if (neighbor == BlockType.AIR) draw = true;

            // 2. Мы НЕ вода, а сосед вода -> рисуем (дно видно сквозь воду)
            else if (current != BlockType.WATER && neighbor == BlockType.WATER) draw = true;

            // 3. Мы вода, а сосед тоже вода -> НЕ рисуем (оптимизация)
            // 4. Мы вода, а сосед твердый блок -> НЕ рисуем

            // Листья/Стекло - исключения (пока их нет, не паримся)

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);
                foreach (var v in faceData.vertices) chunkVerts.Add(v + Position);
                chunkUVs.AddRange(faceData.uv);

                chunkIndices.Add(indexCount + 0); chunkIndices.Add(indexCount + 1); chunkIndices.Add(indexCount + 2);
                chunkIndices.Add(indexCount + 2); chunkIndices.Add(indexCount + 3); chunkIndices.Add(indexCount + 0);
                indexCount += 4;
            }
        }

        public void UploadBuffers()
        {
            if (chunkVerts.Count == 0) return;
            if (vao == null) vao = new VAO();

            vao.Bind();
            if (vboPos != null) vboPos.Delete();
            vboPos = new VBO(chunkVerts); vao.LinkToVAO(0, 3, vboPos);

            if (vboUV != null) vboUV.Delete();
            vboUV = new VBO(chunkUVs); vao.LinkToVAO(1, 2, vboUV);

            if (ibo != null) ibo.Delete();
            ibo = new IBO(chunkIndices);

            if (texture == null) texture = new Texture("atlas.png");
            vao.Unbind();
        }

        public BlockType GetBlockType(int x, int y, int z)
        {
            if (x < 0 || x >= SIZE || z < 0 || z >= SIZE || y < 0 || y >= HEIGHT) return BlockType.AIR;
            return chunkBlocks[x, y, z].type;
        }

        public void Render(ShaderProgram program)
        {
            if (chunkIndices.Count == 0 || vao == null) return;
            program.Bind();
            vao.Bind();
            ibo.Bind();
            texture.Bind();
            GL.DrawElements(PrimitiveType.Triangles, chunkIndices.Count, DrawElementsType.UnsignedInt, 0);
        }
    }
}