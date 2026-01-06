using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using EarthBound.Graphics;
using EarthBound.World;
using System;
using System.Collections.Generic;

namespace EarthBound.Particles
{
    public class CloudRenderer
    {
        private VAO cloudVAO;
        private VBO cloudVBO, cloudUV;
        private int cloudVertCount = 0;
        private bool initialized = false;

        private float cloudOffset = 0f;
        private Vector3 currentCloudColor = Vector3.One;

        public CloudRenderer()
        {
        }

        public void Initialize()
        {
            if (initialized) return;

            cloudVAO = new VAO();
            cloudVAO.Bind();

            cloudVBO = new VBO(new List<Vector3>());
            cloudUV = new VBO(new List<Vector3>());

            cloudVAO.LinkToVAO(0, 3, cloudVBO);
            cloudVAO.LinkToVAO(1, 3, cloudUV);
            cloudVAO.Unbind();

            initialized = true;
        }

        public void SetCloudColor(Vector3 color)
        {
            currentCloudColor = color;
        }

        public void Update(float dt, WorldTime worldTime)
        {
            cloudOffset += dt * 5f; // Clouds move slowly
            if (cloudOffset > 512f) cloudOffset -= 512f;

            // Set cloud color based on time
            Vector3 dayColor = new Vector3(1.0f, 1.0f, 1.0f);
            Vector3 sunsetColor = new Vector3(1.0f, 0.6f, 0.3f);
            Vector3 nightColor = new Vector3(0.3f, 0.3f, 0.4f);

            float time = worldTime.CurrentTime % 1.0f;
            Vector3 color;

            if (time < 0.25f) // Night to day
                color = Vector3.Lerp(nightColor, dayColor, time / 0.25f);
            else if (time < 0.5f) // Day
                color = dayColor;
            else if (time < 0.75f) // Day to night
                color = Vector3.Lerp(dayColor, sunsetColor, (time - 0.5f) / 0.25f);
            else // Night
                color = Vector3.Lerp(sunsetColor, nightColor, (time - 0.75f) / 0.25f);

            currentCloudColor = color;
        }

        public void Render(ShaderProgram shader, Camera camera, TextureArray textureArray)
        {
            if (!initialized) Initialize();

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();

            Vector3 camPos = camera.position;

            // Generate 16 cloud quads in a sphere around player
            for (int i = 0; i < 16; i++)
            {
                float angle = (i / 16f) * MathF.PI * 2;
                float radius = 100f;

                Vector3 cloudPos = camPos + new Vector3(
                    MathF.Cos(angle) * radius,
                    40f,
                    MathF.Sin(angle) * radius
                );

                // Add cloud quad
                float cloudSize = 20f;
                AddCloudQuad(verts, uvs, cloudPos, cloudSize, i);
            }

            cloudVertCount = verts.Count;

            if (cloudVertCount > 0)
            {
                cloudVAO.Bind();
                GL.BindBuffer(BufferTarget.ArrayBuffer, cloudVBO.ID);
                GL.BufferData(BufferTarget.ArrayBuffer, verts.Count * Vector3.SizeInBytes, verts.ToArray(), BufferUsageHint.StreamDraw);
                GL.BindBuffer(BufferTarget.ArrayBuffer, cloudUV.ID);
                GL.BufferData(BufferTarget.ArrayBuffer, uvs.Count * Vector3.SizeInBytes, uvs.ToArray(), BufferUsageHint.StreamDraw);

                shader.Bind();
                Matrix4 model = Matrix4.Identity;
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

                GL.Enable(EnableCap.Blend);
                GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

                GL.DrawArrays(PrimitiveType.Triangles, 0, cloudVertCount);

                GL.Disable(EnableCap.Blend);
                cloudVAO.Unbind();
            }
        }

        private void AddCloudQuad(List<Vector3> verts, List<Vector3> uvs, Vector3 center, float size, int index)
        {
            // Billboarded quad
            Vector3 right = Vector3.UnitX;
            Vector3 up = Vector3.UnitY;

            Vector3 p1 = center - right * size - up * (size * 0.5f);
            Vector3 p2 = center + right * size - up * (size * 0.5f);
            Vector3 p3 = center + right * size + up * (size * 0.5f);
            Vector3 p4 = center - right * size + up * (size * 0.5f);

            // Triangle 1
            verts.Add(p1); uvs.Add(new Vector3(0, 1, 0));
            verts.Add(p2); uvs.Add(new Vector3(1, 1, 0));
            verts.Add(p3); uvs.Add(new Vector3(1, 0, 0));

            // Triangle 2
            verts.Add(p3); uvs.Add(new Vector3(1, 0, 0));
            verts.Add(p4); uvs.Add(new Vector3(0, 0, 0));
            verts.Add(p1); uvs.Add(new Vector3(0, 1, 0));
        }

        public void Cleanup()
        {
            if (initialized && cloudVAO != null)
            {
                cloudVAO.Delete();
            }
        }
    }
}
