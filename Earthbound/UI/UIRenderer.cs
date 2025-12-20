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
        private Texture buttonTexture; // Для кнопок можно использовать белую текстуру 1x1

        public UIRenderer()
        {
            // Квадрат на весь экран (базовый mesh)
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

            // Используем атлас как текстуру кнопок (берем белый участок или просто атлас)
            // Но лучше загрузить отдельный белый пиксель или использовать тот же атлас
            // Для простоты будем использовать атлас и tint
            buttonTexture = uiAtlas;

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

        // Рендер цветного прямоугольника (Кнопки, Панели)
        public void DrawRect(float x, float y, float w, float h, Vector3 color, float alpha = 1.0f)
        {
            // Используем атлас, но ставим тайлинг 0,0, чтобы шейдер растянул UV (берем просто цвет)
            // Или используем белую часть атласа. Для простоты отключим текстурирование шейдером (хитрость с tiling)

            GL.ActiveTexture(TextureUnit.Texture0);
            buttonTexture.Bind(); // Биндим атлас

            // Преобразование координат (из 0..1280 в -1..1 NDC)
            // Но проще работать в нормализованных координатах 0..1 или -1..1
            // Этот метод принимает координаты -1..1 (NDC)

            Matrix4 model = Matrix4.CreateScale(w, h, 1f) * Matrix4.CreateTranslation(x, y, 0f);

            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);
            // Ставим Tiling 0,0 чтобы шейдер использовал UV (0..1) для всей текстуры, 
            // но поскольку мы красим цветом, нам нужен просто белый пиксель. 
            // Допустим, весь атлас смешается. 
            // ЛУЧШЕЕ РЕШЕНИЕ: В шейдере colorTint.
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(0.0f, 0.0f));
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), color);

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
        }

        // Фон из грязи
        public void DrawTiledBackground(float aspectRatio)
        {
            GL.ActiveTexture(TextureUnit.Texture0);
            uiAtlas.Bind();

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(uiShader.ID, "model"), true, ref model);

            // Тайлинг побольше, чтобы текстура грязи повторялась
            GL.Uniform2(GL.GetUniformLocation(uiShader.ID, "tiling"), new Vector2(16f * aspectRatio, 16f));
            // Темноватый цвет для фона
            GL.Uniform3(GL.GetUniformLocation(uiShader.ID, "colorTint"), new Vector3(0.5f, 0.5f, 0.5f));

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
        }

        // Рендер прицела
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
            // Подложка
            DrawRect(0f, -0.2f, 0.6f, 0.05f, new Vector3(0f, 0f, 0f));
            // Полоска
            float width = 0.59f * progress;
            // Сдвиг влево чтобы росло слева направо
            float xOffset = -0.59f + width;
            DrawRect(xOffset, -0.2f, width, 0.04f, new Vector3(0f, 1f, 0f));
            GL.Enable(EnableCap.DepthTest);
        }
    }
}