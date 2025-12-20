using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class Chunk
    {
        // === СЕРИАЛИЗАЦИЯ (СОХРАНЕНИЕ) ===
        public byte[] Serialize()
        {
            // Простой формат: [ID блока (1 байт)] * (16*128*16)
            // В будущем можно добавить RLE сжатие
            byte[] data = new byte[SIZE * HEIGHT * SIZE];
            int i = 0;
            for (int x = 0; x < SIZE; x++)
            {
                for (int z = 0; z < SIZE; z++)
                {
                    for (int y = 0; y < HEIGHT; y++)
                    {
                        // Приводим Enum к байту. Убедись, что BlockType < 255
                        data[i] = (byte)chunkBlocks[x, y, z].type;
                        i++;
                    }
                }
            }
            return data;
        }

        // === ДЕСЕРИАЛИЗАЦИЯ (ЗАГРУЗКА) ===
        public void Deserialize(byte[] data)
        {
            int i = 0;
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

        // --- MESH DATA (SOLID) ---
        private List<Vector3> solidVerts = new List<Vector3>();
        private List<Vector2> solidUVs = new List<Vector2>();
        private List<Vector3> solidColors = new List<Vector3>();
        private List<uint> solidIndices = new List<uint>();
        private uint solidIndexCount = 0;

        // --- MESH DATA (WATER) ---
        private List<Vector3> waterVerts = new List<Vector3>();
        private List<Vector2> waterUVs = new List<Vector2>();
        private List<Vector3> waterColors = new List<Vector3>();
        private List<uint> waterIndices = new List<uint>();
        private uint waterIndexCount = 0;

        // --- OPENGL OBJECTS ---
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

        public void GenerateBlocks()
        {
            // (ТВОЙ КОД ГЕНЕРАЦИИ ОСТАЕТСЯ БЕЗ ИЗМЕНЕНИЙ)
            // Скопируй сюда генерацию из прошлого файла, она отличная.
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
            // Clear SOLID lists
            solidVerts.Clear(); solidUVs.Clear(); solidColors.Clear(); solidIndices.Clear();
            solidIndexCount = 0;

            // Clear WATER lists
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

            // Get Neighbor
            BlockType neighbor;
            int nx = x + ox, ny = y + oy, nz = z + oz;

            if (nx >= 0 && nx < SIZE && nz >= 0 && nz < SIZE && ny >= 0 && ny < HEIGHT)
                neighbor = chunkBlocks[nx, ny, nz].type;
            else
                neighbor = world.GetBlock(wPos + new Vector3(ox, oy, oz));

            bool draw = false;

            // --- LOGIC FIX (Убираем полоски) ---
            if (current == BlockType.WATER)
            {
                // Если сосед вода - НЕ рисуем. Если воздух или что-то другое - рисуем.
                if (neighbor == BlockType.WATER) draw = false;
                else if (neighbor == BlockType.AIR) draw = true;
                // Если сосед твердый блок (земля) - не рисуем грань воды, её не видно
                else draw = false;
            }
            else // Твердый блок
            {
                // Если сосед воздух или ВОДА - рисуем (дно видно сквозь воду)
                if (neighbor == BlockType.AIR || neighbor == BlockType.WATER) draw = true;
                else draw = false;
            }

            if (draw)
            {
                FaceData faceData = chunkBlocks[x, y, z].GetFace(face);

                // Color Logic
                Vector3 color = Vector3.One;
                if (current == BlockType.GRASS)
                {
                    if (face == Faces.TOP) color = new Vector3(0.35f, 0.85f, 0.25f);
                    else if (face == Faces.BOTTOM) color = new Vector3(1f, 1f, 1f);
                }

                // Decide which list to add to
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
            // --- SOLID UPLOAD ---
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

            // --- WATER UPLOAD ---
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