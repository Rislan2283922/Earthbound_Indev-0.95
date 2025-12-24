using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using EarthBound.World;

namespace EarthBound.Graphics
{
    internal static class ItemMeshGenerator
    {
        private static Dictionary<BlockType, VAO> meshCache = new Dictionary<BlockType, VAO>();
        private static Dictionary<BlockType, int> indexCountCache = new Dictionary<BlockType, int>();
        private static Bitmap atlasBitmap;

        public static void Init()
        {
            try
            {
                // --- ФИКС: Добавлен поиск в папке Textures и поднятие вверх по директориям ---
                string[] possiblePaths = {
                    "atlas.png",
                    "assets/atlas.png",
                    "Textures/atlas.png",           // Если папка рядом с exe
                    "../Textures/atlas.png",
                    "../../Textures/atlas.png",
                    "../../../Textures/atlas.png",  // Из bin/Debug/net8.0
                    "../../../../Textures/atlas.png"
                };

                string foundPath = null;
                foreach (var p in possiblePaths)
                {
                    if (File.Exists(p))
                    {
                        foundPath = p;
                        break;
                    }
                }

                if (foundPath != null)
                {
                    // Используем FileStream для безопасного чтения
                    using (FileStream fs = new FileStream(foundPath, FileMode.Open, FileAccess.Read))
                    {
                        atlasBitmap = new Bitmap(fs);
                    }
                    Console.WriteLine($"[ITEM MESH] Atlas loaded from: {foundPath}");
                }
                else
                {
                    // Выводим текущую директорию, чтобы понять, где ищем
                    Console.WriteLine($"[ITEM MESH ERROR] Atlas NOT found! Checked CWD: {Directory.GetCurrentDirectory()}");
                    Console.WriteLine("[ITEM MESH ERROR] Hand items will be invisible.");
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"[ITEM MESH ERROR] Could not load atlas: {e.Message}");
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
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelMatrix);

                VAO vao = meshCache[type];
                int count = indexCountCache[type];

                if (vao != null && count > 0)
                {
                    GL.Disable(EnableCap.CullFace);
                    vao.Bind();
                    GL.DrawElements(PrimitiveType.Triangles, count, DrawElementsType.UnsignedInt, 0);
                    vao.Unbind();
                    GL.Enable(EnableCap.CullFace);
                }
            }
        }

        private static void BuildMesh(BlockType type)
        {
            if (atlasBitmap == null) return;
            if (!TextureData.blockTypeUVCoord.ContainsKey(type)) return;

            var uvs = TextureData.blockTypeUVCoord[type][Faces.FRONT];

            float midX = (uvs[0].X + uvs[2].X) / 2.0f;
            float midY = (uvs[0].Y + uvs[2].Y) / 2.0f;

            int spriteX = (int)Math.Floor(midX * 16);
            int spriteY = (int)Math.Floor(midY * 16);

            int startX = spriteX * 16;
            // Корректный расчет Y для Bitmap (Top-Down) из OpenGL UV (Bottom-Up)
            int bmpRow = (int)((1.0f - midY) * 16);
            int startY = bmpRow * 16;

            bool[,] pixels = new bool[16, 16];

            for (int x = 0; x < 16; x++)
            {
                for (int y = 0; y < 16; y++)
                {
                    int bx = startX + x;
                    int by = startY + y;

                    if (bx < 0 || bx >= atlasBitmap.Width || by < 0 || by >= atlasBitmap.Height) continue;

                    Color c = atlasBitmap.GetPixel(bx, by);
                    // y при сохранении инвертируем, чтобы модель строилась снизу вверх
                    pixels[x, (15 - y)] = c.A > 0;
                }
            }

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvCoords = new List<Vector2>();
            List<Vector3> colors = new List<Vector3>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            float pixelSize = 1.0f / 16.0f;
            float thickness = 1.0f / 16.0f;

            for (int x = 0; x < 16; x++)
            {
                for (int y = 0; y < 16; y++)
                {
                    if (!pixels[x, y]) continue;

                    float px = (x / 16.0f) - 0.5f;
                    float py = (y / 16.0f) - 0.5f;

                    float uMin = (startX + x) / 256.0f;
                    float uMax = (startX + x + 1) / 256.0f;

                    // Пересчет UV обратно в OpenGL координаты
                    float vMin = uvs[3].Y + (y / 256.0f);
                    float vMax = uvs[3].Y + ((y + 1) / 256.0f);

                    // Front
                    AddQuad(verts, uvCoords, colors, indices, ref idx,
                        new Vector3(px, py, thickness / 2),
                        new Vector3(px + pixelSize, py, thickness / 2),
                        new Vector3(px + pixelSize, py + pixelSize, thickness / 2),
                        new Vector3(px, py + pixelSize, thickness / 2),
                        new Vector2(uMin, vMin), new Vector2(uMax, vMax)
                    );

                    // Back
                    AddQuad(verts, uvCoords, colors, indices, ref idx,
                        new Vector3(px + pixelSize, py, -thickness / 2),
                        new Vector3(px, py, -thickness / 2),
                        new Vector3(px, py + pixelSize, -thickness / 2),
                        new Vector3(px + pixelSize, py + pixelSize, -thickness / 2),
                        new Vector2(uMin, vMin), new Vector2(uMax, vMax)
                    );

                    // Sides
                    if (x == 0 || !pixels[x - 1, y])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px, py, px, py + pixelSize, thickness, uMin, vMin, uMin, vMax);
                    if (x == 15 || !pixels[x + 1, y])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px + pixelSize, py + pixelSize, px + pixelSize, py, thickness, uMax, vMax, uMax, vMin);
                    if (y == 0 || !pixels[x, y - 1])
                        AddSide(verts, uvCoords, colors, indices, ref idx, px + pixelSize, py, px, py, thickness, uMax, vMin, uMin, vMin);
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
            v.Add(new Vector3(start.X, start.Y, thick / 2));
            v.Add(new Vector3(end.X, end.Y, thick / 2));
            v.Add(new Vector3(end.X, end.Y, -thick / 2));
            v.Add(new Vector3(start.X, start.Y, -thick / 2));

            uv.Add(new Vector2(u1, v1));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u1, v1));

            for (int k = 0; k < 4; k++) c.Add(new Vector3(0.7f));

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