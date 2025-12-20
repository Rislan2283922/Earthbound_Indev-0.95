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

        int fps = 0;
        int frames = 0;
        double frameTime = 0;

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                ClientSize = new Vector2i(width, height),
                Title = "Earthbound",
                NumberOfSamples = 0
            })
        {
            VSync = VSyncMode.Off;
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            // Инициализация
            seed = new Random().Next();
            Console.WriteLine($"[INIT] Starting game | Seed: {seed}");
            loadTimer.Start();

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            // Цвет неба (будет меняться динамически)
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            shader = new ShaderProgram("Default.vert", "Default.frag");
            uiRenderer = new UIRenderer();
            textRenderer = new TextRenderer(Size.X, Size.Y);

            world = new WorldClass(seed);
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 120, 0));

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
                Title = $"Earthbound | FPS: {fps} | Pos: {camera.position}";
            }

            if (!isGameLoaded)
            {
                // Генерация спавна (радиус 6 чанков)
                if (world.GenerateSpawnArea(6))
                {
                    FindSafeSpawn();
                    world.BuildAllMeshes();

                    loadTimer.Stop();
                    isGameLoaded = true;

                    Console.WriteLine($"[LOADED] World generated in {loadTimer.Elapsed.TotalSeconds:F2}s");
                    Console.WriteLine($"[SPAWN] {camera.position}");
                }
            }
            else
            {
                camera.Update(KeyboardState, MouseState, args, world);
                world.UpdateChunksAroundPlayer(camera.position, 8); // Дистанция прорисовки
            }
        }

        private void FindSafeSpawn()
        {
            int x = 0, z = 0;
            // Ищем землю сверху вниз
            for (int y = 200; y > 1; y--)
            {
                if (world.IsBlockSolid(x, y, z))
                {
                    camera.position = new Vector3(x + 0.5f, y + 2.5f, z + 0.5f);
                    return;
                }
            }
            // Дефолт, если не нашли землю
            camera.position = new Vector3(0, 80, 0);
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (!isGameLoaded)
            {
                // Загрузочный экран
                float progress = world.GetLoadingProgress();
                uiRenderer.RenderLoadingScreen(progress);

                textRenderer.UpdateText($"Generating World... {(int)(progress * 100)}%");
                textRenderer.Render(new Vector2(0.25f, 0.45f), 0.7f);

                Context.SwapBuffers();
                return;
            }

            // Проверка: под водой или нет
            bool isUnderwater = world.IsWater(
                camera.position.X,
                camera.position.Y + 1.6f, // Уровень глаз
                camera.position.Z
            );

            // Меняем цвет фона (синий туман под водой)
            if (isUnderwater)
                GL.ClearColor(0.0f, 0.1f, 0.4f, 1.0f);
            else
                GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f);

            shader.Bind();

            // Параметры тумана для шейдера
            Vector3 fogColor = isUnderwater
                ? new Vector3(0.0f, 0.1f, 0.4f)
                : new Vector3(0.5f, 0.7f, 1.0f);

            float fogDensity = isUnderwater ? 0.15f : 0.007f;

            GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), fogColor);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), fogDensity);

            Matrix4 model = Matrix4.Identity;
            Matrix4 view = camera.GetViewMatrix();
            Matrix4 projection = camera.GetProjectionMatrix();

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

            // ===== ОБНОВЛЁННЫЙ РЕНДЕР МИРА =====

            // 1. Непрозрачные блоки (Земля, Камень)
            GL.Disable(EnableCap.Blend); // Для оптимизации и корректного Z-буфера
            world.RenderSolid(shader);

            // 2. Прозрачные блоки (Вода) - рисуем поверх
            GL.Enable(EnableCap.Blend);
            world.RenderTransparent(shader);

            // ===================================

            // ===== РЕНДЕР UI (ПРИЦЕЛ) =====
            uiRenderer.RenderCrosshair();

            // Текст (FPS и координаты)
            string stats =
                $"FPS: {fps}\n" +
                $"XYZ: {(int)camera.position.X} {(int)camera.position.Y} {(int)camera.position.Z}\n" +
                $"Seed: {seed}";

            textRenderer.UpdateText(stats);
            textRenderer.Render(new Vector2(0.01f, 0.01f), 0.35f);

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