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

        private List<float> rainVerts = new List<float>();
        private List<float> snowVerts = new List<float>();

        public WeatherRenderer()
        {
            vao = new VAO();
            vao.Bind();
            vbo = new VBO(new List<Vector2>());

            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 5 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 5 * sizeof(float), 3 * sizeof(float));
            GL.EnableVertexAttribArray(1);
            vao.Unbind();

            TexRain = new Texture("textures/environment/rain.png");
            TexSnow = new Texture("textures/environment/snow.png");
        }

        public void UpdateMesh(WorldClass world, Vector3 playerPos)
        {
            Vector2i currentGrid = new Vector2i((int)MathF.Floor(playerPos.X), (int)MathF.Floor(playerPos.Z));

            if (currentGrid == lastPlayerGrid) return;
            lastPlayerGrid = currentGrid;

            rainVerts.Clear();
            snowVerts.Clear();

            int radius = 16; // Increased radius for better immersion
            float cloudHeight = 140.0f; // Render from clouds downward

            for (int x = -radius; x <= radius; x += 2)
            {
                for (int z = -radius; z <= radius; z += 2)
                {
                    if ((x + z) % 3 == 0) continue; // Pseudo-random pattern

                    int wx = currentGrid.X + x;
                    int wz = currentGrid.Y + z;

                    int groundY = world.GetHighestSolidBlockY(wx, wz);

                    // Optimize: don't render if ground is above clouds or far below player
                    if (groundY >= cloudHeight || groundY < playerPos.Y - 30.0f) continue;

                    float temp = world.Generator.GetTemperature(wx, wz);
                    bool isSnow = temp < 0.35f;

                    // Optimize vertical render distance
                    float renderTopY = MathF.Min(cloudHeight, playerPos.Y + 40.0f);
                    if (renderTopY <= groundY) continue;

                    float vLen = (renderTopY - groundY) / 4.0f; // UV scaling

                    if (isSnow)
                    {
                        // Cross-hatch quads for better 3D look
                        AddQuad(snowVerts, wx - 0.5f, groundY, wz - 0.5f, wx + 0.5f, renderTopY, wz + 0.5f, vLen);
                        AddQuad(snowVerts, wx - 0.5f, groundY, wz + 0.5f, wx + 0.5f, renderTopY, wz - 0.5f, vLen);
                    }
                    else
                    {
                        AddQuad(rainVerts, wx - 0.5f, groundY, wz - 0.5f, wx + 0.5f, renderTopY, wz + 0.5f, vLen);
                        AddQuad(rainVerts, wx - 0.5f, groundY, wz + 0.5f, wx + 0.5f, renderTopY, wz - 0.5f, vLen);
                    }
                }
            }

            rainVertexCount = rainVerts.Count / 5;
            snowVertexCount = snowVerts.Count / 5;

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

        private void AddQuad(List<float> verts, float x1, float yBot, float z1, float x2, float yTop, float z2, float vLen)
        {
            verts.AddRange(new float[] { x1, yBot, z1, 0, vLen });
            verts.AddRange(new float[] { x2, yBot, z2, 1, vLen });
            verts.AddRange(new float[] { x2, yTop, z2, 1, 0 });

            verts.AddRange(new float[] { x2, yTop, z2, 1, 0 });
            verts.AddRange(new float[] { x1, yTop, z1, 0, 0 });
            verts.AddRange(new float[] { x1, yBot, z1, 0, vLen });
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

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), false, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), false, ref proj);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "time"), realTime);
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), time.GlobalLight);

            // Fade weather opacity based on intensity
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "weatherIntensity"), time.RainIntensity);

            vao.Bind();

            if (rainVertexCount > 0)
            {
                TexRain.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 4.0f);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(0.6f, 0.7f, 1.0f));
                GL.DrawArrays(PrimitiveType.Triangles, 0, rainVertexCount);
            }

            if (snowVertexCount > 0)
            {
                TexSnow.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 0.8f);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(1.0f, 1.0f, 1.0f));
                GL.DrawArrays(PrimitiveType.Triangles, rainVertexCount, snowVertexCount);
            }

            vao.Unbind();
            GL.Enable(EnableCap.CullFace);
        }
    }
}