using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using OpenTK.Mathematics;
using EarthBound.World;
using OpenTK.Graphics.OpenGL4; 
namespace EarthBound.Graphics
{
    // CHANGED: Made class 'internal' to match ShaderProgram visibility
    internal static class ItemMeshGenerator
    {
        private static Dictionary<BlockType, VAO> meshCache = new Dictionary<BlockType, VAO>();
        private static Dictionary<BlockType, int> indexCountCache = new Dictionary<BlockType, int>();
        private static Bitmap atlasBitmap;

        public static void Init()
        {
            try
            {
                // Attempt to load atlas from different possible paths
                string path = "assets/atlas.png";
                if (!File.Exists(path)) path = "atlas.png"; // Fallback

                if (File.Exists(path))
                {
                    atlasBitmap = new Bitmap(path);
                }
                else
                {
                    Console.WriteLine("[ITEM MESH ERROR] Atlas file not found!");
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"[ITEM MESH ERROR] Could not load atlas for item generation: {e.Message}");
            }
        }

        public static void RenderItem(BlockType type, ShaderProgram shader, Matrix4 modelMatrix)
        {
            if (!meshCache.ContainsKey(type))
            {
                BuildMesh(type);
            }

            if (meshCache.ContainsKey(type))
            {
                GL.UniformMatrix4(OpenTK.Graphics.OpenGL4.GL.GetUniformLocation(shader.ID, "model"), true, ref modelMatrix);
                VAO vao = meshCache[type];
                int count = indexCountCache[type];

                if (vao != null && count > 0)
                {
                    vao.Bind();
                    OpenTK.Graphics.OpenGL4.GL.DrawElements(OpenTK.Graphics.OpenGL4.PrimitiveType.Triangles, count, OpenTK.Graphics.OpenGL4.DrawElementsType.UnsignedInt, 0);
                    vao.Unbind();
                }
            }
        }

