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

        // --- HP TEXTURES ---
        public Texture TexHeartFull;
        public Texture TexHeartHalf;
        public Texture TexHeartEmpty;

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

            // Load Hearts
            TexHeartFull = new Texture("UI/HUD/hp/heart_full.png");
            TexHeartHalf = new Texture("UI/HUD/hp/heart_half.png");
            TexHeartEmpty = new Texture("UI/HUD/hp/heart_empty.png");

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

        // --- RENDER HEARTS (UPDATED) ---
        public void RenderHearts(float currentHP, float maxHP, float screenW, float screenH)
        {
            float scale = 3.0f;
            float heartSize = 9 * scale;
            float padding = 2 * scale;

            // Размеры хотбара (182 пикселя * скейл)
            float hotbarWidth = 182 * scale;

            // Начало хотбара по X (он центрирован)
            float hotbarStartX = (screenW - hotbarWidth) / 2.0f;

            float hbH = 22 * scale;
            float hbY = screenH - hbH - 50;

            // Рисуем сердечки НАД хотбаром
            float heartsY = hbY - heartSize - (5 * scale);

            // Теперь startX равен началу хотбара (слева)
            float startX = hotbarStartX;

            for (int i = 0; i < 10; i++)
            {
                // i=0 (0-2 hp), i=1 (2-4 hp)...
                float hpThreshold = (i * 2) + 1;

                Texture texToDraw = TexHeartEmpty;

                if (currentHP >= hpThreshold + 1)
                {
                    texToDraw = TexHeartFull;
                }
                else if (currentHP >= hpThreshold)
                {
                    texToDraw = TexHeartHalf;
                }

                RenderQuad(startX + (i * (heartSize + padding)), heartsY, heartSize, heartSize, texToDraw, Vector3.One, 1.0f, new Vector2(1, 1));
            }
        }

        // === 3D ИКОНКА БЛОКА (ВЫСОТА ИСПРАВЛЕНА) ===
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

            // Центр иконки по X
            float cx = x + size / 2.0f;

            // ФИКС ВЫСОТЫ:
            // Было y + size/2. Делаем y + size * 0.35f. 
            // Чем меньше множитель, тем выше будет блок.
            float cy = y + (size * 0.35f);

            // Размеры
            float w = size * 0.43f;
            float h = size * 0.22f;
            float drop = size * 0.45f;

            // 1. ВЕРХНЯЯ ГРАНЬ
            Vector3 topTint = tint;
            if (type == BlockType.GRASS) topTint = new Vector3(0.35f, 0.85f, 0.25f);

            float[] topVerts = {
                cx - w, cy,      topUV[0].X, topUV[0].Y,
                cx,     cy + h,  topUV[1].X, topUV[1].Y,
                cx + w, cy,      topUV[2].X, topUV[2].Y,
                cx,     cy - h,  topUV[3].X, topUV[3].Y
            };
            RenderQuadCustomVerts(topVerts, TexAtlas, topTint, 1.0f);

            // 2. ПРАВАЯ ГРАНЬ
            float[] rightVerts = {
                cx,      cy + h + drop, sideUV[0].X, sideUV[0].Y,
                cx + w,  cy + drop,     sideUV[1].X, sideUV[1].Y,
                cx + w,  cy,            sideUV[2].X, sideUV[2].Y,
                cx,      cy + h,        sideUV[3].X, sideUV[3].Y
            };
            RenderQuadCustomVerts(rightVerts, TexAtlas, tint * 0.5f, 1.0f);

            // 3. ЛЕВАЯ ГРАНЬ
            float[] leftVerts = {
                cx - w,  cy + drop,     sideUV[0].X, sideUV[0].Y,
                cx,      cy + h + drop, sideUV[1].X, sideUV[1].Y,
                cx,      cy + h,        sideUV[2].X, sideUV[2].Y,
                cx - w,  cy,            sideUV[3].X, sideUV[3].Y
            };
            RenderQuadCustomVerts(leftVerts, TexAtlas, tint * 0.75f, 1.0f);
        }

        public void RenderInventory(InventorySystem inv, int selectedSlot, bool showBigInv, TextRenderer textRenderer, float screenW, float screenH)
        {
            float scale = 3.0f;

            if (showBigInv)
            {
                // Затемнение фона всего экрана
                DrawRect(0, 0, screenW, screenH, Vector3.Zero, 0.65f);

                float panelW = 176 * scale;
                float panelH = 166 * scale;

                // Центрируем панель
                float panelX = (screenW - panelW) / 2;
                float panelY = (screenH - panelH) / 2;

                // 1. РИСУЕМ ФОН (PANEL BIG) - СЗАДИ
                RenderQuad(panelX, panelY, panelW, panelH, TexPanelBig, Vector3.One, 1f, new Vector2(1, 1));

                // 2. РИСУЕМ СЕТКУ (GRID) - ПОВЕРХ ПАНЕЛИ
                // Сетка обычно 162x108 (9x6 слотов по 18px), но у тебя текстура inventory_grid_8x6
                // Предполагаем, что ты хочешь наложить её там, где слоты.
                // Отступ (7, 17)
                float gridX = panelX + (7 * scale);
                float gridY = panelY + (17 * scale);
                // Размер сетки из текстуры (предположим стандартные размеры слотов 9*18 x 3*18 = 162x54)
                // Но у тебя текстура "8x6", возможно она больше. 
                // Давай просто рисовать её поверх с размерами 9 колонок * 18px
                float gridW = 9 * 18 * scale;
                float gridH = 3 * 18 * scale; // 3 ряда
                RenderQuad(gridX, gridY, gridW, gridH, TexInventoryGrid, Vector3.One, 1f, new Vector2(1, 1));

                float cellSize = 18 * scale;

                // 3. РИСУЕМ ПРЕДМЕТЫ
                for (int i = InventorySystem.HOTBAR_SIZE; i < InventorySystem.TOTAL_SIZE; i++)
                {
                    int gridIndex = i - InventorySystem.HOTBAR_SIZE;
                    int row = gridIndex / 9;
                    int col = gridIndex % 9;

                    float ix = gridX + (col * cellSize);
                    float iy = gridY + (row * cellSize);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(ix, iy, 16 * scale, stack.Type);
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                        }
                    }
                }

                // Хотбар в инвентаре (внизу)
                float hbY = panelY + (142 * scale);
                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    float ix = gridX + (i * cellSize);
                    float iy = hbY;

                    // (Опционально) Рисуем слоты для хотбара, если их нет на панели
                    // RenderQuad(ix, iy, cellSize, cellSize, TexSlot, ...); 

                    if (i == selectedSlot) DrawRect(ix, iy, cellSize, cellSize, new Vector3(1, 1, 1), 0.2f);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(ix, iy, 16 * scale, stack.Type);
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
                // --- HUD ---
                float hbW = 182 * scale;
                float hbH = 22 * scale;
                float hbX = (screenW - hbW) / 2;
                float hbY = screenH - hbH - 50;

                RenderQuad(hbX, hbY, hbW, hbH, TexHotbar, Vector3.One, 1f, new Vector2(1, 1));

                float slotStep = 20 * scale;
                float selX = hbX + (selectedSlot * slotStep) - (1 * scale);
                DrawRect(selX + (2 * scale), hbY - (1 * scale), 22 * scale, 24 * scale, new Vector3(1, 1, 1), 0.25f);

                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    ItemStack stack = inv.GetStack(i);
                    if (stack != null)
                    {
                        float ix = hbX + (3 * scale) + (i * 20 * scale);
                        float iy = hbY + (3 * scale);

                        RenderIcon3D(ix, iy, 16 * scale, stack.Type);

                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy + (8 * scale), 0.5f, projectionMatrix);
                        }
                    }
                }
            }
        }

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