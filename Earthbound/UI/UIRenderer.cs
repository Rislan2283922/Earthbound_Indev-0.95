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

        public UIRenderer()
        {
            // Квадрат на весь экран (от -1 до 1)
            List<Vector3> vertices = new List<Vector3>()
            {
                new Vector3(-1f, 1f, 0f), // TL
                new Vector3(1f, 1f, 0f),  // TR
                new Vector3(1f, -1f, 0f), // BR
                new Vector3(-1f, -1f, 0f) // BL
            };

            List<Vector2> uvs = new List<Vector2>()
            {
                new Vector2(0, 1),
                new Vector2(1, 1),
                new Vector2(1, 0),
                new Vector2(0, 0)
            };

            List<uint> indices = new List<uint> { 0, 1, 2, 2, 3, 0 };

            uiShader = new ShaderProgram("UI.vert", "UI.frag");
            uiAtlas = new Texture("atlas.png"); // Используем тот же атлас

            vao = new VAO();
            vao.Bind();

            VBO vboPos = new VBO(vertices);
            vao.LinkToVAO(0, 3, vboPos);

            VBO vboUV = new VBO(uvs);
            vao.LinkToVAO(1, 2, vboUV);

            IBO ibo = new IBO(indices);
            vao.Unbind();
        }

        public void RenderLoadingScreen(float progress)
        {
            GL.Disable(EnableCap.DepthTest); // UI рисуем поверх всего
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Disable(EnableCap.DepthTest);

            uiShader.Bind();
            vao.Bind();
            uiAtlas.Bind();

            // 1. ФОН (Тайлинг блоков грязи)
            // Достаем uniform локации
            int locModel = GL.GetUniformLocation(uiShader.ID, "model");
            int locTiling = GL.GetUniformLocation(uiShader.ID, "tiling");
            int locColor = GL.GetUniformLocation(uiShader.ID, "colorTint");

            Matrix4 bgModel = Matrix4.Identity;

            // Чтобы фон был из мелких блоков, ставим тайлинг, например, 16x10
            GL.Uniform2(locTiling, new Vector2(16f, 9f));
            GL.Uniform3(locColor, new Vector3(0.4f, 0.4f, 0.4f)); // Чуть затемним фон
            GL.UniformMatrix4(locModel, true, ref bgModel);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 2. ПОДЛОЖКА ПОЛОСКИ (Черная)
            Matrix4 barBgModel = Matrix4.CreateScale(0.6f, 0.05f, 1f) * Matrix4.CreateTranslation(0f, -0.2f, 0f);

            GL.Uniform2(locTiling, new Vector2(1f, 1f)); // Без тайлинга
            GL.Uniform3(locColor, new Vector3(0f, 0f, 0f)); // Черный цвет
            GL.UniformMatrix4(locModel, true, ref barBgModel);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 3. САМА ПОЛОСКА (Зеленая)
            // Скейлим по X в зависимости от прогресса
            float width = 0.59f * progress; // Чуть меньше подложки
            Matrix4 barFgModel = Matrix4.CreateScale(width, 0.04f, 1f) * Matrix4.CreateTranslation(-0.59f + width, -0.2f, 0f);

            GL.Uniform3(locColor, new Vector3(0f, 1f, 0f)); // Зеленый
            GL.UniformMatrix4(locModel, true, ref barFgModel);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            GL.Enable(EnableCap.DepthTest);
        }
    }
}