        private static void BuildMesh(BlockType type)
        {
            if (atlasBitmap == null) return;

            // Check if this BlockType has defined UVs
            if (!TextureData.blockTypeUVCoord.ContainsKey(type)) return;

            // Get Texture Coordinates from TextureData to locate the 16x16 sprite in Atlas
            var uvs = TextureData.blockTypeUVCoord[type][Faces.FRONT];

            // Calculate center of UV to find the correct sprite slot
            float midX = (uvs[0].X + uvs[2].X) / 2.0f;
            float midY = (uvs[0].Y + uvs[2].Y) / 2.0f;

            // Map 0..1 UV to 0..15 grid
            int spriteX = (int)Math.Floor(midX * 16); // Column
            int spriteY = (int)Math.Floor(midY * 16); // Row

            // Calculate pixel start in 256x256 Atlas
            int startX = spriteX * 16;
            // TextureData UVs follow OpenGL (Y up), Bitmap follows Window (Y down) logic usually inverted
            // Based on TextureData logic: GetUVs(x, yFromTop) -> y = 15 - yFromTop.
            // So if UV points to Y=15 (OpenGL), that is Row 0 (Top) in Bitmap.
            // Formula: BitmapY = (15 - OpenGL_Y_Index) * 16
            int startY = (15 - spriteY) * 16;

            bool[,] pixels = new bool[16, 16];

            // Read pixels (Is Opaque?) from Bitmap
            for (int x = 0; x < 16; x++)
            {
                for (int y = 0; y < 16; y++)
                {
                    // Safety check for bounds
                    int bx = startX + x;
                    int by = startY + (15 - y); // Read inverted Y relative to sprite to match UV direction

                    if (bx < 0 || bx >= atlasBitmap.Width || by < 0 || by >= atlasBitmap.Height) continue;

                    Color c = atlasBitmap.GetPixel(bx, by);
                    pixels[x, y] = c.A > 0;
                }
            }

            // Generate Mesh
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvCoords = new List<Vector2>();
            List<Vector3> colors = new List<Vector3>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            float pixelSize = 1.0f / 16.0f;
            float thickness = 1.0f / 16.0f; // Thickness of the item

            for (int x = 0; x < 16; x++)
            {
                for (int y = 0; y < 16; y++)
                {
                    if (!pixels[x, y]) continue;

                    // Centered coordinates (-0.5 to 0.5)
                    float px = (x / 16.0f) - 0.5f;
                    float py = (y / 16.0f) - 0.5f;

                    // Precise UV mapping for this pixel
                    float uMin = (startX + x) / 256.0f;
                    float uMax = (startX + x + 1) / 256.0f;
                    // Invert Y for OpenGL UVs
                    float vMin = 1.0f - ((startY + (15 - y) + 1) / 256.0f);
                    float vMax = 1.0f - ((startY + (15 - y)) / 256.0f);

                    // Front Face
                    AddQuad(verts, uvCoords, colors, indices, ref idx,
                        new Vector3(px, py, thickness / 2),
                        new Vector3(px + pixelSize, py, thickness / 2),
                        new Vector3(px + pixelSize, py + pixelSize, thickness / 2),
                        new Vector3(px, py + pixelSize, thickness / 2),
                        new Vector2(uMin, vMin), new Vector2(uMax, vMax)
                    );

                    // Back Face
                    AddQuad(verts, uvCoords, colors, indices, ref idx,
                        new Vector3(px + pixelSize, py, -thickness / 2),
                        new Vector3(px, py, -thickness / 2),
                        new Vector3(px, py + pixelSize, -thickness / 2),
                        new Vector3(px + pixelSize, py + pixelSize, -thickness / 2),
                        new Vector2(uMin, vMin), new Vector2(uMax, vMax)
                    );

                    // Sides (Check neighbors to optimize)
                    // Left
                    if (x == 0 || !pixels[x - 1, y])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px, py, px, py + pixelSize, thickness, uMin, vMin, uMin, vMax);
                    // Right
                    if (x == 15 || !pixels[x + 1, y])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px + pixelSize, py + pixelSize, px + pixelSize, py, thickness, uMax, vMax, uMax, vMin);
                    // Bottom
                    if (y == 0 || !pixels[x, y - 1])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px + pixelSize, py, px, py, thickness, uMax, vMin, uMin, vMin);
                    // Top
                    if (y == 15 || !pixels[x, y + 1])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px, py + pixelSize, px + pixelSize, py + pixelSize, thickness, uMin, vMax, uMax, vMax);
                }
            }

            VAO newVao = new VAO();
            newVao.Bind();
            VBO vboP = new VBO(verts); newVao.LinkToVAO(0, 3, vboP);
            VBO vboU = new VBO(uvCoords); newVao.LinkToVAO(1, 2, vboU);
            VBO vboC = new VBO(colors); newVao.LinkToVAO(2, 3, vboC);
            IBO newIbo = new IBO(indices);
            newVao.Unbind();

            meshCache[type] = newVao;
            indexCountCache[type] = indices.Count;
        }

        private static void AddQuad(List<Vector3> v, List<Vector2> uv, List<Vector3> c, List<uint> i, ref uint idx,
            Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector2 uvMin, Vector2 uvMax)
        {
            v.Add(bl); v.Add(br); v.Add(tr); v.Add(tl);
            uv.Add(new Vector2(uvMin.X, uvMin.Y));
            uv.Add(new Vector2(uvMax.X, uvMin.Y));
            uv.Add(new Vector2(uvMax.X, uvMax.Y));
            uv.Add(new Vector2(uvMin.X, uvMax.Y));
            for (int k = 0; k < 4; k++) c.Add(Vector3.One);
            i.Add(idx); i.Add(idx + 1); i.Add(idx + 2);
            i.Add(idx + 2); i.Add(idx + 3); i.Add(idx + 0);
            idx += 4;
        }

        private static void AddSide(List<Vector3> v, List<Vector2> uv, List<Vector3> c, List<uint> i, ref uint idx,
           Vector3 start, Vector3 end, float thick, float u1, float v1, float u2, float v2)
        {
            // Simple helper for sides, mapping texture edge
            v.Add(new Vector3(start.X, start.Y, thick / 2)); // Front 1
            v.Add(new Vector3(end.X, end.Y, thick / 2));     // Front 2
            v.Add(new Vector3(end.X, end.Y, -thick / 2));    // Back 2
            v.Add(new Vector3(start.X, start.Y, -thick / 2)); // Back 1

            uv.Add(new Vector2(u1, v1));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u1, v1));

            // Darker sides to simulate shading
            for (int k = 0; k < 4; k++) c.Add(new Vector3(0.8f));

            i.Add(idx); i.Add(idx + 1); i.Add(idx + 2);
            i.Add(idx + 2); i.Add(idx + 3); i.Add(idx + 0);
            idx += 4;
        }

        private static void AddSide(List<Vector3> v, List<Vector2> uv, List<Vector3> c, List<uint> i, ref uint idx,
            float x1, float y1, float x2, float y2, float thick, float u1, float v1, float u2, float v2)
        {
            AddSide(v, uv, c, i, ref idx, new Vector3(x1, y1, 0), new Vector3(x2, y2, 0), thick, u1, v1, u2, v2);
        }
    }
}