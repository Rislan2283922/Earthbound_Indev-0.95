using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.Graphics
{
    internal class WeatherRenderer
    {
        private VAO vao;
        private VBO vbo;
        private int rainVertexCount = 0;
        private int snowVertexCount = 0;

        public Texture TexRain;
        public Texture TexSnow;

        private Vector2i lastPlayerGrid = new Vector2i(int.MaxValue, int.MaxValue);
        private int forceUpdateTimer = 0;

        private List<float> rainVerts = new List<float>();
        private List<float> snowVerts = new List<float>();
        private Random rnd = new Random();

        public WeatherRenderer()
        {
            vao = new VAO();
            vao.Bind();
            vbo = new VBO(new List<Vector2>()); // Placeholder, will be overwritten

            // 7 floats per vertex: 3 Pos, 2 UV, 1 Alpha, 1 RandomSeed
            int stride = 7 * sizeof(float);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
            GL.EnableVertexAttribArray(0);

            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
            GL.EnableVertexAttribArray(1);

            GL.VertexAttribPointer(2, 1, VertexAttribPointerType.Float, false, stride, 5 * sizeof(float));
            GL.EnableVertexAttribArray(2);

            // New attribute for Random Seed
            GL.VertexAttribPointer(3, 1, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
            GL.EnableVertexAttribArray(3);

            vao.Unbind();

            TexRain = new Texture("textures/environment/rain.png");
            TexSnow = new Texture("textures/environment/snow.png");
        }

        public void UpdateMesh(WorldClass world, Vector3 playerPos)
        {
            Vector2i currentGrid = new Vector2i((int)MathF.Floor(playerPos.X), (int)MathF.Floor(playerPos.Z));

            forceUpdateTimer++;
            // Rebuild mesh when player moves OR periodically to spawn weather while standing still
            if (currentGrid == lastPlayerGrid && forceUpdateTimer < 30) return;

            lastPlayerGrid = currentGrid;
            forceUpdateTimer = 0;

            rainVerts.Clear();
            snowVerts.Clear();

            int radius = 24;
            float cloudHeight = 140.0f;

            for (int x = -radius; x <= radius; x++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    // Organic distribution: 30 percent chance to spawn a weather column here
                    if (rnd.NextDouble() > 0.3) continue;

                    int wx = currentGrid.X + x;
                    int wz = currentGrid.Y + z;

                    int groundY = world.GetHighestSolidBlockY(wx, wz);
                    if (groundY >= cloudHeight || groundY < playerPos.Y - 40.0f) continue;

                    float renderTopY = MathF.Min(cloudHeight, playerPos.Y + 45.0f);
                    if (renderTopY <= groundY) continue;

                    float vLen = (renderTopY - groundY) / 4.0f;
                    float temp = world.Generator.GetTemperature(wx, wz);
                    bool isSnow = temp < 0.35f;

                    // Generate a random seed for this specific column to desync animations in the shader
                    float randSeed = (float)rnd.NextDouble();

                    if (isSnow)
                    {
                        AddWeatherCross(snowVerts, wx - 0.5f, groundY, wz - 0.5f, wx + 0.5f, renderTopY, wz + 0.5f, vLen, randSeed);
                    }
                    else
                    {
                        AddWeatherCross(rainVerts, wx - 0.5f, groundY, wz - 0.5f, wx + 0.5f, renderTopY, wz + 0.5f, vLen, randSeed);
                    }
                }
            }

            rainVertexCount = rainVerts.Count / 7;
            snowVertexCount = snowVerts.Count / 7;

            List<float> allVerts = new List<float>(rainVerts);
            allVerts.AddRange(snowVerts);

            if (allVerts.Count > 0)
            {
                vao.Bind();
                GL.BindBuffer(BufferTarget.ArrayBuffer, vbo.ID);
                GL.BufferData(BufferTarget.ArrayBuffer, allVerts.Count * sizeof(float), allVerts.ToArray(), BufferUsageHint.DynamicDraw);
                vao.Unbind();
            }
        }

        private void AddWeatherCross(List<float> verts, float x1, float yBot, float z1, float x2, float yTop, float z2, float vLen, float randSeed)
        {
            // First plane
            AddQuad(verts, x1, yBot, z1, x2, yTop, z2, vLen, randSeed);
            // Second plane
            AddQuad(verts, x1, yBot, z2, x2, yTop, z1, vLen, randSeed);
        }

        private void AddQuad(List<float> verts, float x1, float yBot, float z1, float x2, float yTop, float z2, float vLen, float randSeed)
        {
            // Format: X, Y, Z, U, V, Alpha, RandomSeed
            // Set bottom alpha to 0.4f so it doesn't instantly disappear at eye level
            verts.AddRange(new float[] { x1, yBot, z1, 0, vLen, 0.4f, randSeed });
            verts.AddRange(new float[] { x2, yBot, z2, 1, vLen, 0.4f, randSeed });
            verts.AddRange(new float[   ] { x2, yTop, z2, 1, 0, 1.0f, randSeed });

            verts.AddRange(new float[] { x2, yTop, z2, 1, 0, 1.0f, randSeed });
            verts.AddRange(new float[] { x1, yTop, z1, 0, 0, 1.0f, randSeed });
            verts.AddRange(new float[] { x1, yBot, z1, 0, vLen, 0.4f, randSeed });
        }

        public void Render(ShaderProgram shader, Camera cam, WorldTime time, float realTime)
        {
            if (time.RainIntensity <= 0.01f) return;

            shader.Bind();
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Disable(EnableCap.CullFace);

            Matrix4 view = cam.GetViewMatrix();
            Matrix4 proj = cam.GetProjectionMatrix();

            // FIXED: Matrices must be transposed for OpenTK
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);

            GL.Uniform1(GL.GetUniformLocation(shader.ID, "weatherTexture"), 0);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "time"), realTime);
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), time.GlobalLight);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "weatherIntensity"), time.RainIntensity);

            vao.Bind();

            if (rainVertexCount > 0)
            {
                TexRain.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 5.0f); // Fast rain
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(0.6f, 0.7f, 1.0f));
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "isSnow"), 0);
                GL.DrawArrays(PrimitiveType.Triangles, 0, rainVertexCount);
            }

            if (snowVertexCount > 0)
            {
                TexSnow.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 0.6f); // Slow falling snow
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(1.0f, 1.0f, 1.0f));
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "isSnow"), 1);
                GL.DrawArrays(PrimitiveType.Triangles, rainVertexCount, snowVertexCount);
            }

            vao.Unbind();
            GL.Enable(EnableCap.CullFace);
        }
    }
}