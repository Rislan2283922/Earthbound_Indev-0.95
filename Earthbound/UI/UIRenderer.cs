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
            uiAtlas = new Texture("atlas.png");
            crosshairTexture = new Texture("crosshair.png");

            vao = new VAO();
            vao.Bind();

            VBO vboPos = new VBO(vertices); vao.LinkToVAO(0, 3, vboPos);
            VBO vboUV = new VBO(uvs); vao.LinkToVAO(1, 2, vboUV);
            IBO ibo = new IBO(indices);
            vao.Unbind();
        }

        public void RenderCrosshair()
        {
            // Отключаем тест глубины, чтобы прицел был всегда поверх всего
            GL.Disable(EnableCap.DepthTest);
            // Включаем смешивание (прозрачность)
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            uiShader.Bind();
            vao.Bind();

            // ВАЖНО: Активируем слот текстуры 0 перед биндом
            GL.ActiveTexture(TextureUnit.Texture0);
            crosshairTexture.Bind();

            // --- МАСШТАБ ПРИЦЕЛА ---
            // Было: 0.02f / 0.035f
            // Стало: 0.04f / 0.07f (в 2 раза больше). Если снова мелко — ставь 0.1f
            // 1.0f по Z, чтобы матрица была корректной
            Matrix4 model = Matrix4.CreateScale(0.04f, 0.07f, 1.0f);

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);

            // Сбрасываем тайлинг в 1,1 (иначе прицел может размножиться или исчезнуть)
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(1, 1));

            // Цвет (Белый = оригинальная текстура). Можно поставить (1, 0, 0) для теста (Красный)
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), new Vector3(1, 1, 1));

            // Рисуем квадрат
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // Возвращаем тест глубины обратно
            GL.Enable(EnableCap.DepthTest);
        }

        public void RenderLoadingScreen(float progress)
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            uiShader.Bind();
            vao.Bind();

            GL.ActiveTexture(TextureUnit.Texture0);
            uiAtlas.Bind();

            int locModel = GL.GetUniformLocation(uiShader.ID, "model");
            int locTiling = GL.GetUniformLocation(uiShader.ID, "tiling");
            int locColor = GL.GetUniformLocation(uiShader.ID, "colorTint");

            // 1. ФОН
            Matrix4 bgModel = Matrix4.Identity;
            GL.Uniform2(locTiling, new Vector2(16f, 9f));
            GL.Uniform3(locColor, new Vector3(0.4f, 0.4f, 0.4f));
            GL.UniformMatrix4(locModel, true, ref bgModel);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 2. ПОДЛОЖКА
            Matrix4 barBgModel = Matrix4.CreateScale(0.6f, 0.05f, 1f) * Matrix4.CreateTranslation(0f, -0.2f, 0f);
            GL.Uniform2(locTiling, new Vector2(1f, 1f));
            GL.Uniform3(locColor, new Vector3(0f, 0f, 0f));
            GL.UniformMatrix4(locModel, true, ref barBgModel);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 3. ПОЛОСКА
            float width = 0.59f * progress;
            Matrix4 barFgModel = Matrix4.CreateScale(width, 0.04f, 1f) * Matrix4.CreateTranslation(-0.59f + width, -0.2f, 0f);
            GL.Uniform3(locColor, new Vector3(0f, 1f, 0f));
            GL.UniformMatrix4(locModel, true, ref barFgModel);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            GL.Enable(EnableCap.DepthTest);
        }
    }
}