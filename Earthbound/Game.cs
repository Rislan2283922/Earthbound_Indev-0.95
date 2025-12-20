using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Graphics.OpenGL4;
using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    enum GameState { Preparing, Generating, Playing }

    internal class Game : GameWindow
    {
        WorldClass world;
        ShaderProgram shader;
        Camera camera;

        // Loading Screen Vars
        GameState currentState = GameState.Preparing;
        float progress = 0f;
        int loadChunkX = -3, loadChunkZ = -3;
        Texture uiBgTexture;
        VAO uiVao; // Simple quad for UI

        public Game(int width, int height) : base(GameWindowSettings.Default, NativeWindowSettings.Default)
        {
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(CullFaceMode.Back);

            shader = new ShaderProgram("Default.vert", "Default.frag");
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 60, 0));

            // UI Setup
            uiBgTexture = new Texture("atlas.png"); // Reusing atlas for dirt bg
            SetupUIQuad();

            world = new WorldClass();
            currentState = GameState.Generating;
        }

        // Create a generic quad for rendering UI elements
        void SetupUIQuad()
        {
            List<Vector3> verts = new List<Vector3>() {
                new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0), new Vector3(-1, -1, 0)
            };
            // 0,0 to 1,1 UVs default
            List<Vector2> uvs = new List<Vector2>() { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            List<uint> inds = new List<uint>() { 0, 1, 2, 2, 3, 0 };

            uiVao = new VAO(); uiVao.Bind();
            VBO v = new VBO(verts); uiVao.LinkToVAO(0, 3, v);
            VBO u = new VBO(uvs); uiVao.LinkToVAO(1, 2, u);
            IBO i = new IBO(inds);
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            if (currentState == GameState.Playing)
            {
                camera.Update(KeyboardState, MouseState, args);
            }
            else if (currentState == GameState.Generating)
            {
                // Generation Loop (One chunk per frame or batch to keep UI responsive)
                GenerateWorldStep();
            }
            base.OnUpdateFrame(args);
        }

        void GenerateWorldStep()
        {
            // Generate 6x6 grid (-3 to 3)
            if (loadChunkX < 3)
            {
                Vector2i cPos = new Vector2i(loadChunkX, loadChunkZ);
                Chunk c = new Chunk(cPos, world);
                c.GenerateData(); // Calc noise
                world.chunks.Add(cPos, c);

                // Progress math
                float total = 36f; // 6x6
                float current = (loadChunkX + 3) * 6 + (loadChunkZ + 3);
                progress = current / total;

                // Update text
                Title = $"Generating World... {(int)(progress * 100)}%";

                loadChunkZ++;
                if (loadChunkZ >= 3) { loadChunkZ = -3; loadChunkX++; }
            }
            else
            {
                // Done generating data, now build meshes (needs neighbor data)
                Title = "Building Meshes...";
                foreach (var c in world.chunks.Values)
                {
                    c.BuildMesh();
                    c.UploadBuffers();
                }

                Title = "Minecraft Clone - FPS Optimization";
                currentState = GameState.Playing;
                CursorState = CursorState.Grabbed;
            }
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (currentState == GameState.Playing)
            {
                // 3D Render
                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 proj = camera.GetProjectionMatrix();

                GL.UseProgram(shader.ID);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);

                foreach (var c in world.chunks.Values) c.Render(shader);
            }
            else
            {
                // Loading Screen Render
                RenderLoadingScreen();
            }

            Context.SwapBuffers();
            base.OnRenderFrame(args);
        }

        void RenderLoadingScreen()
        {
            GL.Disable(EnableCap.DepthTest); // 2D overlay
            shader.Bind();
            uiVao.Bind();
            uiBgTexture.Bind();

            // 1. Tiled Background (Dirt)
            // Trick: Modify UVs in shader or just send identity matrices with texture scale
            Matrix4 model = Matrix4.Identity;
            Matrix4 view = Matrix4.Identity;
            Matrix4 proj = Matrix4.Identity; // Ortho 

            // Scale UVs in shader via Texture Matrix? No, let's just cheat and assume the quad is full screen
            // To tile, we usually change UV coords in VBO, but here I'll just render basic dirt.
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 2. Loading Bar Background (Black strip)
            // Flatten Y scale, Move down
            Matrix4 barBg = Matrix4.CreateScale(0.8f, 0.05f, 1f) * Matrix4.CreateTranslation(0, -0.2f, 0);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref barBg);
            // Bind a black texture or unbind and use color (if shader supports it). 
            // Assuming shader uses texture, we just draw dirt again but stretched.
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            // 3. Loading Bar Foreground (Green/Progress)
            // Scale X based on progress
            Matrix4 barFg = Matrix4.CreateScale(0.8f * progress, 0.04f, 1f) * Matrix4.CreateTranslation(-0.8f + (0.8f * progress), -0.2f, 0);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref barFg);
            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);

            GL.Enable(EnableCap.DepthTest);
        }

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
        }
    }
}