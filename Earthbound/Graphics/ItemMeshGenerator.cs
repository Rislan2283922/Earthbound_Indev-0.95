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
                // --- ФИКС: Ищем атлас везде, иначе Bitmap не загрузится и предметов не будет ---
                string[] possiblePaths = {
                    "atlas.png",
                    "assets/atlas.png",
                    "../../../assets/atlas.png",
                    "../assets/atlas.png"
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
                    // Используем FileStream, чтобы не блокировать файл
                    using (FileStream fs = new FileStream(foundPath, FileMode.Open, FileAccess.Read))
                    {
                        atlasBitmap = new Bitmap(fs);
                    }
                    Console.WriteLine($"[ITEM MESH] Atlas loaded from: {foundPath}");
                }
                else
                {
                    Console.WriteLine("[ITEM MESH ERROR] Atlas file not found! Hand items will be invisible.");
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
                    // Отключаем CullFace, чтобы предмет был виден с обеих сторон (если он плоский)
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

            // Пересчет координат для Bitmap (Y инвертирован относительно OpenGL UV)
            // В TextureData Y=0 (Top) -> OpenGL Y=1.0. 
            // В Bitmap Y=0 (Top).
            // Если TextureData говорит row 11 (снизу 4), то это 11-й ряд сверху.
            // spriteY вычисляется по UV. Если UV близок к 0, то spriteY маленький.
            // Формула: 
            int startX = spriteX * 16;
            // UV Y идет снизу вверх (0..1). Bitmap Y идет сверху вниз (0..H).
            // (1.0 - midY) даст позицию от верха в долях.
            int bmpRow = (int)((1.0f - midY) * 16);
            int startY = bmpRow * 16;

            bool[,] pixels = new bool[16, 16];

            for (int x = 0; x < 16; x++)
            {
                for (int y = 0; y < 16; y++)
                {
                    int bx = startX + x;
                    int by = startY + y; // Читаем сверху вниз

                    if (bx < 0 || bx >= atlasBitmap.Width || by < 0 || by >= atlasBitmap.Height) continue;

                    Color c = atlasBitmap.GetPixel(bx, by);
                    pixels[x, (15 - y)] = c.A > 0; // Сохраняем перевернуто, чтобы Mesh строился снизу вверх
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

                    // UV (OpenGL)
                    float uMin = (startX + x) / 256.0f;
                    float uMax = (startX + x + 1) / 256.0f;
                    // Y в Bitmap рос вниз. Здесь Y растет вверх.
                    // Нам нужно соответствие пикселю (x, y) локальной сетки
                    // pixels[x, y] мы заполнили с инверсией Y.
                    // Значит y=0 здесь это низ спрайта, что соответствует низу в Bitmap (Ymax)
                    // Сложно. Проще взять глобальные UV спрайта и добавить смещение.

                    float vMin = uvs[3].Y + (y / 256.0f); // Bottom 
                    float vMax = uvs[3].Y + ((y + 1) / 256.0f); // Top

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

                    // Sides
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
            v.Add(new Vector3(start.X, start.Y, thick / 2));
            v.Add(new Vector3(end.X, end.Y, thick / 2));
            v.Add(new Vector3(end.X, end.Y, -thick / 2));
            v.Add(new Vector3(start.X, start.Y, -thick / 2));

            uv.Add(new Vector2(u1, v1));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u2, v2));
            uv.Add(new Vector2(u1, v1));

            for (int k = 0; k < 4; k++) c.Add(new Vector3(0.7f)); // Чуть темнее по бокам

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