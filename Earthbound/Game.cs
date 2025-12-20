using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using System;
using System.Diagnostics;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    internal class Game : GameWindow
    {
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;

        bool isGameLoaded = false;
        Stopwatch loadTimer = new Stopwatch();

        int seed;
        double frameTime = 0;
        int fps = 0;
        int frames = 0;

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                ClientSize = new Vector2i(width, height),
                Title = "Earthbound",
                NumberOfSamples = 0,
            })
        {
            this.VSync = VSyncMode.Off;
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            // Консольный Дебаг
            seed = new Random().Next();
            Console.WriteLine($"[INIT] Game Starting... Seed: {seed}");
            loadTimer.Start();

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);

            // Включаем смешивание цветов (прозрачность воды и текста)
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            GL.ClearColor(0.5f, 0.7f, 1f, 1f); // Цвет неба

            shader = new ShaderProgram("Default.vert", "Default.frag");
            uiRenderer = new UIRenderer();
            textRenderer = new TextRenderer(Size.X, Size.Y);

            world = new WorldClass(seed);
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0)); // Спавним высоко

            CursorState = CursorState.Grabbed;
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            frameTime += args.Time;
            frames++;
            if (frameTime >= 1.0)
            {
                fps = frames;
                frames = 0;
                frameTime = 0;
                // Дублируем в заголовок окна
                Title = $"Earthbound | FPS: {fps} | Pos: {camera.position}";
            }

            if (!isGameLoaded)
            {
                // Генерируем спавн (радиус 6 чанков)
                bool finished = world.GenerateSpawnArea(6);

                if (finished)
                {
                    FindSafeSpawn();
                    world.BuildAllMeshes();
                    loadTimer.Stop();
                    isGameLoaded = true;

                    Console.WriteLine($"[LOADED] World generated in {loadTimer.Elapsed.TotalSeconds:F2} sec.");
                    Console.WriteLine($"[SPAWN] Position: {camera.position}");
                }
            }
            else
            {
                camera.Update(KeyboardState, MouseState, args, world);
                world.UpdateChunksAroundPlayer(camera.position, 8);
            }
        }

        private void FindSafeSpawn()
        {
            // Сканируем сверху вниз на координатах 0,0
            int x = 0, z = 0;
            for (int y = 200; y > 0; y--)
            {
                if (world.IsBlockSolid(x, y, z))
                {
                    // Нашли землю! Ставим игрока на 2 блока выше
                    camera.position = new Vector3(x + 0.5f, y + 2.5f, z + 0.5f);
                    return;
                }
            }
            // Если земли нет (океан?), ставим дефолт
            camera.position = new Vector3(0, 80, 0);
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (!isGameLoaded)
            {
                // Загрузочный экран
                float progress = world.GetLoadingProgress();

                // Рендер фона
                uiRenderer.RenderLoadingScreen(progress);

                // Рендер текста
                string loadText = $"Generating World... {(int)(progress * 100)}%";
                textRenderer.UpdateText(loadText);
                textRenderer.Render(new Vector2(0.2f, 0.45f), 0.8f);
            }
            else
            {
                // Рендер Мира
                shader.Bind();
                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 proj = camera.GetProjectionMatrix();

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);

                world.Render(shader);

                // Рендер UI (FPS и Координаты)
                string stats = $"FPS: {fps} | XYZ: {(int)camera.position.X} {(int)camera.position.Y} {(int)camera.position.Z} | Seed: {seed}";
                textRenderer.UpdateText(stats);
                textRenderer.Render(new Vector2(0.01f, 0.01f), 0.35f);
            }

            Context.SwapBuffers();
        }

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
            camera.UpdateSize(e.Width, e.Height);
        }
    }
}