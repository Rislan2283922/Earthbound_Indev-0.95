using EarthBound.Graphics;
using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.UI
{
    internal class UIRenderer
    {
        private int vao;
        private int vbo;
        private int ebo;
        public Texture TexSliderTrack;
        public Texture TexSliderHandle;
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
        public Texture TexSlot;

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
            TexSlot = new Texture("UI/HUD/inventory/slot.png");
            TexPanelBig = new Texture("UI/HUD/panels/panel_big.png");

            TexAtlas = new Texture("atlas.png");
            // --- LOAD SLIDER TEXTURES ---
            TexSliderTrack = new Texture("UI/sliders/slider_track.png");
            TexSliderHandle = new Texture("UI/sliders/slider_handle.png");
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
        // === 3D ИКОНКА БЛОКА ИЛИ ПЛОСКИЙ ПРЕДМЕТ ===
        public void RenderIcon3D(float x, float y, float size, BlockType type)
        {
            Prepare();
            TexAtlas.Bind();

            // --- ФИКС: Если это предмет (меч, палка), рисуем плоско ---
            if (BlockStats.IsItem(type))
            {
                Dictionary<Faces, List<Vector2>> uvs = TextureData.blockTypeUVCoord[type];
                List<Vector2> itemUV = uvs[Faces.FRONT];

                float cx = x + size / 2.0f;
                float cy = y + size / 2.0f;
                float w = size * 0.8f; // Чуть меньше слота
                float h = size * 0.8f;

                float[] itemVerts = {
                    cx - w, cy + h,  itemUV[0].X, itemUV[0].Y, // TL (OpenGL texture coords)
                    cx + w, cy + h,  itemUV[1].X, itemUV[1].Y, // TR
                    cx + w, cy - h,  itemUV[2].X, itemUV[2].Y, // BR
                    cx - w, cy - h,  itemUV[3].X, itemUV[3].Y  // BL
                };
                // ВАЖНО: В TextureData порядок UV может отличаться, проверяем Quad
                // Обычно [0]=TL, [1]=TR, [2]=BR, [3]=BL (если GetUVs стандартный)
                // Но у нас RenderQuadCustomVerts рисует 2 треугольника.
                // Vertex order: TL, TR, BR, BL

                RenderQuadCustomVerts(itemVerts, TexAtlas, Vector3.One, 1.0f);
                return;
            }

            // --- ДАЛЕЕ СТАРЫЙ КОД ДЛЯ 3D БЛОКОВ (ЗЕМЛЯ, КАМЕНЬ) ---

            Vector3 tint = Vector3.One;
            if (type == BlockType.LEAVES) tint = new Vector3(0.3f, 0.75f, 0.2f);
            if (type == BlockType.GRASS) tint = new Vector3(0.8f, 0.8f, 0.8f);

            Dictionary<Faces, List<Vector2>> uvsBlock = TextureData.blockTypeUVCoord[type];
            List<Vector2> topUV = uvsBlock[Faces.TOP];
            List<Vector2> sideUV = uvsBlock[Faces.FRONT];

            if (type == BlockType.GRASS)
            {
                sideUV = uvsBlock[Faces.FRONT];
                topUV = uvsBlock[Faces.TOP];
            }

            float cxB = x + size / 2.0f;
            float cyB = y + (size * 0.35f);

            float wB = size * 0.43f;
            float hB = size * 0.22f;
            float dropB = size * 0.45f;

            // 1. ВЕРХНЯЯ ГРАНЬ
            Vector3 topTint = tint;
            if (type == BlockType.GRASS) topTint = new Vector3(0.35f, 0.85f, 0.25f);

            float[] topVerts = {
                cxB - wB, cyB,      topUV[0].X, topUV[0].Y,
                cxB,     cyB + hB,  topUV[1].X, topUV[1].Y,
                cxB + wB, cyB,      topUV[2].X, topUV[2].Y,
                cxB,     cyB - hB,  topUV[3].X, topUV[3].Y
            };
            RenderQuadCustomVerts(topVerts, TexAtlas, topTint, 1.0f);

            // 2. ПРАВАЯ ГРАНЬ
            float[] rightVerts = {
                cxB,      cyB + hB + dropB, sideUV[0].X, sideUV[0].Y,
                cxB + wB,  cyB + dropB,     sideUV[1].X, sideUV[1].Y,
                cxB + wB,  cyB,            sideUV[2].X, sideUV[2].Y,
                cxB,      cyB + hB,        sideUV[3].X, sideUV[3].Y
            };
            RenderQuadCustomVerts(rightVerts, TexAtlas, tint * 0.5f, 1.0f);

            // 3. ЛЕВАЯ ГРАНЬ
            float[] leftVerts = {
                cxB - wB,  cyB + dropB,     sideUV[0].X, sideUV[0].Y,
                cxB,      cyB + hB + dropB, sideUV[1].X, sideUV[1].Y,
                cxB,      cyB + hB,        sideUV[2].X, sideUV[2].Y,
                cxB - wB,  cyB,            sideUV[3].X, sideUV[3].Y
            };
            RenderQuadCustomVerts(leftVerts, TexAtlas, tint * 0.75f, 1.0f);
        }

        public void RenderInventory(InventorySystem inv, int selectedSlot, bool showBigInv, TextRenderer textRenderer, float screenW, float screenH)
        {
            float scale = 3.0f;

            if (showBigInv)
            {
                // Затемнение
                DrawRect(0, 0, screenW, screenH, Vector3.Zero, 0.65f);

                float panelW = 176 * scale;
                float panelH = 166 * scale;

                // Центр
                float panelX = (screenW - panelW) / 2;
                float panelY = (screenH - panelH) / 2;

                // 1. ФОНОВАЯ ПАНЕЛЬ
                RenderQuad(panelX, panelY, panelW, panelH, TexPanelBig, Vector3.One, 1f, new Vector2(1, 1));

                float slotSize = 18 * scale;

                // Начало сетки инвентаря (стандартные отступы: X=7, Y=17)
                float gridStartX = panelX + (7 * scale);
                float gridStartY = panelY + (17 * scale);

                // 2. РИСУЕМ СЕТКУ ИЗ СЛОТОВ (9 колонок x 3 ряда)
                // Сначала рисуем пустые слоты (картинки), потом предметы
                for (int row = 0; row < 3; row++)
                {
                    for (int col = 0; col < 9; col++)
                    {
                        float sx = gridStartX + (col * slotSize);
                        float sy = gridStartY + (row * slotSize);

                        // Рисуем квадратик слота
                        RenderQuad(sx, sy, slotSize, slotSize, TexSlot, Vector3.One, 1f, new Vector2(1, 1));

                        // Вычисляем индекс в инвентаре (9 - это начало основного инвентаря)
                        int index = InventorySystem.HOTBAR_SIZE + (row * 9) + col;

                        // Рисуем предмет, если есть
                        ItemStack stack = inv.GetStack(index);
                        if (stack != null && stack != inv.DragStack)
                        {
                            RenderIcon3D(sx, sy, 16 * scale, stack.Type);
                            if (stack.Count > 1)
                            {
                                textRenderer.UpdateText(stack.Count.ToString());
                                textRenderer.Render(sx, sy, 0.3f, projectionMatrix);
                            }
                        }
                    }
                }

                // 3. РИСУЕМ ХОТБАР ВНИЗУ (1 ряд, 9 колонок)
                // Отступ Y=142
                float hbY = panelY + (142 * scale);

                for (int i = 0; i < 9; i++)
                {
                    float sx = gridStartX + (i * slotSize);
                    float sy = hbY;

                    // Рисуем слот
                    RenderQuad(sx, sy, slotSize, slotSize, TexSlot, Vector3.One, 1f, new Vector2(1, 1));

                    if (i == selectedSlot) DrawRect(sx, sy, slotSize, slotSize, new Vector3(1, 1, 1), 0.2f);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null && stack != inv.DragStack)
                    {
                        RenderIcon3D(sx, sy, 16 * scale, stack.Type);
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(sx, sy, 0.3f, projectionMatrix);
                        }
                    }
                }
            }
            else
            {
                // --- ОБЫЧНЫЙ ХУД (Во время игры) ---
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
        public void RenderSlider(float x, float y, float w, float h, float value, float min, float max)
        {
            Prepare(); // Enable blending

            // 1. Draw Track (Stretched horizontally)
            RenderQuad(x, y + (h / 2) - 10, w, 20, TexSliderTrack, new Vector3(1f), 1.0f, new Vector2(1, 1));

            // 2. Calculate Handle Position
            // Normalize value (0.0 to 1.0)
            float t = (value - min) / (max - min);

            float handleSize = 40.0f; // Size of the handle button
            float handleX = x + (t * w) - (handleSize / 2);
            float handleY = y + (h / 2) - (handleSize / 2);

            // 3. Draw Handle
            RenderQuad(handleX, handleY, handleSize, handleSize, TexSliderHandle, new Vector3(1f), 1.0f, new Vector2(1, 1));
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