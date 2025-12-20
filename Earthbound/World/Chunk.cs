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
        public const int SEA_LEVEL = 40;

        public Vector2i Coord;
        public Vector3 Position;

        // --- MESH DATA ---
        private List<Vector3> chunkVerts = new List<Vector3>();
        private List<Vector2> chunkUVs = new List<Vector2>();
        private List<Vector3> chunkColors = new List<Vector3>(); // <--- NEW: Colors
        private List<uint> chunkIndices = new List<uint>();
        private uint indexCount = 0;

        private VAO vao;
        private VBO vboPos, vboUV, vboColor; // <--- NEW: vboColor
        private IBO ibo;
        private static Texture texture;
        private Block[,,] chunkBlocks;

        public Chunk(Vector2i coord)
        {
            this.Coord = coord;
            this.Position = new Vector3(coord.X * SIZE, 0, coord.Y * SIZE);
            chunkBlocks = new Block[SIZE, HEIGHT, SIZE];
        }

        // ... GenerateBlocks ОСТАВЛЯЕМ БЕЗ ИЗМЕНЕНИЙ (как в прошлом ответе) ...
        // (Скопируй GenerateBlocks из предыдущего ответа, если надо, но он не менялся)
        public void GenerateBlocks()
        {
            // COPY THE GENERATE BLOCKS CODE FROM PREVIOUS ANSWER
            // Just to save space here. Logic: Sand under water, Grass on top.
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    float gx = Position.X + x;
                    float gz = Position.Z + z;
                    float terrainHeight = WorldClass.TerrainNoise.GetNoise(gx, gz);
                    int h = (int)(50 + terrainHeight * 20);
                    float river = WorldClass.RiverNoise.GetNoise(gx, gz);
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
        }

        public void BuildMesh(WorldClass world)
        {
            // Clear all lists
            chunkVerts.Clear();
            chunkUVs.Clear();
            chunkColors.Clear(); // <--- Clear Colors
            chunkIndices.Clear();
            indexCount = 0;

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

            // Neighbor Check Logic
            BlockType neighbor;
            int nx = x + ox, ny = y + oy, nz = z + oz;

            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz)); // Global check

            bool draw = false;

            // Rendering Rules
            if (neighbor == BlockType.AIR) draw = true;
            else if (current == BlockType.WATER)
            {
                // Water only draws against non-water (e.g. Air or Glass)
                if (neighbor != BlockType.WATER) draw = false; // Fix: neighbor IS solid, so don't draw
                if (neighbor == BlockType.AIR) draw = true; // Redundant but safe
            }
            else if (current != BlockType.WATER && neighbor == BlockType.WATER) draw = true; // See seabed

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);

                // Add Vertices & UVs
                foreach (var v in faceData.vertices) chunkVerts.Add(v + Position);
                chunkUVs.AddRange(faceData.uv);

                // --- COLOR LOGIC (THE FIX) ---
                Vector3 color = Vector3.One; // Default White

                if (current == BlockType.GRASS)
                {
                    // Tint TOP face of grass Green. 
                    // Usually side textures also have gray overlay, so let's tint everything EXCEPT Bottom
                    if (face == Faces.TOP)
                        color = new Vector3(0.35f, 0.85f, 0.25f); // Nice Green
                    else if (face == Faces.BOTTOM)
                        color = new Vector3(1f, 1f, 1f); // Dirt bottom (no tint)
                    else
                        color = Vector3.One; // Sides are usually pre-colored in atlas, or tint lightly
                }

                // Add color for EACH vertex of the face (4 vertices)
                for (int i = 0; i < 4; i++) chunkColors.Add(color);
                // -----------------------------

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

            // 0: Position
            if (vboPos != null) vboPos.Delete();
            vboPos = new VBO(chunkVerts); vao.LinkToVAO(0, 3, vboPos);

            // 1: UV
            if (vboUV != null) vboUV.Delete();
            vboUV = new VBO(chunkUVs); vao.LinkToVAO(1, 2, vboUV);

            // 2: Color (NEW)
            if (vboColor != null) vboColor.Delete();
            vboColor = new VBO(chunkColors); vao.LinkToVAO(2, 3, vboColor); // Layout 2

            if (ibo != null) ibo.Delete();
            ibo = new IBO(chunkIndices);

            if (texture == null) texture = new Texture("atlas.png");
            vao.Unbind();
        }

        // ... (Render and GetBlockType unchanged) ...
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