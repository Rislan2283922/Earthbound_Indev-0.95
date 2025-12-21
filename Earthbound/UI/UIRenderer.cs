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
        // === 3D ИКОНКА БЛОКА (ИСПРАВЛЕННАЯ) ===
        public void RenderIcon3D(float x, float y, float size, BlockType type)
        {
            Prepare();
            TexAtlas.Bind();

            Vector3 tint = Vector3.One;
            if (type == BlockType.LEAVES) tint = new Vector3(0.3f, 0.75f, 0.2f);
            if (type == BlockType.GRASS) tint = new Vector3(0.8f, 0.8f, 0.8f);

            Dictionary<Faces, List<Vector2>> uvs = TextureData.blockTypeUVCoord[type];
            List<Vector2> topUV = uvs[Faces.TOP];
            List<Vector2> sideUV = uvs[Faces.FRONT];

            if (type == BlockType.GRASS)
            {
                sideUV = uvs[Faces.FRONT];
                topUV = uvs[Faces.TOP];
            }

            // Центр иконки
            float cx = x + size / 2.0f;
            // Чуть опускаем центр, чтобы иконка была ровно в слоте
            float cy = y + size / 2.0f + (size * 0.1f);


            // Размеры для изометрии
            // w = ширина половинки, h = высота "ромба" сверху
            float w = size * 0.43f; // ~cos(30) * 0.5
            float h = size * 0.22f; // ~sin(30) * 0.5
            float drop = size * 0.45f; // Высота боковых граней

            // Сдвинем чуть вниз, чтобы влезло
            cy += h * 0.5f;

            // 1. ВЕРХНЯЯ ГРАНЬ (Top)
            Vector3 topTint = tint;
            if (type == BlockType.GRASS) topTint = new Vector3(0.35f, 0.85f, 0.25f);

            // Вершины ромба: Top, Right, Bot, Left (относительно центра cx, cy)
            // Top: (cx, cy - h)
            // Right: (cx + w, cy)
            // Bot: (cx, cy + h)
            // Left: (cx - w, cy)

            float[] topVerts = {
                cx - w, cy,      topUV[0].X, topUV[0].Y, // Left
                cx,     cy + h,  topUV[1].X, topUV[1].Y, // Bot
                cx + w, cy,      topUV[2].X, topUV[2].Y, // Right
                cx,     cy - h,  topUV[3].X, topUV[3].Y  // Top
            };
            RenderQuadCustomVerts(topVerts, TexAtlas, topTint, 1.0f);

            // 2. ПРАВАЯ ГРАНЬ (Right Face) - Темнее
            // TopLeft: (cx, cy + h) - это Bot верхней грани
            // TopRight: (cx + w, cy) - это Right верхней грани
            // BotRight: (cx + w, cy + drop)
            // BotLeft: (cx, cy + h + drop)

            float[] rightVerts = {
                cx,      cy + h + drop, sideUV[0].X, sideUV[0].Y, // BotLeft
                cx + w,  cy + drop,     sideUV[1].X, sideUV[1].Y, // BotRight
                cx + w,  cy,            sideUV[2].X, sideUV[2].Y, // TopRight
                cx,      cy + h,        sideUV[3].X, sideUV[3].Y  // TopLeft
            };
            RenderQuadCustomVerts(rightVerts, TexAtlas, tint * 0.5f, 1.0f);

            // 3. ЛЕВАЯ ГРАНЬ (Left Face) - Средняя
            // TopLeft: (cx - w, cy)
            // TopRight: (cx, cy + h)
            // BotRight: (cx, cy + h + drop)
            // BotLeft: (cx - w, cy + drop)

            float[] leftVerts = {
                cx - w,  cy + drop,     sideUV[0].X, sideUV[0].Y,
                cx,      cy + h + drop, sideUV[1].X, sideUV[1].Y,
                cx,      cy + h,        sideUV[2].X, sideUV[2].Y,
                cx - w,  cy,            sideUV[3].X, sideUV[3].Y
            };
            RenderQuadCustomVerts(leftVerts, TexAtlas, tint * 0.75f, 1.0f);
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


        // ВНИМАНИЕ: Тут правим координаты сетки, чтобы они совпали с картинкой
        public void RenderInventory(InventorySystem inv, int selectedSlot, bool showBigInv, TextRenderer textRenderer, float screenW, float screenH)
        {
            float scale = 3.0f;

            if (showBigInv)
            {
                DrawRect(0, 0, screenW, screenH, Vector3.Zero, 0.65f);

                float panelW = 176 * scale; // Ширина текстуры инвентаря
                float panelH = 166 * scale; // Высота текстуры

                // Центрируем панель
                float panelX = (screenW - panelW) / 2;
                float panelY = (screenH - panelH) / 2;

                // Рисуем сам фон (Grid)
                RenderQuad(panelX, panelY, panelW, panelH, TexInventoryGrid, Vector3.One, 1f, new Vector2(1, 1));

                float cellSize = 18 * scale; // Размер слота 18x18 пикселей

                // Отступы внутри текстуры (стандарт Minecraft)
                float gridStartX = panelX + (7 * scale); // Отступ слева ~7px
                float gridStartY = panelY + (17 * scale); // Отступ сверху ~17px (для основного инвентаря)

                // 1. ОСНОВНОЙ ИНВЕНТАРЬ (3 ряда по 9)
                for (int i = InventorySystem.HOTBAR_SIZE; i < InventorySystem.TOTAL_SIZE; i++)
                {
                    int gridIndex = i - InventorySystem.HOTBAR_SIZE;
                    int row = gridIndex / 9; // В ряду 9 слотов! (у тебя было 8, это ошибка для MC текстур)
                    int col = gridIndex % 9;

                    float ix = gridStartX + (col * cellSize);
                    float iy = gridStartY + (row * cellSize);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        // Рисуем иконку чуть меньше слота
                        RenderIcon3D(ix + (2 * scale), iy + (2 * scale), 16 * scale, stack.Type);
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                        }
                    }
                }

                // 2. ХОТБАР В ИНВЕНТАРЕ (внизу)
                // Отступ сверху для хотбара ~142px
                float hbY = panelY + (142 * scale);

                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    float ix = gridStartX + (i * cellSize);
                    float iy = hbY;

                    // Подсветка хотбара в инвентаре не нужна, или можно добавить
                    if (i == selectedSlot) DrawRect(ix, iy, cellSize, cellSize, new Vector3(1, 1, 1), 0.2f);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(ix + (2 * scale), iy + (2 * scale), 16 * scale, stack.Type);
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