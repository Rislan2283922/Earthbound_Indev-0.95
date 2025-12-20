using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI; // <-- Не забудь
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    internal class Game : GameWindow
    {
        // Engine
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;

        // Logic
        bool isGenerating = true;
        float loadProgress = 0f;

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                Size = new Vector2i(width, height),
                Title = "Earthbound" // <-- Имя окна
            })
        {
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            // Render Settings
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(CullFaceMode.Back);
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            // Init Systems
            shader = new ShaderProgram("Default.vert", "Default.frag");
            world = new WorldClass();
            uiRenderer = new UIRenderer();

            // Центрируем камеру в середине мира (6*16 = 96, середина ~48)
            camera = new Camera(Size.X, Size.Y, new Vector3(48, 80, 48));
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            if (isGenerating)
            {
                // Шаг генерации
                bool done = world.GenerateStep();

                // Считаем прогресс (0.0 - 1.0)
                // Первая половина (0-50%) - создание блоков
                // Вторая половина (50-100%) - построение мешей (сделаем сразу)
                loadProgress = (float)world.ChunksGenerated / world.TotalChunks;

                // Обновляем заголовок с процентами (раз нет рендера текста)
                Title = $"Earthbound - Generating World... {(int)(loadProgress * 100)}%";

                if (done)
                {
                    Title = "Earthbound - Building Meshes...";
                    world.BuildAllMeshes();

                    isGenerating = false;
                    CursorState = CursorState.Grabbed;
                    Title = "Earthbound";
                }
            }
            else
            {
                camera.Update(KeyboardState, MouseState, args);
            }
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (isGenerating)
            {
                // Рисуем загрузочный экран
                uiRenderer.RenderLoadingScreen(loadProgress);
            }
            else
            {
                // Рисуем мир
                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 proj = camera.GetProjectionMatrix();

                shader.Bind();
                int mLoc = GL.GetUniformLocation(shader.ID, "model");
                int vLoc = GL.GetUniformLocation(shader.ID, "view");
                int pLoc = GL.GetUniformLocation(shader.ID, "projection");

                GL.UniformMatrix4(mLoc, true, ref model);
                GL.UniformMatrix4(vLoc, true, ref view);
                GL.UniformMatrix4(pLoc, true, ref proj);

                world.Render(shader, camera);
            }

            Context.SwapBuffers();
        }

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
        }
    }
}