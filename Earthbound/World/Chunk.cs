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

        // Уровень воды
        public const int WATER_LEVEL = 37;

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

                    // 1. Шум ландшафта (высота)
                    float wx = gx, wz = gz;
                    WorldClass.WarpNoise.DomainWarp(ref wx, ref wz);
                    float noise = WorldClass.BaseNoise.GetNoise(wx, wz);

                    int h = (int)(40 + noise * 15); // Высота земли (примерно от 25 до 55)
                    if (h < 1) h = 1;
                    if (h >= HEIGHT) h = HEIGHT - 1;

                    // 2. Шум биома (Температура/Влажность)
                    // Используем очень низкую частоту (* 0.5f), чтобы биомы были большими
                    // Добавляем смещение (+500), чтобы не совпадало с рельефом
                    float biomeNoise = WorldClass.BaseNoise.GetNoise(gx * 0.5f + 500, gz * 0.5f + 500);

                    bool isDesert = biomeNoise > 0.2f; // Если шум > 0.2, это пустыня

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;

                        // --- ГЕНЕРАЦИЯ ЗЕМЛИ ---
                        if (y <= h)
                        {
                            if (isDesert)
                            {
                                // В пустыне только песок и камень
                                if (y < h - 3) type = BlockType.STONE;
                                else type = BlockType.SAND;
                            }
                            else
                            {
                                // Обычный биом
                                if (y < h - 3) type = BlockType.STONE;
                                else if (y < h) type = BlockType.DIRT;
                                else if (y == h)
                                {
                                    // ПЛЯЖ: Если мы близко к воде, ставим песок вместо травы
                                    if (y <= WATER_LEVEL + 2) type = BlockType.SAND;
                                    else type = BlockType.GRASS;
                                }
                            }

                            // Самый низ всегда камень (бедрок)
                            if (y == 0) type = BlockType.STONE;
                        }
                        // --- ГЕНЕРАЦИЯ ВОДЫ ---
                        // Если текущая высота (y) выше земли (h), но ниже уровня воды
                        else if (y > h && y <= WATER_LEVEL)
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

                        CheckFace(x, y, z, wPos, Faces.FRONT, 0, 0, 1, world);
                        CheckFace(x, y, z, wPos, Faces.BACK, 0, 0, -1, world);
                        CheckFace(x, y, z, wPos, Faces.LEFT, -1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.RIGHT, 1, 0, 0, world);
                        CheckFace(x, y, z, wPos, Faces.TOP, 0, 1, 0, world);
                        CheckFace(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0, world);
                    }
        }

        // Хелпер: является ли блок визуально прозрачным (Вода, Воздух, Стекло)
        private bool IsTransparent(BlockType type)
        {
            return type == BlockType.AIR || type == BlockType.WATER;
        }

        private void CheckFace(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz, WorldClass world)
        {
            int nx = x + ox;
            int ny = y + oy;
            int nz = z + oz;

            BlockType neighborType = BlockType.AIR;

            // Определяем тип соседа
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
            {
                neighborType = chunkBlocks[nx, ny, nz].type;
            }
            else
            {
                neighborType = world.GetBlock(wPos + new Vector3(ox, oy, oz));
            }

            BlockType currentType = chunkBlocks[x, y, z].type;

            // ЛОГИКА ОТРИСОВКИ ГРАНЕЙ (Culling)
            bool shouldDraw = false;

            // 1. Если сосед - Воздух, рисуем всегда.
            if (neighborType == BlockType.AIR)
            {
                shouldDraw = true;
            }
            // 2. Если сосед - Вода
            else if (neighborType == BlockType.WATER)
            {
                // Если мы сами НЕ вода (например, песок на дне), то рисуем грань,
                // чтобы видеть дно сквозь воду.
                if (currentType != BlockType.WATER)
                {
                    shouldDraw = true;
                }
                // Если мы тоже вода - не рисуем (стык воды с водой).
            }
            // 3. Если сосед твердый (Земля), а мы Вода - не рисуем (вода внутри земли не нужна).

            if (shouldDraw)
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