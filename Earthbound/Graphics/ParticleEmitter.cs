using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;

namespace EarthBound.Graphics
{
    public class ParticleEmitter
    {
        private struct Particle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Lifetime;
            public float MaxLifetime;
            public float Size;
            public Vector3 Color;
            public Vector2 UVOffset;
            public Vector2 UVScale;
            public int Layer;
            public float Gravity;
            public bool IsActive;
        }

        private const int MAX_PARTICLES = 8000;
        private Particle[] particles = new Particle[MAX_PARTICLES];
        private int activeCount = 0;

        private VAO vao;
        private VBO vbo;
        private ShaderProgram shader;
        private TextureArray textureArray;
        private Random rnd = new Random();

        // 4 вершины * (3 Pos + 3 UV + 3 Color + 2 Light) = 44 float на частицу
        private float[] vertexData = new float[MAX_PARTICLES * 44];
        private uint[] indexData = new uint[MAX_PARTICLES * 6];

        public ParticleEmitter(ShaderProgram shader, TextureArray textureArray)
        {
            this.shader = shader;
            this.textureArray = textureArray;

            vao = new VAO();
            vbo = new VBO(new System.Collections.Generic.List<Vector3>()); // Пустой инит
            vao.Bind();

            int vboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, vboId);
            GL.BufferData(BufferTarget.ArrayBuffer, vertexData.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);

