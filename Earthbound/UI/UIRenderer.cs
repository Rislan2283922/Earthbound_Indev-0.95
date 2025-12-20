using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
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

        // Textures
        public Texture TexButtonDefault;
        public Texture TexButtonHover;
        public Texture TexBackground;
        public Texture TexCrosshair;
        private int whiteTextureID;

        public UIRenderer(int width, int height)
        {
            // Initialize Shader
            uiShader = new ShaderProgram("UI.vert", "UI.frag");

            // Initial Projection (Screen Size)
            UpdateSize(width, height);

            // Load Textures
            TexButtonDefault = new Texture("UI/Buttons/btn_default.png");
            TexButtonHover = new Texture("UI/Buttons/btn_hover.png");
            TexBackground = new Texture("UI/Backgrounds/menu_bg.png");
            TexCrosshair = new Texture("UI/HUD/crosshair.png");

            // White Texture 1x1
            whiteTextureID = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);
            byte[] whitePixel = new byte[] { 255, 255, 255, 255 };
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, whitePixel);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);

            // === DYNAMIC BUFFER SETUP ===
            // We will update vertices every frame for every button
            vao = GL.GenVertexArray();
            vbo = GL.GenBuffer();
            ebo = GL.GenBuffer();

            GL.BindVertexArray(vao);

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            // Allocate empty space (4 vertices * 4 floats * 4 bytes)
            GL.BufferData(BufferTarget.ArrayBuffer, 4 * 4 * 4, IntPtr.Zero, BufferUsageHint.DynamicDraw);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            uint[] indices = { 0, 1, 2, 2, 3, 0 };
            GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * 4, indices, BufferUsageHint.StaticDraw);

            // Layout 0: Position (vec2)
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);

            // Layout 1: TexCoord (vec2)
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
            GL.EnableVertexAttribArray(1);

            GL.BindVertexArray(0);
        }

        public void UpdateSize(int width, int height)
        {
            // Create Orthographic Matrix: Top-Left is (0,0)
            projectionMatrix = Matrix4.CreateOrthographicOffCenter(0, width, height, 0, -1f, 1f);
        }

        private void RenderQuad(float x, float y, float w, float h, Texture texture, Vector3 color, float alpha, Vector2 tiling)
        {
            uiShader.Bind();

            // Set Projection
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "projection"), true, ref projectionMatrix);
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(uiShader.ID, "alpha"), alpha);
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), tiling); // Added tiling support

            // Bind Texture
            GL.ActiveTexture(TextureUnit.Texture0);
            if (texture != null) texture.Bind();
            else GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);

            // Update VBO with Pixel Coordinates
            // Order: Top-Left, Top-Right, Bottom-Right, Bottom-Left
            float[] vertices = {
                x,      y,      0.0f, 1.0f * tiling.Y, // BL in GL, but TL in Screen? 
                                                       // Let's stick to standard:
                                                       // 0: TL, 1: TR, 2: BR, 3: BL
                x + w,  y,      1.0f * tiling.X, 1.0f * tiling.Y, // Correct UVs need checking based on flip
                x + w,  y + h,  1.0f * tiling.X, 0.0f,
                x,      y + h,  0.0f, 0.0f
            };

            // Correct UV mapping for Top-Left Origin (stbi flipped)
            // If stbi_flip is ON: 0,0 is Bottom-Left.
            // Screen 0,0 is Top-Left.
            // Vertices:
            // 0 (TL): x, y      -> UV (0, 1)
            // 1 (TR): x+w, y    -> UV (1, 1)
            // 2 (BR): x+w, y+h  -> UV (1, 0)
            // 3 (BL): x, y+h    -> UV (0, 0)

            float[] verts = {
                x,     y,       0.0f * tiling.X, 1.0f * tiling.Y, // TL
                x + w, y,       1.0f * tiling.X, 1.0f * tiling.Y, // TR
                x + w, y + h,   1.0f * tiling.X, 0.0f * tiling.Y, // BR
                x,     y + h,   0.0f * tiling.X, 0.0f * tiling.Y  // BL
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
            // Tiling factor based on size
            RenderQuad(0, 0, screenW, screenH, TexBackground, new Vector3(0.5f), 1.0f, new Vector2(screenW / 64f, screenH / 64f));
        }

        public void RenderCrosshair(float screenW, float screenH)
        {
            Prepare();
            float size = 32f; // Pixel size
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

            // Background
            DrawRect(x, y, barW, barH, Vector3.Zero, 1.0f);

            // Progress
            DrawRect(x, y, barW * progress, barH, new Vector3(0, 1, 0), 1.0f);

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
        }

        // Helper to pass matrix to TextRenderer
        public Matrix4 GetProjection() { return projectionMatrix; }
    }
}