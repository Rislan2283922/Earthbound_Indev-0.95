using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.UI
{
    internal class UIRenderer
    {
        private int vao;
        private int vbo;
        private int ebo;

        private ShaderProgram uiShader;
        private Matrix4 projectionMatrix;

        public Texture TexButtonDefault;
        public Texture TexButtonHover;
        public Texture TexBackground;
        public Texture TexCrosshair;

        public Texture TexHotbar;
        public Texture TexInventoryGrid;

        public Texture TexPanelBig;
        public Texture TexAtlas;

        private int whiteTextureID;

        public UIRenderer(int width, int height)
        {
            uiShader = new ShaderProgram("UI.vert", "UI.frag");
            UpdateSize(width, height);

            TexButtonDefault = new Texture("UI/Buttons/btn_default.png");
            TexButtonHover = new Texture("UI/Buttons/btn_hover.png");
            TexBackground = new Texture("UI/Backgrounds/menu_bg.png");
            TexCrosshair = new Texture("UI/HUD/crosshair.png");

            TexHotbar = new Texture("UI/HUD/inventory/hotbar.png");
            TexInventoryGrid = new Texture("UI/HUD/inventory/inventory_grid_8x6.png");
            TexPanelBig = new Texture("UI/HUD/panels/panel_big.png");

            TexAtlas = new Texture("atlas.png");

            whiteTextureID = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);
            byte[] whitePixel = new byte[] { 255, 255, 255, 255 };
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, whitePixel);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

            vao = GL.GenVertexArray();
            vbo = GL.GenBuffer();
            ebo = GL.GenBuffer();

            GL.BindVertexArray(vao);

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, 4 * 4 * 4, IntPtr.Zero, BufferUsageHint.DynamicDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            uint[] indices = { 0, 1, 2, 2, 3, 0 };
            GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * 4, indices, BufferUsageHint.StaticDraw);

            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);

            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
            GL.EnableVertexAttribArray(1);

            GL.BindVertexArray(0);
        }

        public void UpdateSize(int width, int height)
        {
            if (width == 0 || height == 0) return;
            projectionMatrix = Matrix4.CreateOrthographicOffCenter(0, width, height, 0, -1f, 1f);
        }

        public void RenderQuadCustomVerts(float[] verts, Texture texture, Vector3 color, float alpha)
        {
            uiShader.Bind();
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTexture"), 0);
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);

            GL.ActiveTexture(TextureUnit.Texture0);
            if (texture != null) texture.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);

            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }

        private void RenderQuad(float x, float y, float w, float h, Texture texture, Vector3 color, float alpha, Vector2 tiling)
        {
            float[] verts = {
                x,     y,       0.0f * tiling.X, 1.0f * tiling.Y,
                x + w, y,       1.0f * tiling.X, 1.0f * tiling.Y,
                x + w, y + h,   1.0f * tiling.X, 0.0f * tiling.Y,
                x,     y + h,   0.0f * tiling.X, 0.0f * tiling.Y
            };
            RenderQuadCustomVerts(verts, texture, color, alpha);
        }

        public void Prepare()
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.CullFace);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        }

        public void DrawRect(float x, float y, float w, float h, Vector3 color, float alpha)
        {
            RenderQuad(x, y, w, h, null, color, alpha, new Vector2(1, 1));
        }

        public void DrawButton(float x, float y, float w, float h, bool isHover)
        {
            Texture tex = isHover ? TexButtonHover : TexButtonDefault;
            RenderQuad(x, y, w, h, tex, Vector3.One, 1.0f, new Vector2(1, 1));
        }

        public void DrawTiledBackground(float screenW, float screenH)
        {
            RenderQuad(0, 0, screenW, screenH, TexBackground, new Vector3(0.5f), 1.0f, new Vector2(screenW / 64f, screenH / 64f));
        }

        public void RenderCrosshair(float screenW, float screenH)
        {
            Prepare();
            float size = 32f;
            float x = (screenW - size) / 2f;
            float y = (screenH - size) / 2f;
            RenderQuad(x, y, size, size, TexCrosshair, Vector3.One, 1.0f, new Vector2(1, 1));
        }

        public void RenderLoadingBar(float screenW, float screenH, float progress)
        {
            Prepare();
            float barW = 600f;
            float barH = 40f;
            float x = (screenW - barW) / 2f;
            float y = screenH - 150f;
            DrawRect(x, y, barW, barH, Vector3.Zero, 1.0f);
            DrawRect(x, y, barW * progress, barH, new Vector3(0, 1, 0), 1.0f);
        }

        // === 3D ИКОНКА БЛОКА ===
        public void RenderIcon3D(float x, float y, float size, BlockType type)
        {
            Prepare();
            TexAtlas.Bind();

            // Цвет листвы для иконки
            Vector3 tint = Vector3.One;
            if (type == BlockType.LEAVES) tint = new Vector3(0.3f, 0.75f, 0.2f);
            if (type == BlockType.GRASS) tint = new Vector3(0.8f, 0.8f, 0.8f); // Чуть темнее, т.к. освещение

            // Получаем UV граней
            Dictionary<Faces, List<Vector2>> uvs = TextureData.blockTypeUVCoord[type];
            List<Vector2> topUV = uvs[Faces.TOP];
            List<Vector2> sideUV = uvs[Faces.FRONT]; // Или RIGHT

            // Если трава, используем бок для боковых граней
            if (type == BlockType.GRASS)
            {
                sideUV = uvs[Faces.FRONT];
                topUV = uvs[Faces.TOP]; // Зеленый верх
            }

            // Математика изометрии (примерная)
            float halfS = size / 2.0f;

            // Центр иконки
            float cx = x + halfS;
            float cy = y + halfS * 1.2f;

            float w = halfS * 0.86f; // cos(30)
            float h = halfS * 0.5f;  // sin(30)

            // 1. Верхняя грань (Top) - Самая светлая
            // Точки ромба: Top, Right, Bottom, Left (относительно центра грани)
            float topY = cy - size * 0.4f;

            Vector3 topTint = tint;
            if (type == BlockType.GRASS) topTint = new Vector3(0.35f, 0.85f, 0.25f); // Зеленая трава сверху

            DrawQuadIso(cx, topY, w, h, topUV, topTint);

            // 2. Левая грань (Left/Front) - Средняя
            float leftX = cx - w;
            float sideTopY = topY + h;
            float sideH = size * 0.5f;

            // Искажаем UV для боков
            DrawQuadSide(cx, topY + h, -w, h, 0, sideH, sideUV, tint * 0.6f); // Темнее

            // 3. Правая грань (Right) - Самая темная
            DrawQuadSide(cx, topY + h, w, h, 0, sideH, sideUV, tint * 0.4f);
        }

        // Рисует ромб сверху
        private void DrawQuadIso(float cx, float cy, float w, float h, List<Vector2> uv, Vector3 color)
        {
            // V0(BotLeft), V1(BotRight), V2(TopRight), V3(TopLeft) в текстуре
            // Но мы рисуем ромб: Top(cx, cy-h), Right(cx+w, cy), Bot(cx, cy+h), Left(cx-w, cy)

            float[] verts = {
               cx - w, cy,      uv[0].X, uv[0].Y, // Left
               cx,     cy + h,  uv[1].X, uv[1].Y, // Bottom
               cx + w, cy,      uv[2].X, uv[2].Y, // Right
               cx,     cy - h,  uv[3].X, uv[3].Y  // Top
            };
            RenderQuadCustomVerts(verts, TexAtlas, color, 1.0f);
        }

        // Рисует боковую грань (параллелограмм)
        private void DrawQuadSide(float cx, float cy, float dx, float dy, float sx, float sy, List<Vector2> uv, Vector3 color)
        {
            // Центр - это верхняя точка шва
            // dx, dy - смещение к краю (влево-вверх или вправо-вверх)
            // sx, sy - смещение вниз (высота)

            // Для правой грани: dx>0, dy>0. 
            // TopLeft = cx, cy
            // TopRight = cx+dx, cy-dy (на самом деле cy+dy так как Y вниз растет? Нет, в UI Y вниз.
            // Давай проще: 
            // V0: Center (Top Left/Right local) -> cx, cy
            // V1: Outer Top -> cx+dx, cy+dy
            // V2: Outer Bot -> cx+dx, cy+dy+sy
            // V3: Center Bot -> cx, cy+sy

            float[] verts = {
               cx,      cy + sy,      uv[0].X, uv[0].Y, // Bot-Inner
               cx + dx, cy + dy + sy, uv[1].X, uv[1].Y, // Bot-Outer
               cx + dx, cy + dy,      uv[2].X, uv[2].Y, // Top-Outer
               cx,      cy,           uv[3].X, uv[3].Y  // Top-Inner
            };
            RenderQuadCustomVerts(verts, TexAtlas, color, 1.0f);
        }


        public void RenderInventory(InventorySystem inv, int selectedSlot, bool showBigInv, TextRenderer textRenderer, float screenW, float screenH)
        {
            float scale = 3.0f;

            if (showBigInv)
            {
                DrawRect(0, 0, screenW, screenH, Vector3.Zero, 0.65f);

                float panelW = 200 * scale;
                float panelH = 220 * scale;
                float panelX = (screenW - panelW) / 2;
                float panelY = (screenH - panelH) / 2;

                RenderQuad(panelX, panelY, panelW, panelH, TexPanelBig, Vector3.One, 1.0f, new Vector2(1, 1));

                float gridW = 176 * scale * 0.8f;
                float gridX = panelX + (panelW - gridW) / 2;
                float gridY = panelY + (20 * scale);
                float cellSize = 18 * scale * 0.8f;

                RenderQuad(gridX, gridY, gridW, 166 * scale * 0.8f, TexInventoryGrid, Vector3.One, 1f, new Vector2(1, 1));

                for (int i = InventorySystem.HOTBAR_SIZE; i < InventorySystem.TOTAL_SIZE; i++)
                {
                    int gridIndex = i - InventorySystem.HOTBAR_SIZE;
                    int row = gridIndex / 8;
                    int col = gridIndex % 8;

                    float ix = gridX + 18 + (col * cellSize);
                    float iy = gridY + 38 + (row * cellSize);

                    ItemStack stack = inv.GetStack(i);
                    // Пропускаем отрисовку, если этот предмет сейчас перетаскивается
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(ix, iy, cellSize * 0.7f, stack.Type); // 3D ICONS
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                        }
                    }
                }

                float hbY = gridY + (166 * scale * 0.8f) + (10 * scale);
                float hbStartX = gridX + (gridW / 2) - ((InventorySystem.HOTBAR_SIZE * cellSize) / 2);

                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    float ix = hbStartX + (i * cellSize);
                    float iy = hbY;

                    DrawRect(ix, iy, cellSize, cellSize, new Vector3(0, 0, 0), 0.3f);
                    if (i == selectedSlot) DrawRect(ix - 2, iy - 2, cellSize + 4, cellSize + 4, Vector3.One, 0.5f);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(ix + 2, iy + 2, cellSize * 0.7f, stack.Type); // 3D ICONS
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                        }
                    }
                }
            }
            else
            {
                float hbW = 182 * scale;
                float hbH = 22 * scale;
                float hbX = (screenW - hbW) / 2;
                float hbY = screenH - hbH - 50;

                RenderQuad(hbX, hbY, hbW, hbH, TexHotbar, Vector3.One, 1f, new Vector2(1, 1));

                float slotStep = 20 * scale;
                float selX = hbX + (selectedSlot * slotStep) - (1 * scale);
                DrawRect(selX + (2 * scale), hbY, 20 * scale, 22 * scale, new Vector3(1, 1, 1), 0.25f);

                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    ItemStack stack = inv.GetStack(i);
                    if (stack != null)
                    {
                        float ix = hbX + (3 * scale) + (i * 20 * scale);
                        float iy = hbY + (3 * scale);

                        RenderIcon3D(ix, iy, 16 * scale, stack.Type); // 3D ICONS

                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy + (8 * scale), 0.5f, projectionMatrix);
                        }
                    }
                }
            }
        }

        // Рисует предмет, который мы тащим мышкой
        public void RenderDraggedItem(ItemStack stack, float mx, float my, TextRenderer tr)
        {
            if (stack == null) return;
            RenderIcon3D(mx - 20, my - 20, 40, stack.Type);
            if (stack.Count > 1)
            {
                tr.UpdateText(stack.Count.ToString());
                tr.Render(mx, my, 0.4f, projectionMatrix);
            }
        }

        public Matrix4 GetProjection() { return projectionMatrix; }
    }
}