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

        private void RenderQuad(float x, float y, float w, float h, Texture texture, Vector3 color, float alpha, Vector2 tiling)
        {
            uiShader.Bind();

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), tiling);

            GL.ActiveTexture(TextureUnit.Texture0);
            if (texture != null) texture.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            float[] verts = {
                x,     y,       0.0f * tiling.X, 1.0f * tiling.Y,
                x + w, y,       1.0f * tiling.X, 1.0f * tiling.Y,
                x + w, y + h,   1.0f * tiling.X, 0.0f * tiling.Y,
                x,     y + h,   0.0f * tiling.X, 0.0f * tiling.Y
            };

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);

            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }

        public void Prepare()
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.CullFace);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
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
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
        }

        public void DrawRect(float x, float y, float w, float h, Vector3 color, float alpha)
        {
            RenderQuad(x, y, w, h, null, color, alpha, new Vector2(1, 1));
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
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
        }

        public void RenderIcon(float x, float y, float size, BlockType type)
        {
            Prepare();
            Vector2 uv = BlockStats.GetIconUV(type);
            float step = 1f / 16f;

            uiShader.Bind();
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), false, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), Vector3.One);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), 1.0f);
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(1, 1));

            TexAtlas.Bind();

            float u0 = uv.X;
            float v0 = uv.Y;
            float u1 = uv.X + step;
            float v1 = uv.Y + step;

            float[] verts = {
                x,        y,        u0, v1,
                x + size, y,        u1, v1,
                x + size, y + size, u1, v0,
                x,        y + size, u0, v0
            };

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, verts.Length * sizeof(float), verts);
            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.BindVertexArray(0);
        }

        public void RenderInventory(InventorySystem inv, int selectedSlot, bool showBigInv, TextRenderer textRenderer, float screenW, float screenH)
        {
            float scale = 3.0f;

            float hbW = 182 * scale * 0.5f;
            float hbH = 22 * scale * 0.5f;
            float hbX = (screenW - hbW) / 2;
            float hbY = screenH - hbH - 10;

            RenderQuad(hbX, hbY, hbW, hbH, TexHotbar, Vector3.One, 1f, new Vector2(1, 1));

            float slotSize = 20 * scale * 0.5f;
            float selX = hbX + (selectedSlot * slotSize) - 3;
            DrawRect(selX, hbY, slotSize + 2, hbH, new Vector3(1, 1, 1), 0.3f);

            for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
            {
                ItemStack stack = inv.GetStack(i);
                if (stack != null)
                {
                    float ix = hbX + 3 + (i * 20 * scale * 0.5f);
                    float iy = hbY + 3;
                    RenderIcon(ix, iy, 16 * scale * 0.5f, stack.Type);

                    if (stack.Count > 1)
                    {
                        textRenderer.UpdateText(stack.Count.ToString());
                        textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                    }
                }
            }

            if (showBigInv)
            {
                DrawRect(0, 0, screenW, screenH, Vector3.Zero, 0.5f);

                float invW = 176 * scale * 0.7f;
                float invH = 166 * scale * 0.7f;
                float invX = (screenW - invW) / 2;
                float invY = (screenH - invH) / 2;

                RenderQuad(invX, invY, invW, invH, TexInventoryGrid, Vector3.One, 1f, new Vector2(1, 1));

                float startGridX = invX + 15;
                float startGridY = invY + 35;
                float cellSize = 18 * scale * 0.7f;

                for (int i = InventorySystem.HOTBAR_SIZE; i < InventorySystem.TOTAL_SIZE; i++)
                {
                    int gridIndex = i - InventorySystem.HOTBAR_SIZE;
                    int row = gridIndex / 9; // Grid is 9 wide in standard MC, texture is 8x6?
                                             // Assuming grid texture is standard MC layout which is 9 columns.
                                             // If texture is actually 8x6 slots visually, logic changes.
                                             // Sticking to 8 columns based on filename 8x6.

                    int col = gridIndex % 8;
                    row = gridIndex / 8;

                    float ix = startGridX + (col * cellSize);
                    float iy = startGridY + (row * cellSize);

                    ItemStack stack = inv.GetStack(i);
                    if (stack != null)
                    {
                        RenderIcon(ix, iy, cellSize * 0.8f, stack.Type);
                        if (stack.Count > 1)
                        {
                            textRenderer.UpdateText(stack.Count.ToString());
                            textRenderer.Render(ix, iy, 0.3f, projectionMatrix);
                        }
                    }
                }
            }
        }

        public Matrix4 GetProjection() { return projectionMatrix; }
    }
}