            int iboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, iboId);

            for (uint i = 0, v = 0; i < MAX_PARTICLES; i++, v += 4)
            {
                indexData[i * 6 + 0] = v + 0;
                indexData[i * 6 + 1] = v + 1;
                indexData[i * 6 + 2] = v + 2;
                indexData[i * 6 + 3] = v + 2;
                indexData[i * 6 + 4] = v + 3;
                indexData[i * 6 + 5] = v + 0;
            }
            GL.BufferData(BufferTarget.ElementArrayBuffer, indexData.Length * sizeof(uint), indexData, BufferUsageHint.StaticDraw);

            int stride = 11 * sizeof(float);
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0); // Pos
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float)); // UV + Layer
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float)); // Color
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(3, 2, VertexAttribPointerType.Float, false, stride, 9 * sizeof(float)); // Light
            GL.EnableVertexAttribArray(3);

            vao.Unbind();
            this.vbo.ID = vboId; // Перехватываем ID
        }

        private int GetFreeParticleIndex()
        {
            for (int i = 0; i < MAX_PARTICLES; i++)
            {
                if (!particles[i].IsActive) return i;
            }
            return rnd.Next(MAX_PARTICLES); // Перезаписываем случайный, если лимит
        }

        // --- МЕТОДЫ СПАВНА ---

        public void EmitDebris(Vector3 position, int layer, Vector3 baseColor, int count = 15)
        {
            for (int i = 0; i < count; i++)
            {
                int idx = GetFreeParticleIndex();
                float strength = 2.0f;
                particles[idx] = new Particle
                {
                    Position = position + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 0.5f,
                    // Скорость Y теперь отрицательная, капли должны ПАДАТЬ вниз, а не прыгать
                    Velocity = new Vector3((float)rnd.NextDouble() - 0.5f, -((float)rnd.NextDouble() * 1.0f + 0.5f), (float)rnd.NextDouble() - 0.5f),
                    Lifetime = (float)rnd.NextDouble() * 0.4f + 0.2f,
                    MaxLifetime = 0.6f,
                    // Увеличили размер капель
                    Size = (float)rnd.NextDouble() * 0.05f + 0.03f,
                    Color = new Vector3(0.6f, 0.8f, 1.0f),
                    Layer = textureArray.GetOrLoadLayer("blocks/liquids/light_water.png"),
                    UVOffset = new Vector2(0, 0),
                    UVScale = new Vector2(1, 1),
                    Gravity = 5.0f, // Чуть усилили гравитацию
                    IsActive = true
                };
            }
        }

        public void EmitSplash(Vector3 position, float strength)
        {
            int count = (int)(15 * strength);
            if (count > 50) count = 50;

            for (int i = 0; i < count; i++)
            {
                int idx = GetFreeParticleIndex();
                particles[idx] = new Particle
                {
                    Position = position + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 0.8f,
                    // Выталкиваем сильнее вверх (от 1.0 до 2.5), чтобы они выпрыгивали из воды
                    Velocity = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 1.5f + 1.0f, (float)rnd.NextDouble() - 0.5f) * strength,
                    Lifetime = (float)rnd.NextDouble() * 0.5f + 0.2f,
                    MaxLifetime = 1.0f,
                    // Увеличили размер в 3-4 раза!
                    Size = (float)rnd.NextDouble() * 0.08f + 0.05f,
                    Color = new Vector3(0.5f, 0.7f, 1.0f),
                    Layer = textureArray.GetOrLoadLayer("blocks/liquids/light_water.png"),
                    UVOffset = new Vector2(0, 0),
                    UVScale = new Vector2(1, 1),
                    Gravity = 12.0f,
                    IsActive = true
                };
            }
        }

        public void EmitFlow(Vector3 position)
        {
            int idx = GetFreeParticleIndex();
            particles[idx] = new Particle
            {
                Position = position + new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 0.5f, (float)rnd.NextDouble() - 0.5f),
                Velocity = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 0.5f, (float)rnd.NextDouble() - 0.5f),
                Lifetime = (float)rnd.NextDouble() * 0.4f + 0.2f,
                MaxLifetime = 0.6f,
                // Reduced flow drop size
                Size = (float)rnd.NextDouble() * 0.02f + 0.01f,
                Color = new Vector3(0.6f, 0.8f, 1.0f),
                Layer = textureArray.GetOrLoadLayer("blocks/liquids/light_water.png"),
                UVOffset = new Vector2(0, 0),
                UVScale = new Vector2(1, 1),
                Gravity = 2.0f,
                IsActive = true
            };
        }

        // --- ЛОГИКА И РЕНДЕР ---

        public void UpdateAndRender(float dt, WorldClass world, Camera camera, Vector3 globalLight)
        {
            activeCount = 0;

            Matrix4 view = camera.GetViewMatrix();
            Vector3 camRight = new Vector3(view.Row0.X, view.Row1.X, view.Row2.X);
            Vector3 camUp = new Vector3(view.Row0.Y, view.Row1.Y, view.Row2.Y);

            int ptr = 0;

            for (int i = 0; i < MAX_PARTICLES; i++)
            {
                if (!particles[i].IsActive) continue;

                // Physics
                particles[i].Lifetime -= dt;
                if (particles[i].Lifetime <= 0)
                {
                    particles[i].IsActive = false;
                    continue;
                }

                particles[i].Velocity.Y -= particles[i].Gravity * dt;

                Vector3 nextPos = particles[i].Position + particles[i].Velocity * dt;

                // --- ФИКС ДРОЖАНИЯ И ПРОВАЛИВАНИЯ В БЛОКИ ---
                if (world.IsBlockSolid(nextPos.X, nextPos.Y, nextPos.Z))
                {
                    particles[i].Velocity.Y = -particles[i].Velocity.Y * 0.3f; // Отскок
                    particles[i].Velocity.X *= 0.6f; // Трение по полу
                    particles[i].Velocity.Z *= 0.6f;
                    nextPos = particles[i].Position; // ОТМЕНЯЕМ движение в стену, чтобы не застрять!
                }
                particles[i].Position = nextPos;

                // Fade out
                float alpha = particles[i].Lifetime / particles[i].MaxLifetime;
                Vector3 finalCol = particles[i].Color * Math.Min(alpha * 1.5f, 1.0f);

                // --- ФИКС ЧЕРНЫХ ПАРТИКЛОВ (Берем свет чуть ВЫШЕ частицы) ---
                int sun = world.GetSunLight((int)nextPos.X, (int)(nextPos.Y + 0.1f), (int)nextPos.Z);
                int blk = world.GetBlockLight((int)nextPos.X, (int)(nextPos.Y + 0.1f), (int)nextPos.Z);

                // Защита: чтобы даже ночью или в пещере они не были 100% черными (как дегтярные кляксы)
                if (sun < 2 && blk < 2) sun = 2;

                // Build Quad (Billboard)
                Vector3 pos = particles[i].Position;
                float size = particles[i].Size;
                int layer = particles[i].Layer;

                float u0 = particles[i].UVOffset.X;
                float v0 = particles[i].UVOffset.Y;
                float u1 = u0 + particles[i].UVScale.X;
                float v1 = v0 + particles[i].UVScale.Y;

                Vector3 p1 = pos - camRight * size - camUp * size;
                Vector3 p2 = pos + camRight * size - camUp * size;
                Vector3 p3 = pos + camRight * size + camUp * size;
                Vector3 p4 = pos - camRight * size + camUp * size;

                // Записываем 4 вершины в плоский массив (Stride = 11 floats)
                AddVertex(ref ptr, p1, u0, v1, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p2, u1, v1, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p3, u1, v0, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p4, u0, v0, layer, finalCol, sun, blk);

                activeCount++;
            }

            if (activeCount == 0) return;

            // Рендер
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo.ID);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, ptr * sizeof(float), vertexData);

            shader.Bind();
            textureArray.Bind();

            GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0); // Важно для Default.vert
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "isCrack"), 0);

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            GL.Disable(EnableCap.CullFace);

            vao.Bind();
            GL.DrawElements(PrimitiveType.Triangles, activeCount * 6, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();

            GL.Enable(EnableCap.CullFace);
        }

        private void AddVertex(ref int ptr, Vector3 p, float u, float v, int layer, Vector3 c, int sun, int blk)
        {
            vertexData[ptr++] = p.X; vertexData[ptr++] = p.Y; vertexData[ptr++] = p.Z;
            vertexData[ptr++] = u; vertexData[ptr++] = v; vertexData[ptr++] = layer;
            vertexData[ptr++] = c.X; vertexData[ptr++] = c.Y; vertexData[ptr++] = c.Z;
            vertexData[ptr++] = sun; vertexData[ptr++] = blk;
        }
    }
}