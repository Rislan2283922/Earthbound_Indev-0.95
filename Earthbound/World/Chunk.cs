using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class Chunk
    {
        public const int SIZE = 16;
        public const int HEIGHT = 128; // Reduced height for perf, 384 is overkill for simple demo

        public Vector2i coord;
        public Vector3 position; // World position

        // Mesh Data
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<uint> indices = new List<uint>();
        uint indexCount = 0;

        // OpenGL objects
        VAO vao;
        VBO vboPos, vboUV;
        IBO ibo;
        Texture texture; // Static texture ref would be better optimization, but per chunk is ok for now

        Block[,,] blocks;
        WorldClass worldRef;

        public Chunk(Vector2i coord, WorldClass world)
        {
            this.coord = coord;
            this.worldRef = world;
            this.position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            blocks = new Block[SIZE, HEIGHT, SIZE];
        }

        public void GenerateData()
        {
            // Heavy calculation - Done in loading step
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    // Global X/Z
                    float gx = position.X + x;
                    float gz = position.Z + z;

                    // Domain Warp logic
                    float wx = gx;
                    float wz = gz;
                    worldRef.warpNoise.DomainWarp(ref wx, ref wz);

                    // Combine Noises
                    float baseH = worldRef.baseNoise.GetNoise(wx, wz) * 20; // Base rolling
                    float hillH = worldRef.hillNoise.GetNoise(gx, gz) * 40; // Spikes/Hills

                    int terrainHeight = (int)(baseH + hillH + 40); // +40 sea level offset

                    // Clamp
                    if (terrainHeight < 1) terrainHeight = 1;
                    if (terrainHeight >= HEIGHT) terrainHeight = HEIGHT - 1;

                    for (int y = 0; y < HEIGHT; y++)
                    {
                        BlockType type = BlockType.AIR;
                        if (y == terrainHeight) type = BlockType.GRASS;
                        else if (y < terrainHeight && y > terrainHeight - 4) type = BlockType.DIRT;
                        else if (y <= terrainHeight - 4) type = BlockType.DIRT; // Can change to stone

                        blocks[x, y, z] = new Block(new Vector3(x, y, z), type);
                    }
                }
            }
        }

        public void BuildMesh()
        {
            vertices.Clear(); uvs.Clear(); indices.Clear(); indexCount = 0;

            for (int x = 0; x < SIZE; x++)
            {
                for (int y = 0; y < HEIGHT; y++)
                {
                    for (int z = 0; z < SIZE; z++)
                    {
                        if (blocks[x, y, z].type == BlockType.AIR) continue;

                        Vector3 blockPos = new Vector3(x, y, z);
                        Vector3 worldBlockPos = position + blockPos;

                        // OPTIMIZATION: Check neighbors (including cross-chunk)
                        CheckFace(x, y, z, worldBlockPos, Faces.FRONT, 0, 0, 1);
                        CheckFace(x, y, z, worldBlockPos, Faces.BACK, 0, 0, -1);
                        CheckFace(x, y, z, worldBlockPos, Faces.LEFT, -1, 0, 0);
                        CheckFace(x, y, z, worldBlockPos, Faces.RIGHT, 1, 0, 0);
                        CheckFace(x, y, z, worldBlockPos, Faces.TOP, 0, 1, 0);
                        CheckFace(x, y, z, worldBlockPos, Faces.BOTTOM, 0, -1, 0);
                    }
                }
            }
        }

        // FPS OPTIMIZATION: Only draw if neighbor is air
        void CheckFace(int x, int y, int z, Vector3 wPos, Faces face, int ox, int oy, int oz)
        {
            // 1. Check inside chunk bounds
            int nx = x + ox;
            int ny = y + oy;
            int nz = z + oz;

            bool draw = true;

            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
            {
                // Internal check
                if (blocks[nx, ny, nz].type != BlockType.AIR) draw = false;
            }
            else
            {
                // Border check (Global)
                BlockType neighbor = worldRef.GetBlock(wPos + new Vector3(ox, oy, oz));
                if (neighbor != BlockType.AIR) draw = false;
            }

            if (draw)
            {
                var fData = blocks[x, y, z].GetFace(face);
                // Offset vertices by Chunk Position
                foreach (var v in fData.vertices) vertices.Add(v + position);
                uvs.AddRange(fData.uv);

                indices.Add(0 + indexCount); indices.Add(1 + indexCount); indices.Add(2 + indexCount);
                indices.Add(2 + indexCount); indices.Add(3 + indexCount); indices.Add(0 + indexCount);
                indexCount += 4;
            }
        }

        public void UploadBuffers()
        {
            vao = new VAO(); vao.Bind();
            vboPos = new VBO(vertices); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 2, vboUV);
            ibo = new IBO(indices);
            texture = new Texture("atlas.png");
        }

        public BlockType GetBlockType(int x, int y, int z)
        {
            return blocks[x, y, z].type;
        }

        public void Render(ShaderProgram program)
        {
            if (indices.Count == 0) return;
            program.Bind();
            vao.Bind();
            ibo.Bind();
            texture.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indices.Count, DrawElementsType.UnsignedInt, 0);
        }

        public void Delete()
        {
            vao?.Delete(); vboPos?.Delete(); vboUV?.Delete(); ibo?.Delete(); texture?.Delete();
        }
    }
}