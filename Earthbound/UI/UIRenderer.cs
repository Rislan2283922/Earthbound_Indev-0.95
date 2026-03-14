using EarthBound.World.Blocks;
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
        public Texture TexInventoryGrid; // Warning was here, unused, but kept for compatibility
        public Texture TexSlot;
        public Texture TexPanelBig;
        public Texture TexPanelMedium;
        public Texture TexArrow;

        public Texture TexWood;
        public Texture TexStone;
        public Texture TexFlour;
        public Texture TexSeeds;

        // Removed TexAtlas as we use TextureArray passed in

        public Texture TexHeartFull;
        public Texture TexHeartHalf;
        public Texture TexHeartEmpty;

        public Texture TexNotifCustom;
        public Texture TexNotifError;
        public Texture TexNotifWarning;
        public Texture TexNotifSuccess;
        public Texture TexNotifInfo;

        private int whiteTextureID;

        public UIRenderer(int width, int height)
        {
            uiShader = new ShaderProgram("UI.vert", "UI.frag");
            UpdateSize(width, height);

            TexButtonDefault = new Texture("UI/Buttons/btn_default.png");
            TexButtonHover = new Texture("UI/Buttons/btn_hover.png");
            TexBackground = new Texture("UI/Backgrounds/menu_bg.png");
            TexCrosshair = new Texture("UI/HUD/crosshair.png");
            TexArrow = new Texture("UI/HUD/inventory/arrow.png");
            TexHotbar = new Texture("UI/HUD/inventory/hotbar.png");
            TexSlot = new Texture("UI/HUD/inventory/slot.png");
            TexPanelBig = new Texture("UI/HUD/panels/panel_big.png");
            TexPanelMedium = new Texture("ui/HUD/panels/panel_medium.png");
            TexSliderTrack = new Texture("ui/sliders/slider_track.png");
            TexSliderHandle = new Texture("ui/sliders/slider_handle.png");
            TexWood = new Texture("utils/ui_textures/wood.jpg");
            TexStone = new Texture("utils/ui_textures/stone.jpg");
            TexFlour = new Texture("utils/garden/flour.png");
            TexSeeds = new Texture("utils/garden/wheat_seeds_texture.png");
            TexHeartFull = new Texture("UI/HUD/hp/heart_full.png");
            TexHeartHalf = new Texture("UI/HUD/hp/heart_half.png");
            TexHeartEmpty = new Texture("UI/HUD/hp/heart_empty.png");

            TexNotifCustom = new Texture("ui/messanges/custom_icon_dev_mode.png");
            TexNotifError = new Texture("ui/messanges/icon_error.png");
            TexNotifWarning = new Texture("ui/messanges/icon_warning.png");
            TexNotifSuccess = new Texture("ui/messanges/icon_true.png");
            TexNotifInfo = new Texture("ui/messanges/icon_messange.png");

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
            // 4 verts * 5 floats (2 pos + 3 tex)
            GL.BufferData(BufferTarget.ArrayBuffer, 4 * 5 * 4, IntPtr.Zero, BufferUsageHint.DynamicDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            uint[] indices = { 0, 1, 2, 2, 3, 0 };
            GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * 4, indices, BufferUsageHint.StaticDraw);

            // Pos
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 5 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);

            // Tex (vec3)
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, 5 * sizeof(float), 2 * sizeof(float));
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

            // ВАЖНО: Для 2D иконок меню (Texture2D) отключаем тест глубины
            // Иначе они могут конфликтовать с фоном или исчезать
            GL.Disable(EnableCap.DepthTest);

            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTexture"), 0);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 0); // Use 2D

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);

            GL.ActiveTexture(TextureUnit.Texture0);
            if (texture != null) texture.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), verts, BufferUsageHint.DynamicDraw);

            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }

        // Overload for TextureArray
        public void RenderQuadCustomVertsArray(float[] verts, TextureArray array, Vector3 color, float alpha)
        {
            uiShader.Bind();
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTextureArray"), 0);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 1); // Use Array

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);

            GL.ActiveTexture(TextureUnit.Texture0);
            array.Bind();

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), verts, BufferUsageHint.DynamicDraw);

            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }
        // Вставь этот метод в класс UIRenderer
        private void RenderArrowRotated(float x, float y, float w, float h, Texture texture)
        {
            uiShader.Bind();
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTexture"), 0); // Исправил имя униформы на uiTexture (как в RenderQuad)
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 0);

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), Vector3.One);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), 1.0f);

            GL.ActiveTexture(TextureUnit.Texture0);
            if (texture != null) texture.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            // Поворот UV на 90 градусов по часовой (Стрелка Вверх -> Стрелка Вправо)
            float[] verts = {
                x,     y,       0.0f, 1.0f, 0.0f, // TL (берет низ-лево текстуры)
                x + w, y,       0.0f, 0.0f, 0.0f, // TR (берет верх-лево текстуры)
                x + w, y + h,   1.0f, 0.0f, 0.0f, // BR (берет верх-право текстуры)
                x,     y + h,   1.0f, 1.0f, 0.0f  // BL (берет низ-право текстуры)
            };

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);

            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }
        public void RenderQuad(float x, float y, float w, float h, Texture texture, Vector3 color, float alpha, Vector2 tiling)
        {
            // Standard 2D quad, Z layer = 0
            float[] verts = {
                x,     y,       0.0f * tiling.X, 1.0f * tiling.Y, 0.0f,
                x + w, y,       1.0f * tiling.X, 1.0f * tiling.Y, 0.0f,
                x + w, y + h,   1.0f * tiling.X, 0.0f * tiling.Y, 0.0f,
                x,     y + h,   0.0f * tiling.X, 0.0f * tiling.Y, 0.0f
            };
            RenderQuadCustomVerts(verts, texture, color, alpha);
        }

        // --- МЕТОД ДЛЯ РИСОВАНИЯ КРУГОВ (ЖЕРНОВА) ---
        public void DrawCircle(float cx, float cy, float radius, Vector3 color, float alpha)
        {
            Prepare();
            // Рисуем круг горизонтальными линиями (как в UI редакторе)
            for (float dy = -radius; dy <= radius; dy += 2f)
            {
                float dx = radius * MathF.Sqrt(Math.Max(0, 1f - (dy * dy) / (radius * radius)));
                DrawRect(cx - dx, cy + dy, dx * 2, 2.5f, color, alpha);
            }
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

        public void DrawTexturedCircle(float cx, float cy, float radius, Texture tex, Vector3 color, float alpha, float rotation = 0f)
        {
            Prepare();
            uiShader.Bind();
            GL.Disable(EnableCap.DepthTest);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTexture"), 0);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 0);
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);

            GL.ActiveTexture(TextureUnit.Texture0);
            if (tex != null) tex.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            int segments = 32; // Качество круга
            float[] verts = new float[(segments + 2) * 5];

            verts[0] = cx; verts[1] = cy;
            verts[2] = 0.5f; verts[3] = 0.5f; verts[4] = 0.0f; // Центр текстуры

            for (int i = 0; i <= segments; i++)
            {
                float angle = i * MathF.PI * 2f / segments;
                float px = cx + MathF.Cos(angle) * radius;
                float py = cy + MathF.Sin(angle) * radius;

                // Вращение UV координат
                float uvX = 0.5f + MathF.Cos(angle - rotation) * 0.5f;
                float uvY = 0.5f + MathF.Sin(angle - rotation) * 0.5f;

                int idx = (i + 1) * 5;
                verts[idx] = px;
                verts[idx + 1] = py;
                verts[idx + 2] = uvX;
                verts[idx + 3] = uvY;
                verts[idx + 4] = 0.0f;
            }

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), verts, BufferUsageHint.DynamicDraw);

            GL.BindVertexArray(vao);
            GL.DrawArrays(PrimitiveType.TriangleFan, 0, segments + 2);
            GL.BindVertexArray(0);
        }
        public void RenderHearts(float currentHP, float maxHP, float screenW, float screenH)
        {
            float scale = 3.0f;
            float heartSize = 9 * scale;
            float padding = 2 * scale;

            // Размер хотбара (для центрирования относительно него)
            float hotbarWidth = 182 * scale;
            float hotbarHeight = 22 * scale;

            // Рассчитываем Y координату ОТ НИЗА ЭКРАНА
            // screenH - высота хотбара - отступ - высота сердец
            float heartsY = screenH - hotbarHeight - (10 * scale) - heartSize;

            // Центрируем сердца над хотбаром
            float startX = (screenW - hotbarWidth) / 2.0f;

            for (int i = 0; i < 10; i++)
            {
                float hpThreshold = (i * 2) + 1;
                Texture texToDraw = TexHeartEmpty;

                if (currentHP >= hpThreshold + 1) texToDraw = TexHeartFull;
                else if (currentHP >= hpThreshold) texToDraw = TexHeartHalf;

                RenderQuad(startX + (i * (heartSize + padding)), heartsY, heartSize, heartSize, texToDraw, Vector3.One, 1.0f, new Vector2(1, 1));
            }
        }


        // Найдите метод RenderIcon3D и замените его целиком на этот код:

        public void RenderIcon3D(float x, float y, float size, ItemStack stack, TextureArray array)
        {
            if (stack == null) return;

            Prepare();
            GL.Clear(ClearBufferMask.DepthBufferBit);
            GL.Enable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Lequal);
            GL.Disable(EnableCap.CullFace);

            Block block = EarthBound.World.Blocks.BlocksManager.GetBlock(stack.Type);

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();

            block.GenerateItemVertices(verts, uvs, colors);

            if (verts.Count == 0)
            {
                GL.Disable(EnableCap.DepthTest);
                return;
            }

            float cx = x + size / 2.0f;
            float cy = y + size / 2.0f;
            float scale = size * 0.45f;

            Matrix4 rotation;
            if (block.IsItem)
            {
                rotation = Matrix4.Identity;
                scale = size * 0.7f * block.UIScale;
            }
            else if (block.IsPlant)
            {
                rotation = Matrix4.Identity;
                scale = size * 0.6f * block.UIScale;
            }
            else
            {
                rotation = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(30)) *
                           Matrix4.CreateRotationY(MathHelper.DegreesToRadians(45));
                scale = size * 0.45f * block.UIScale;
            }

            float[] quadVerts = new float[20];

            for (int i = 0; i < verts.Count; i += 4)
            {
                for (int v = 0; v < 4; v++)
                {
                    Vector3 pos3 = verts[i + v];
                    Vector3 rotPos = Vector3.TransformPosition(pos3, rotation);

                    float screenX = cx + (rotPos.X * scale);
                    float screenY = cy - (rotPos.Y * scale);

                    // Dynamic Texture Swap for the Sack
                    int finalLayer = (int)uvs[i + v].Z;
                    if (stack.Type == BlockType.LEATHER_SACK && stack.Volume > 0)
                    {
                        finalLayer = EarthBound.World.TextureData.SackFlourLayer;
                    }

                    quadVerts[v * 5 + 0] = screenX;
                    quadVerts[v * 5 + 1] = screenY;
                    quadVerts[v * 5 + 2] = uvs[i + v].X;
                    quadVerts[v * 5 + 3] = uvs[i + v].Y;
                    quadVerts[v * 5 + 4] = finalLayer;
                }

                Vector3 tint = colors[i];
                RenderQuadCustomVertsArray(quadVerts, array, tint, 1.0f);
            }

            GL.Disable(EnableCap.DepthTest);
        }

        // Общий метод для отрисовки слота
        private void DrawSlot(float x, float y, float size, ItemStack stack, TextureArray array, TextRenderer tr, bool isHovered)
        {
            RenderQuad(x, y, size, size, TexSlot, Vector3.One, 1f, new Vector2(1, 1));
            if (isHovered) DrawRect(x, y, size, size, new Vector3(1, 1, 1), 0.2f);

            if (stack != null)
            {
                RenderIcon3D(x, y, size * 0.9f, stack, array);
                if (stack.Count > 1)
                {
                    tr.UpdateText(stack.Count.ToString());
                    tr.Render(x + 2, y + 2, 0.35f, projectionMatrix);
                }
            }
        }

        public void RenderInventory(InventorySystem inv, int selectedSlot, bool isOpen, TextRenderer tr, float sw, float sh, TextureArray array, int hoveredSlotType, int hoveredIndex)
        {
            float scale = 3.0f;
            float slotSize = 18 * scale;

            // --- 1. ХОТБАР (HUD) ---
            if (!isOpen)
            {
                float hudW = 182 * scale;
                float hudH = 22 * scale;

                // ФИКС МЫЛА И СЪЕЗЖАНИЯ: жестко кастуем в (int), чтобы привязать к пикселям!
                float hudX = (int)((sw - hudW) / 2.0f);
                float hudY = (int)(sh - hudH - (10 * scale));

                RenderQuad(hudX, hudY, hudW, hudH, TexHotbar, Vector3.One, 1f, new Vector2(1, 1));

                // Ставим выделение ТОЧНО ТУДА ЖЕ, где рисуется сам предмет (отступ 3).
                // Размер 16 идеально впишется во внутренний темный квадрат слота.
                float selX = hudX + (3 * scale) + (selectedSlot * 20 * scale);
                float selY = hudY + (3 * scale);
                float selSize = 16 * scale;

                DrawRect(selX, selY, selSize, selSize, new Vector3(1, 1, 1), 0.25f);

                for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
                {
                    ItemStack stack = inv.GetStack(i);
                    float ix = hudX + (3 * scale) + (i * 20 * scale);
                    float iy = hudY + (3 * scale);
                    if (stack != null)
                    {
                        RenderIcon3D(ix, iy, 16 * scale, stack, array);
                        if (stack.Count > 1) { tr.UpdateText(stack.Count.ToString()); tr.Render(ix, iy + (8 * scale), 0.5f, projectionMatrix); }
                    }
                }
                return;
            }

            // --- 2. БОЛЬШОЙ ИНВЕНТАРЬ ---
            DrawRect(0, 0, sw, sh, Vector3.Zero, 0.65f);

            float panelW = 176 * scale;
            float panelH = 166 * scale;
            float panelX = (sw - panelW) / 2;
            float panelY = (sh - panelH) / 2;

            RenderQuad(panelX, panelY, panelW, panelH, TexPanelBig, Vector3.One, 1f, new Vector2(1, 1));

            float gridStartX = panelX + (7 * scale);
            float gridStartY = panelY + (83 * scale);

            // Основной инвентарь
            for (int i = 9; i < 36; i++)
            {
                int r = (i - 9) / 9; int c = (i - 9) % 9;
                float sx = gridStartX + c * slotSize;
                float sy = gridStartY + r * slotSize;
                bool hover = (hoveredSlotType == 0 && hoveredIndex == i);
                DrawSlot(sx, sy, slotSize, inv.GetStack(i), array, tr, hover);
            }

            // Хотбар в инвентаре
            float invHbY = panelY + (141 * scale);
            for (int i = 0; i < 9; i++)
            {
                float sx = gridStartX + i * slotSize;
                bool hover = (hoveredSlotType == 0 && hoveredIndex == i);
                DrawSlot(sx, invHbY, slotSize, inv.GetStack(i), array, tr, hover);
            }

            // --- 3. КРАФТИНГ (2x2) ---

            // СДВИНУЛ ВЛЕВО: было 98, стало 30. Теперь это над левой частью инвентаря.
            float craftX = panelX + (30 * scale);
            float craftY = panelY + (18 * scale);

            tr.UpdateText("Crafting");
            tr.Render(craftX, craftY - (12 * scale), 0.4f, projectionMatrix);

            for (int y = 0; y < 2; y++)
            {
                for (int x = 0; x < 2; x++)
                {
                    int idx = y * 2 + x;
                    float sx = craftX + (x * slotSize);
                    float sy = craftY + (y * slotSize);
                    bool hover = (hoveredSlotType == 1 && hoveredIndex == idx);
                    DrawSlot(sx, sy, slotSize, inv.CraftingGrid[idx], array, tr, hover);
                }
            }

            // --- 4. СТРЕЛКА (ПОВЕРНУТАЯ) ---
            float arrowX = craftX + (2.5f * slotSize);
            float arrowY = craftY + (0.5f * slotSize);
            float arrowW = 15 * scale; // Меняем W и H местами, так как повернули
            float arrowH = 22 * scale;

            // Рендер стрелки вручную с поворотом UV на 90 градусов
            uiShader.Bind();
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTexture"), 0);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 0);
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), Vector3.One);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), 1.0f);
            GL.ActiveTexture(TextureUnit.Texture0);
            TexArrow.Bind();

            // Поворот: 0,0 берет 0,1 (низ лево текстуры) -> это верх лево на экране
            float[] arrowVerts = {
                arrowX,          arrowY,          0.0f, 1.0f, 0.0f,
                arrowX + arrowH, arrowY,          0.0f, 0.0f, 0.0f, // Используем H как ширину здесь
                arrowX + arrowH, arrowY + arrowW, 1.0f, 0.0f, 0.0f,
                arrowX,          arrowY + arrowW, 1.0f, 1.0f, 0.0f
            };
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, arrowVerts.Length * sizeof(float), arrowVerts);
            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);

            // --- 5. СЛОТ РЕЗУЛЬТАТА ---
            float resX = arrowX + (25 * scale); // Чуть правее стрелки
            float resY = arrowY + (2 * scale);  // Чуть ниже для центрирования (подбирал на глаз)

            bool hoverRes = (hoveredSlotType == 2);
            DrawSlot(resX, resY, slotSize, inv.CraftResult, array, tr, hoverRes);
        }

        public void RenderWorkbench(InventorySystem inv, TextRenderer tr, float sw, float sh, TextureArray array, int hoveredSlotType, int hoveredIndex)
        {
            float scale = 3.0f;
            float slotSize = 18 * scale;

            DrawRect(0, 0, sw, sh, Vector3.Zero, 0.65f);

            float panelW = 176 * scale;
            float panelH = 166 * scale;
            float panelX = (sw - panelW) / 2;
            float panelY = (sh - panelH) / 2;

            RenderQuad(panelX, panelY, panelW, panelH, TexPanelBig, Vector3.One, 1f, new Vector2(1, 1));

            // Инвентарь
            float gridStartX = panelX + (7 * scale);
            float gridStartY = panelY + (83 * scale);
            for (int i = 9; i < 36; i++)
            {
                int r = (i - 9) / 9; int c = (i - 9) % 9;
                float sx = gridStartX + c * slotSize;
                float sy = gridStartY + r * slotSize;
                bool hover = (hoveredSlotType == 0 && hoveredIndex == i);
                DrawSlot(sx, sy, slotSize, inv.GetStack(i), array, tr, hover);
            }
            float hbY = panelY + (141 * scale);
            for (int i = 0; i < 9; i++)
            {
                float sx = gridStartX + i * slotSize;
                bool hover = (hoveredSlotType == 0 && hoveredIndex == i);
                DrawSlot(sx, hbY, slotSize, inv.GetStack(i), array, tr, hover);
            }

            // --- 3x3 CRAFTING GRID ---
            // Сдвигаем влево, чтобы влезло с результатом
            float craftX = panelX + (30 * scale); // Было 20
            float craftY = panelY + (16 * scale);

            tr.UpdateText("Workbench");
            tr.Render(craftX, craftY - (12 * scale), 0.4f, projectionMatrix);

            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 3; x++)
                {
                    int idx = y * 3 + x;
                    float sx = craftX + (x * slotSize);
                    float sy = craftY + (y * slotSize);
                    bool hover = (hoveredSlotType == 1 && hoveredIndex == idx);
                    DrawSlot(sx, sy, slotSize, inv.CraftingGrid[idx], array, tr, hover);
                }
            }

            // Стрелка (Повернутая ВПРАВО)
            float arrowX = craftX + (3 * slotSize) + (10 * scale);
            float arrowY = craftY + (1.0f * slotSize); // По центру высоты 3х3 (примерно)
            RenderArrowRotated(arrowX, arrowY, 15 * scale, 22 * scale, TexArrow);

            // Результат
            float resX = arrowX + (25 * scale);
            float resY = arrowY - (2 * scale);
            bool hoverRes = (hoveredSlotType == 2);
            DrawSlot(resX, resY, slotSize, inv.CraftResult, array, tr, hoverRes);
        }
        public void RenderCheckbox(float x, float y, float size, bool isChecked, bool isHovered)
        {
            Prepare();
            // Внешняя рамка (серая если ховер, иначе темно-серая)
            Vector3 borderColor = isHovered ? new Vector3(0.5f) : new Vector3(0.3f);
            DrawRect(x, y, size, size, borderColor, 1.0f);

            // Внутренний фон (черный)
            float padding = 4.0f;
            DrawRect(x + padding, y + padding, size - padding * 2, size - padding * 2, new Vector3(0.1f), 1.0f);

            // Зеленая точка внутри, если включено
            if (isChecked)
            {
                float dotPad = 8.0f;
                DrawRect(x + dotPad, y + dotPad, size - dotPad * 2, size - dotPad * 2, new Vector3(0.2f, 0.8f, 0.2f), 1.0f);
            }
        }
        public void RenderSlider(float x, float y, float w, float h, float value, float min, float max, bool isHovered)
        {
            Prepare();

            // 1. Полоска (Track) - по центру высоты
            float trackHeight = 16.0f;
            float trackY = y + (h - trackHeight) / 2;
            RenderQuad(x, trackY, w, trackHeight, TexSliderTrack, Vector3.One, 1.0f, new Vector2(1, 1));

            // 2. Ручка (Handle)
            float t = (value - min) / (max - min);
            float handleW = 20.0f;
            float handleH = 40.0f;

            float handleX = x + (t * w) - (handleW / 2);
            float handleY = y + (h - handleH) / 2;

            Vector3 tint = isHovered ? new Vector3(1.1f, 1.1f, 1.1f) : Vector3.One;
            RenderQuad(handleX, handleY, handleW, handleH, TexSliderHandle, tint, 1.0f, new Vector2(1, 1));
        }
        public void RenderDraggedItem(ItemStack stack, float mx, float my, TextRenderer tr, TextureArray array)
        {
            if (stack == null) return;
            RenderIcon3D(mx - 20, my - 20, 40, stack, array);
            if (stack.Count > 1)
            {
                tr.UpdateText(stack.Count.ToString());
                tr.Render(mx, my, 0.4f, projectionMatrix);
            }
        }
        public void DrawTexturedCircleArray(float cx, float cy, float radius, TextureArray array, int layer, Vector3 color, float alpha, float rotation = 0f)
        {
            Prepare();
            uiShader.Bind();
            GL.Disable(EnableCap.DepthTest);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "uiTextureArray"), 0);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "useArray"), 1);
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);

            GL.ActiveTexture(TextureUnit.Texture0);
            array.Bind();

            int segments = 32;
            float[] verts = new float[(segments + 2) * 5];

            verts[0] = cx; verts[1] = cy;
            verts[2] = 0.5f; verts[3] = 0.5f; verts[4] = layer;

            for (int i = 0; i <= segments; i++)
            {
                float angle = i * MathF.PI * 2f / segments;
                float px = cx + MathF.Cos(angle) * radius;
                float py = cy + MathF.Sin(angle) * radius;

                float uvX = 0.5f + MathF.Cos(angle - rotation) * 0.5f;
                float uvY = 0.5f + MathF.Sin(angle - rotation) * 0.5f;

                int idx = (i + 1) * 5;
                verts[idx] = px; verts[idx + 1] = py;
                verts[idx + 2] = uvX; verts[idx + 3] = uvY; verts[idx + 4] = layer;
            }

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), verts, BufferUsageHint.DynamicDraw);

            GL.BindVertexArray(vao);
            GL.DrawArrays(PrimitiveType.TriangleFan, 0, segments + 2);
            GL.BindVertexArray(0);
        }

        public Matrix4 GetProjection() { return projectionMatrix; }
    }
}