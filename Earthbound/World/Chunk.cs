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
        public bool IsLoaded = false;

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
                    // Global coordinates
                    float gx = Position.X + x;
                    float gz = Position.Z + z;

                    // 1. Apply Domain Warp
                    float wx = gx, wz = gz;
                    WorldClass.WarpNoise.DomainWarp(ref wx, ref wz);

                    // 2. Mix Noises
                    float baseH = WorldClass.BaseNoise.GetNoise(wx, wz); // -1 to 1
                    float mountH = WorldClass.MountainNoise.GetNoise(gx, gz); // Jagged

                    // Combine: (Base * 30) + (Mountains * 50) + Offset
                    float finalH = (baseH * 20) + (mountH * 40) + 50;
                    int yMax = (int)Math.Clamp(finalH, 5, HEIGHT - 1);

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        if (y <= yMax)
                        {
                            if (y == yMax) type = BlockType.GRASS;
                            else if (y > yMax - 4) type = BlockType.DIRT;
                            else type = BlockType.STONE;
                        }
                        // Simple Bedrock at bottom
                        if (y == 0) type = BlockType.STONE;

                        chunkBlocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                    }
                }
            }
            IsLoaded = true;
        }

        public void BuildMesh()
        {
            chunkVerts.Clear(); chunkUVs.Clear(); chunkIndices.Clear(); indexCount = 0;

            for (int x = 0; x < SIZE; x++)
            {
                for (int y = 0; y < HEIGHT; y++)
                {
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (chunkBlocks[x, y, z].type == BlockType.AIR) continue;

                        Vector3 wPos = Position + new Vector3(x, y, z);

                        CheckFace(x, y, z, wPos, Faces.FRONT, 0, 0, 1);
                        CheckFace(x, y, z, wPos, Faces.BACK, 0, 0, -1);
                        CheckFace(x, y, z, wPos, Faces.LEFT, -1, 0, 0);
                        CheckFace(x, y, z, wPos, Faces.RIGHT, 1, 0, 0);
                        CheckFace(x, y, z, wPos, Faces.TOP, 0, 1, 0);
                        CheckFace(x, y, z, wPos, Faces.BOTTOM, 0, -1, 0);
                    }
                }
            }
        }

        private void CheckFace(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz)
        {
            bool draw = true;
            int nx = x + ox; int ny = y + oy; int nz = z + oz;

            // Check neighbors
            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
            {
                if (chunkBlocks[nx, ny, nz].type != BlockType.AIR) draw = false;
            }
            else
            {
                // Check Global neighbor if at chunk edge
                if (WorldClass.GetGlobalBlock(wPos + new Vector3(ox, oy, oz)) != BlockType.AIR) draw = false;
            }

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);

                foreach (var v in faceData.vertices) chunkVerts.Add(v + Position);
                chunkUVs.AddRange(faceData.uv);

                // Add indices (0,1,2, 2,3,0)
                chunkIndices.Add(indexCount + 0);
                chunkIndices.Add(indexCount + 1);
                chunkIndices.Add(indexCount + 2);
                chunkIndices.Add(indexCount + 2);
                chunkIndices.Add(indexCount + 3);
                chunkIndices.Add(indexCount + 0);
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