using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.UI
{
    internal class UIRenderer
    {
        private VAO vao;
        private ShaderProgram uiShader;
        private Texture uiAtlas;
        private Texture crosshairTexture;
        private int whiteTextureID; // NEW: Single white pixel texture

        public UIRenderer()
        {
            // Full screen quad
            List<Vector3> vertices = new List<Vector3>()
            {
                new Vector3(-1f, 1f, 0f), new Vector3(1f, 1f, 0f),
                new Vector3(1f, -1f, 0f), new Vector3(-1f, -1f, 0f)
            };

            List<Vector2> uvs = new List<Vector2>()
            {
                new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(1, 0), new Vector2(0, 0)
            };

            List<uint> indices = new List<uint> { 0, 1, 2, 2, 3, 0 };

            uiShader = new ShaderProgram("UI.vert", "UI.frag");
            uiAtlas = new Texture("atlas.png");
            crosshairTexture = new Texture("crosshair.png");

            // --- CREATE WHITE TEXTURE ---
            // This is crucial for drawing solid color buttons
            whiteTextureID = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, whiteTextureID);
            byte[] whitePixel = new byte[] { 255, 255, 255, 255 };
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, whitePixel);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
            GL.BindTexture(TextureTarget.Texture2D, 0);
            // ----------------------------

            vao = new VAO();
            vao.Bind();
            VBO vboPos = new VBO(vertices); vao.LinkToVAO(0, 3, vboPos);
            VBO vboUV = new VBO(uvs); vao.LinkToVAO(1, 2, vboUV);
            IBO ibo = new IBO(indices);
            vao.Unbind();
        }

        public void Prepare()
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            uiShader.Bind();
            vao.Bind();
        }

        // Draws a solid color rectangle (Button, Panel)
        public void DrawRect(float x, float y, float w, float h, Vector3 color, float alpha = 1.0f)
        {
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, whiteTextureID); // Use WHITE texture

            Matrix4 model = Matrix4.CreateScale(w, h, 1f) * Matrix4.CreateTranslation(x, y, 0f);

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(1, 1));
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
        }

        // Draws the Dirt Background
        public void DrawTiledBackground(float aspectRatio)
        {
            GL.ActiveTexture(TextureUnit.Texture0);
            uiAtlas.Bind(); // Use ATLAS for dirt texture

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);

            // Tiling settings
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(16f * aspectRatio, 16f));
            // Darken the background
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), new Vector3(0.5f, 0.5f, 0.5f));

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
        }

        public void RenderCrosshair()
        {
            Prepare();
            GL.ActiveTexture(TextureUnit.Texture0);
            crosshairTexture.Bind();

            Matrix4 model = Matrix4.CreateScale(0.04f, 0.07f, 1.0f);
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(1, 1));
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), Vector3.One);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.Enable(EnableCap.DepthTest);
        }

        public void RenderLoadingBar(float progress)
        {
            Prepare();
            // Background
            DrawRect(0f, -0.2f, 0.6f, 0.05f, new Vector3(0f, 0f, 0f));
            // Bar
            float width = 0.59f * progress;
            float xOffset = -0.59f + width;
            DrawRect(xOffset, -0.2f, width, 0.04f, new Vector3(0f, 1f, 0f));
            GL.Enable(EnableCap.DepthTest);
        }
    }
}