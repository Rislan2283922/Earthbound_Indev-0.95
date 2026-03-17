using EarthBound.World;
using EarthBound.World.Blocks;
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
            public int Type; // 0 = Обычный, 1 = Вода (Анимированная)
        }

        private const int MAX_PARTICLES = 8000;
        private Particle[] particles = new Particle[MAX_PARTICLES];
        private int activeCount = 0;

        private VAO vao;
        private VBO vbo;
        private ShaderProgram shader;
        private TextureArray textureArray;
        private Random rnd = new Random();

        private float[] vertexData = new float[MAX_PARTICLES * 44];
        private uint[] indexData = new uint[MAX_PARTICLES * 6];

        public ParticleEmitter(ShaderProgram shader, TextureArray textureArray)
        {
            this.shader = shader;
            this.textureArray = textureArray;

            vao = new VAO();
            vbo = new VBO(new System.Collections.Generic.List<Vector3>());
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
            this.vbo.ID = vboId;
        }

        private int GetFreeParticleIndex()
        {
            for (int i = 0; i < MAX_PARTICLES; i++)
            {
                if (!particles[i].IsActive) return i;
            }
            return rnd.Next(MAX_PARTICLES);
        }

        // --- ЭМИТТЕРЫ ---
        public void EmitSteam(Vector3 position)
        {
            int count = 25; // Много частиц пара
            int steamLayer = textureArray.GetOrLoadLayer("particles/steam_atlas.png");

            for (int i = 0; i < count; i++)
            {
                int idx = GetFreeParticleIndex();
                particles[idx] = new Particle
                {
                    Position = position + new Vector3(((float)rnd.NextDouble() - 0.5f), ((float)rnd.NextDouble() - 0.5f), ((float)rnd.NextDouble() - 0.5f)) * 1.5f,
                    Velocity = new Vector3(((float)rnd.NextDouble() - 0.5f), (float)rnd.NextDouble() * 3.0f + 1.0f, ((float)rnd.NextDouble() - 0.5f)) * 0.8f,
                    Lifetime = (float)rnd.NextDouble() * 1.5f + 1.0f,
                    MaxLifetime = 2.5f,
                    Size = (float)rnd.NextDouble() * 0.1f + 0.1f,
                    Color = new Vector3(0.9f, 0.9f, 0.9f),
                    Layer = steamLayer,
                    UVOffset = new Vector2(0, 0),
                    UVScale = new Vector2(0.33f, 0.33f), // Атлас 3x3
                    Gravity = -2.0f, // Пар летит ВВЕРХ
                    IsActive = true,
                    Type = 2 // Новый тип пара
                };
            }
        }
        public void EmitDebris(Vector3 position, int layer, Vector3 baseColor, int count = 15)
        {
            for (int i = 0; i < count; i++)
            {
                int idx = GetFreeParticleIndex();
                float strength = 2.0f;
                particles[idx] = new Particle
                {
                    // Умножение изменено с 0.5f на 0.2f, чтобы частицы появлялись ВНУТРИ/ОКОЛО блока, а не в метре от него
                    Position = position + new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 0.2f,
                    Velocity = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 0.8f + 0.2f, (float)rnd.NextDouble() - 0.5f) * strength,
                    Lifetime = (float)rnd.NextDouble() * 1.5f + 0.5f,
                    MaxLifetime = 2.0f,
                    Size = (float)rnd.NextDouble() * 0.04f + 0.02f,
                    Color = baseColor * ((float)rnd.NextDouble() * 0.2f + 0.8f),
                    Layer = layer,
                    UVOffset = new Vector2(rnd.Next(0, 4) * 0.25f, rnd.Next(0, 4) * 0.25f),
                    UVScale = new Vector2(0.25f, 0.25f),
                    Gravity = 15.0f,
                    IsActive = true,
                    Type = 0
                };
            }
        }

        public void EmitSplash(Vector3 position, float strength)
        {
            // Увеличили лимит частиц сплэша для мощных прыжков в воду
            int count = (int)(15 * strength);
            if (count > 200) count = 200; // Было 60, теперь лимит 200

            int waterLayer = textureArray.GetOrLoadLayer("particles/water.png");

            // Ограничиваем горизонтальную силу разлета (чтобы не улетали на соседние острова)
            float horizStrength = Math.Clamp(strength * 0.6f, 0.2f, 2.0f);

            for (int i = 0; i < count; i++)
            {
                int idx = GetFreeParticleIndex();

                // Фикс "Летит в сторону": используем круговую математику (Sin/Cos)
                float radius = (float)rnd.NextDouble();
                float angle = (float)rnd.NextDouble() * MathF.PI * 2f;
                float vx = MathF.Cos(angle) * radius;
                float vz = MathF.Sin(angle) * radius;

                particles[idx] = new Particle
                {
                    // Появляемся ровно на поверхности, с небольшим разбросом
                    Position = position + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 0.6f,
                    // Летят ВВЕРХ и немного в стороны (как в SC)
                    Velocity = new Vector3(vx * horizStrength, (float)rnd.NextDouble() * 3.5f + 1.5f, vz * horizStrength),
                    Lifetime = (float)rnd.NextDouble() * 0.6f + 0.3f,
                    MaxLifetime = 1.0f,
                    // Адекватный размер
                    Size = (float)rnd.NextDouble() * 0.05f + 0.04f,
                    Color = new Vector3(0.8f, 0.9f, 1.0f), // Текстура уже голубая, чуть подсвечиваем
                    Layer = waterLayer,
                    UVOffset = new Vector2(0, 0),
                    UVScale = new Vector2(0.5f, 0.5f), // Скейл для 2x2 атласа
                    Gravity = 12.0f,
                    IsActive = true,
                    Type = 1 // 1 = Вода
                };
            }
        }

        // Мелкие брызги при ударе капли об землю (для дождя)
        public void EmitRainSplash(Vector3 position)
        {
            int waterLayer = textureArray.GetOrLoadLayer("particles/water.png");
            // Всего 3 мини-партикла на каплю — оч дёшево
            for (int i = 0; i < 3; i++)
            {
                int idx = GetFreeParticleIndex();
                float angle = (float)rnd.NextDouble() * MathF.PI * 2f;
                float speed = (float)rnd.NextDouble() * 1.2f + 0.4f;
                particles[idx] = new Particle
                {
                    Position = position,
                    Velocity = new Vector3(MathF.Cos(angle) * speed, (float)rnd.NextDouble() * 1.8f + 0.6f, MathF.Sin(angle) * speed),
                    Lifetime = (float)rnd.NextDouble() * 0.25f + 0.15f,
                    MaxLifetime = 0.4f,
                    Size = (float)rnd.NextDouble() * 0.025f + 0.015f,
                    Color = new Vector3(0.75f, 0.88f, 1.0f),
                    Layer = waterLayer,
                    UVOffset = new Vector2(0, 0),
                    UVScale = new Vector2(0.5f, 0.5f),
                    Gravity = 18.0f,
                    IsActive = true,
                    Type = 1
                };
            }
        }
        public void EmitFlow(Vector3 position)
        {
            int idx = GetFreeParticleIndex();
            int waterLayer = textureArray.GetOrLoadLayer("particles/water.png");

            // Имитация брызг водопада (разлетаются в стороны и падают вниз)
            float vx = ((float)rnd.NextDouble() - 0.5f) * 1.5f;
            float vz = ((float)rnd.NextDouble() - 0.5f) * 1.5f;

            particles[idx] = new Particle
            {
                Position = position + new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.8f, 0, ((float)rnd.NextDouble() - 0.5f) * 0.8f),
                Velocity = new Vector3(vx, -((float)rnd.NextDouble() * 3.0f + 1.0f), vz),
                Lifetime = (float)rnd.NextDouble() * 0.5f + 0.4f,
                MaxLifetime = 0.9f,
                Size = (float)rnd.NextDouble() * 0.05f + 0.04f,
                Color = new Vector3(0.85f, 0.95f, 1.0f), // Бело-голубой, цвет пены
                Layer = waterLayer,
                UVOffset = new Vector2(0, 0),
                UVScale = new Vector2(0.5f, 0.5f),
                Gravity = 10.0f,
                IsActive = true,
                Type = 1
            };
        }

        // --- ЛОГИКА ОБНОВЛЕНИЯ И РЕНДЕРА ---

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

                // 1. Физика жизни
                particles[i].Lifetime -= dt;
                if (particles[i].Lifetime <= 0 || particles[i].Size <= 0)
                {
                    particles[i].IsActive = false;
                    continue;
                }

                // 2. Air Drag (Трение о воздух из Survivalcraft) - частицы плавно тормозят по бокам
                float drag = MathF.Pow(0.25f, dt);
                particles[i].Velocity.X *= drag;
                particles[i].Velocity.Z *= drag;

                // 3. Гравитация
                particles[i].Velocity.Y -= particles[i].Gravity * dt;
                Vector3 nextPos = particles[i].Position + particles[i].Velocity * dt;

                // 4. Коллизии
                int bx = (int)MathF.Floor(nextPos.X + 0.5f);
                int by = (int)MathF.Floor(nextPos.Y + 0.5f);
                int bz = (int)MathF.Floor(nextPos.Z + 0.5f);

                BlockType currentBlock = world.GetBlock(new Vector3(bx, by, bz));

                if (BlocksManager.GetBlock(currentBlock).IsSolid)
                {
                    // Отскок от твердых блоков
                    particles[i].Velocity.Y = -particles[i].Velocity.Y * 0.3f;
                    particles[i].Velocity.X *= 0.6f;
                    particles[i].Velocity.Z *= 0.6f;
                    nextPos = particles[i].Position;
                }
                else if (particles[i].Type == 1 && currentBlock == BlockType.WATER)
                {
                    // ЛОГИКА ИЗ SC: Частица попала в воду! Она должна плавать на поверхности.
                    byte data = world.GetBlockData(new Vector3(bx, by, bz));
                    float waterHeight = (data == 0 || data == 8) ? 0.85f : (data / 8.0f) * 0.8f;
                    float waterLevel = (by - 0.5f) + waterHeight; // Смещение из-за того что центр блока = 0.0

                    if (nextPos.Y <= waterLevel)
                    {
                        particles[i].Velocity.Y = 0f;

                        // Сильное трение об воду
                        particles[i].Velocity.X *= MathF.Pow(0.01f, dt);
                        particles[i].Velocity.Z *= MathF.Pow(0.01f, dt);

                        // Рябь (Bobbing)
                        float wave = 0.02f * MathF.Sin(nextPos.X * 2f + nextPos.Z * 2f + (1.0f - particles[i].Lifetime) * 15f);
                        nextPos.Y = waterLevel + wave;

                        // На воде брызги умирают и сдуваются в 2 раза быстрее
                        particles[i].Lifetime -= 1.0f * dt;
                        particles[i].Size -= 0.06f * dt;
                    }
                }

                particles[i].Position = nextPos;

                // 5. Анимация атласов
                if (particles[i].Type == 1) // Вода (2x2)
                {
                    float lifeProgress = 1.0f - (particles[i].Lifetime / particles[i].MaxLifetime);
                    int frame = Math.Clamp((int)(3.99f * lifeProgress), 0, 3);
                    particles[i].UVOffset.X = (frame % 2) * 0.5f;
                    particles[i].UVOffset.Y = (frame / 2) * 0.5f;
                }
                else if (particles[i].Type == 2) // Пар (3x3)
                {
                    float lifeProgress = 1.0f - (particles[i].Lifetime / particles[i].MaxLifetime);
                    int frame = Math.Clamp((int)(8.99f * lifeProgress), 0, 8);
                    particles[i].UVOffset.X = (frame % 3) * 0.33f;
                    particles[i].UVOffset.Y = (frame / 3) * 0.33f;
                    particles[i].Color *= 0.95f; // Постепенно темнеет/исчезает
                }

                // 6. Затухание
                float alpha = particles[i].Lifetime / particles[i].MaxLifetime;
                Vector3 finalCol = particles[i].Color * Math.Min(alpha * 1.5f, 1.0f);

                // 7. Освещение
                int sun = world.GetSunLight(bx, by, bz);
                int blk = world.GetBlockLight(bx, by, bz);
                if (sun < 2 && blk < 2) sun = 2;

                // 8. Построение билборда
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

                AddVertex(ref ptr, p1, u0, v1, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p2, u1, v1, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p3, u1, v0, layer, finalCol, sun, blk);
                AddVertex(ref ptr, p4, u0, v0, layer, finalCol, sun, blk);

                activeCount++;
            }

            if (activeCount == 0) return;

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo.ID);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, ptr * sizeof(float), vertexData);

            shader.Bind();
            textureArray.Bind();

            GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "isCrack"), 0);

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            GL.Disable(EnableCap.CullFace);
            vao.Bind();
            GL.DrawElements(PrimitiveType.Triangles, activeCount * 6, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
            GL.Enable(EnableCap.CullFace);
        }
        public void EmitBlockBreak(Vector3 blockPos, int layer, Vector3 baseColor)
        {
            // 3 layers, 9 points each, center is skipped = exactly 26 points
            float step = 0.33f;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dy == 0 && dz == 0) continue; // Skip center

                        int idx = GetFreeParticleIndex();

                        // Exact position in the grid
                        // ФИКС ЦЕНТРА: blockPos это уже точный центр блока, смещение +0.5f не нужно
                        Vector3 gridPos = blockPos + new Vector3(dx, dy, dz) * step;

                        // Particles fly outwards from the center of the block
                        Vector3 outwardDir = new Vector3(dx, dy, dz).Normalized();
                        Vector3 vel = outwardDir * ((float)rnd.NextDouble() * 1.5f + 0.5f);

                        particles[idx] = new Particle
                        {
                            Position = gridPos,
                            Velocity = vel,
                            Lifetime = (float)rnd.NextDouble() * 0.8f + 0.4f,
                            MaxLifetime = 1.2f,
                            Size = (float)rnd.NextDouble() * 0.04f + 0.03f,
                            Color = baseColor * ((float)rnd.NextDouble() * 0.2f + 0.8f),
                            Layer = layer,
                            UVOffset = new Vector2(rnd.Next(0, 4) * 0.25f, rnd.Next(0, 4) * 0.25f),
                            UVScale = new Vector2(0.25f, 0.25f),
                            Gravity = 15.0f,
                            IsActive = true,
                            Type = 0
                        };
                    }
                }
            }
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