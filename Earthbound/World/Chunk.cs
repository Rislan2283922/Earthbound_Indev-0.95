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

                    float wx = gx, wz = gz;
                    WorldClass.WarpNoise.DomainWarp(ref wx, ref wz);
                    float noise = WorldClass.BaseNoise.GetNoise(wx, wz);

                    int h = (int)(40 + noise * 15);
                    if (h < 1) h = 1;
                    if (h >= HEIGHT) h = HEIGHT - 1;

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        if (y < h - 3) type = BlockType.STONE;
                        else if (y < h) type = BlockType.DIRT;
                        else if (y == h) type = BlockType.GRASS;
                        if (y == 0) type = BlockType.STONE;

                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                    }
                }
            }
        }

        // Принимаем мир, чтобы чекать глобальных соседей
        public void BuildMesh(WorldClass world)
        {
            chunkVerts.Clear(); chunkUVs.Clear(); chunkIndices.Clear(); indexCount = 0;

            for (int x = 0; x < SIZE; x++)
                for (int y = 0; y < HEIGHT; y++)
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;
                        Vector3 wPos = Position + new Vector3(x, y, z); // Глобальная позиция блока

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

            bool isSolid = false;

            // 1. Если сосед внутри этого же чанка — берем из массива (быстро)
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
            {
                if (chunkBlocks[nx, ny, nz].type != BlockType.AIR) isSolid = true;
            }
            // 2. Если сосед в другом чанке — спрашиваем у мира (честно)
            else
            {
                // Проверяем блок по глобальным координатам смещения
                Vector3 neighborPos = wPos + new Vector3(ox, oy, oz);
                if (world.GetBlock(neighborPos) != BlockType.AIR) isSolid = true;
            }

            // Рисуем грань, только если сосед ПУСТОЙ (AIR)
            if (!isSolid)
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