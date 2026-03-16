using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.Graphics
{
    internal class WeatherRenderer
    {
        // ---- GPU буфер (7 float/vertex: pos xyz, uv xy, alpha, seed) ----
        private int vaoId, vboId;

        public Texture TexRain;
        public Texture TexSnow;

        private Random rnd = new Random();

        // ---- Партикл-данные (CPU) ----
        private struct WParticle
        {
            public Vector3 Pos;
            public float Seed;
            public float Age;
            public bool IsSnow;
            public float SpawnDist; // горизонтальное расстояние от игрока при спауне
        }

        private const int MAX_RAIN = 1800;
        private const int MAX_SNOW = 900;
        private WParticle[] rain = new WParticle[MAX_RAIN];
        private WParticle[] snow = new WParticle[MAX_SNOW];
        private int rainCount = 0, snowCount = 0;

        // Spawn radius вокруг игрока
        private const float SPAWN_R = 40f;   // расширили радиус
        private const float SPAWN_H_ABOVE = 28f;
        private const float RAIN_LIFE = 1.2f;
        private const float SNOW_LIFE = 4.5f;

        // Размеры для ближней зоны (LOD0)
        private const float RAIN_W_NEAR = 0.045f, RAIN_H_NEAR = 0.6f;
        // LOD1
        private const float RAIN_W_MID = 0.022f, RAIN_H_MID = 0.35f;
        // LOD2
        private const float RAIN_W_FAR = 0.008f, RAIN_H_FAR = 0.15f;

        private const float SNOW_W = 0.18f, SNOW_H = 0.18f;

        // Буфер вершин: 4 верт × (3+2+1+1) float = 28 float на партикл, 6 индексов
        private float[] verts = new float[(MAX_RAIN + MAX_SNOW) * 4 * 7];
        private uint[] idxBuf;

        private int iboId;

        // Для сплэшей дождя
        private float rainSplashTimer = 0f;
        private const float RAIN_SPLASH_INTERVAL = 0.045f;
        private const int RAIN_SPLASH_COUNT = 3;
        private const int RAIN_SPLASH_RADIUS = 14;

        public WeatherRenderer()
        {
            TexRain = new Texture("textures/environment/rain.png");
            TexSnow = new Texture("textures/environment/snow.png");

            // Заполняем индексный буфер один раз
            int total = MAX_RAIN + MAX_SNOW;
            idxBuf = new uint[total * 6];
            for (uint i = 0, v = 0; i < total; i++, v += 4)
            {
                idxBuf[i * 6 + 0] = v; idxBuf[i * 6 + 1] = v + 1; idxBuf[i * 6 + 2] = v + 2;
                idxBuf[i * 6 + 3] = v + 2; idxBuf[i * 6 + 4] = v + 3; idxBuf[i * 6 + 5] = v;
            }

            vaoId = GL.GenVertexArray();
            GL.BindVertexArray(vaoId);

            vboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, vboId);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Length * sizeof(float), IntPtr.Zero, BufferUsageHint.DynamicDraw);

            iboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, iboId);
            GL.BufferData(BufferTarget.ElementArrayBuffer, idxBuf.Length * sizeof(uint), idxBuf, BufferUsageHint.StaticDraw);

            int stride = 7 * sizeof(float);
            // aPosition
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
            GL.EnableVertexAttribArray(0);
            // aTexCoord
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
            GL.EnableVertexAttribArray(1);
            // aAlpha
            GL.VertexAttribPointer(2, 1, VertexAttribPointerType.Float, false, stride, 5 * sizeof(float));
            GL.EnableVertexAttribArray(2);
            // aSeed
            GL.VertexAttribPointer(3, 1, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
            GL.EnableVertexAttribArray(3);

            GL.BindVertexArray(0);
        }

        // Вызывается каждый кадр из Game.cs
        public void Update(float dt, WorldClass world, Vector3 playerPos, WorldTime time)
        {
            if (time.RainIntensity < 0.01f) { rainCount = 0; snowCount = 0; return; }

            float temp = world.Generator.GetTemperature(playerPos.X, playerPos.Z);
            bool doSnow = temp < 0.35f;

            float intensity = time.RainIntensity;

            if (doSnow)
            {
                UpdateSnow(dt, world, playerPos, intensity);
                rainCount = 0;
            }
            else
            {
                UpdateRain(dt, world, playerPos, intensity);
                snowCount = 0;
            }
        }

        private void UpdateRain(float dt, WorldClass world, Vector3 playerPos, float intensity)
        {
            // Двигаем живые
            int alive = 0;
            for (int i = 0; i < rainCount; i++)
            {
                rain[i].Age += dt / RAIN_LIFE;
                if (rain[i].Age >= 1f) continue;
                rain[alive++] = rain[i];
            }
            rainCount = alive;

            int want = (int)(MAX_RAIN * intensity);
            int toSpawn = Math.Max(0, want - rainCount);
            toSpawn = Math.Min(toSpawn, 80);

            for (int i = 0; i < toSpawn && rainCount < MAX_RAIN; i++)
            {
                // Выбираем расстояние с весом: больше шансов спауниться близко
                // Квадратный корень даёт равномерное заполнение площади,
                // но мы хотим БОЛЬШЕ близко — используем квадрат случайного числа
                float r01 = (float)rnd.NextDouble();
                float dist = r01 * r01 * SPAWN_R; // скучивает капли у 0

                float angle = (float)rnd.NextDouble() * MathF.PI * 2f;
                float ox = MathF.Cos(angle) * dist;
                float oz = MathF.Sin(angle) * dist;

                // LOD-отсев: чем дальше — тем меньше шанс спауна
                float spawnChance = dist < 8f ? 1.0f
                                  : dist < 20f ? 0.6f
                                  : 0.25f;
                if ((float)rnd.NextDouble() > spawnChance) continue;

                float px = playerPos.X + ox;
                float pz = playerPos.Z + oz;
                float py = playerPos.Y + SPAWN_H_ABOVE;

                rain[rainCount++] = new WParticle
                {
                    Pos = new Vector3(px, py, pz),
                    Seed = (float)rnd.NextDouble(),
                    Age = (float)rnd.NextDouble() * 0.25f,
                    IsSnow = false,
                    SpawnDist = dist
                };
            }
        }

        private void UpdateSnow(float dt, WorldClass world, Vector3 playerPos, float intensity)
        {
            int alive = 0;
            for (int i = 0; i < snowCount; i++)
            {
                snow[i].Age += dt / SNOW_LIFE;
                if (snow[i].Age >= 1f) continue;
                snow[alive++] = snow[i];
            }
            snowCount = alive;

            int want = (int)(MAX_SNOW * intensity);
            int toSpawn = Math.Max(0, want - snowCount);
            toSpawn = Math.Min(toSpawn, 30);

            for (int i = 0; i < toSpawn && snowCount < MAX_SNOW; i++)
            {
                float ox = ((float)rnd.NextDouble() - 0.5f) * SPAWN_R * 2f;
                float oz = ((float)rnd.NextDouble() - 0.5f) * SPAWN_R * 2f;
                snow[snowCount++] = new WParticle
                {
                    Pos = new Vector3(playerPos.X + ox, playerPos.Y + SPAWN_H_ABOVE, playerPos.Z + oz),
                    Seed = (float)rnd.NextDouble(),
                    Age = (float)rnd.NextDouble(),
                    IsSnow = true
                };
            }
        }

        // Сплэши дождя — вызывается из Game.cs
        public void UpdateRainSplashes(float dt, WorldClass world, Vector3 playerPos, ParticleEmitter emitter, WorldTime time)
        {
            if (time.RainIntensity < 0.05f) return;
            float temp = world.Generator.GetTemperature(playerPos.X, playerPos.Z);
            if (temp < 0.35f) return;

            rainSplashTimer -= dt;
            if (rainSplashTimer > 0f) return;
            rainSplashTimer = RAIN_SPLASH_INTERVAL;

            int spawned = 0, attempts = 0;
            while (spawned < RAIN_SPLASH_COUNT && attempts < 18)
            {
                attempts++;
                float ox = ((float)rnd.NextDouble() - 0.5f) * RAIN_SPLASH_RADIUS * 2f;
                float oz = ((float)rnd.NextDouble() - 0.5f) * RAIN_SPLASH_RADIUS * 2f;
                int wx = (int)(playerPos.X + ox);
                int wz = (int)(playerPos.Z + oz);
                int gY = world.GetHighestSolidBlockY(wx, wz);
                if (gY < playerPos.Y - 25 || gY > playerPos.Y + 5) continue;
                emitter.EmitRainSplash(new Vector3(wx + (float)rnd.NextDouble(), gY + 1.01f, wz + (float)rnd.NextDouble()));
                spawned++;
            }
        }

        // Устарело — оставляем пустым чтобы не ломать Game.cs если там ещё вызывается
        public void UpdateMesh(WorldClass world, Vector3 playerPos) { }

        public void Render(ShaderProgram shader, Camera cam, WorldTime time, float realTime)
        {
            if (time.RainIntensity < 0.01f) return;
            int total = rainCount + snowCount;
            if (total == 0) return;

            // Матрица вида — берём правый и верхний векторы для биллбордов
            Matrix4 view = cam.GetViewMatrix();
            Vector3 camRight = new Vector3(view.Row0.X, view.Row1.X, view.Row2.X);
            Vector3 camUp = new Vector3(view.Row0.Y, view.Row1.Y, view.Row2.Y);
            Vector3 camFront = Vector3.Cross(camRight, camUp); // для дождя — наклон

            int ptr = 0;
            int drawnRain = 0, drawnSnow = 0;

            // ---- ДОЖДЬ ----
            for (int i = 0; i < rainCount; i++)
            {
                ref WParticle p = ref rain[i];
                float t = p.Age;

                float windX = MathF.Sin(p.Seed * 6.28f) * 1.5f;
                Vector3 pos = p.Pos + new Vector3(windX * t, -SPAWN_H_ABOVE * t, windX * 0.5f * t);

                float alpha = 1f - MathF.Abs(t * 2f - 1f);
                alpha = MathF.Max(alpha, 0.15f);

                // LOD: размер капли зависит от расстояния спауна
                float rW, rH;
                if (p.SpawnDist < 8f)
                {
                    rW = RAIN_W_NEAR; rH = RAIN_H_NEAR;
                }
                else if (p.SpawnDist < 20f)
                {
                    rW = RAIN_W_MID; rH = RAIN_H_MID;
                    alpha *= 0.75f;
                }
                else
                {
                    rW = RAIN_W_FAR; rH = RAIN_H_FAR;
                    alpha *= 0.45f;
                }

                Vector3 dir = new Vector3(windX, -SPAWN_H_ABOVE, windX * 0.5f).Normalized();
                Vector3 right = Vector3.Cross(dir, camFront).Normalized();
                if (right.LengthSquared < 0.001f) right = camRight;

                Vector3 up = dir * rH;
                Vector3 rr = right * rW;

                Vector3 bl = pos - rr - up * 0.5f;
                Vector3 br = pos + rr - up * 0.5f;
                Vector3 tr = pos + rr + up * 0.5f;
                Vector3 tl = pos - rr + up * 0.5f;

                WriteVert(ref ptr, bl, 0, 1, alpha, p.Seed);
                WriteVert(ref ptr, br, 1, 1, alpha, p.Seed);
                WriteVert(ref ptr, tr, 1, 0, alpha, p.Seed);
                WriteVert(ref ptr, tl, 0, 0, alpha, p.Seed);
                drawnRain++;
            }

            // ---- СНЕГ ----
            for (int i = 0; i < snowCount; i++)
            {
                ref WParticle p = ref snow[i];
                float t = p.Age;

                // Медленное падение + завихрение
                float phase = p.Seed * 6.2831853f;
                float swirl = MathF.Sin(realTime * 1.1f + phase) * 2.2f
                            + MathF.Sin(realTime * 0.7f + phase + 1.4f) * 1.1f;
                float swirlZ = MathF.Cos(realTime * 0.9f + phase + 0.8f) * 1.5f;

                Vector3 pos = p.Pos + new Vector3(
                    swirl * t * 0.4f,
                    -SPAWN_H_ABOVE * t * 0.28f,  // медленное падение
                    swirlZ * t * 0.4f
                );

                float alpha = 1f - MathF.Abs(t * 2f - 1f);
                alpha = MathF.Max(alpha, 0.15f);

                // Снежинка = квадратный billboard, крутится
                float angle = realTime * (0.4f + p.Seed * 0.5f) + phase;
                float s = MathF.Sin(angle), c = MathF.Cos(angle);
                Vector3 rAxis = (camRight * c + camUp * s) * SNOW_W;
                Vector3 uAxis = (camRight * -s + camUp * c) * SNOW_H;

                Vector3 bl = pos - rAxis - uAxis;
                Vector3 br = pos + rAxis - uAxis;
                Vector3 tr = pos + rAxis + uAxis;
                Vector3 tl = pos - rAxis + uAxis;

                WriteVert(ref ptr, bl, 0, 1, alpha, p.Seed);
                WriteVert(ref ptr, br, 1, 1, alpha, p.Seed);
                WriteVert(ref ptr, tr, 1, 0, alpha, p.Seed);
                WriteVert(ref ptr, tl, 0, 0, alpha, p.Seed);
                drawnSnow++;
            }

            if (drawnRain + drawnSnow == 0) return;

            // Заливаем в GPU
            GL.BindBuffer(BufferTarget.ArrayBuffer, vboId);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, ptr * sizeof(float), verts);

            shader.Bind();
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Disable(EnableCap.CullFace);
            GL.DepthMask(false); // не пишем в depth — прозрачность

            Matrix4 proj = cam.GetProjectionMatrix();
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "time"), realTime);
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), time.GlobalLight);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "weatherIntensity"), time.RainIntensity);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "weatherTexture"), 0);

            GL.BindVertexArray(vaoId);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, iboId);

            if (drawnRain > 0)
            {
                TexRain.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 0f); // анимация не нужна — мы сами двигаем
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(0.65f, 0.78f, 1.0f));
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "isSnow"), 0);
                GL.DrawElements(PrimitiveType.Triangles, drawnRain * 6, DrawElementsType.UnsignedInt, 0);
            }

            if (drawnSnow > 0)
            {
                TexSnow.Bind();
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 0f);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "weatherColor"), new Vector3(1.0f, 1.0f, 1.0f));
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "isSnow"), 1);
                GL.DrawElements(PrimitiveType.Triangles, drawnRain * 6 + drawnSnow * 6, DrawElementsType.UnsignedInt, drawnRain * 6 * sizeof(uint));
            }

            GL.DepthMask(true);
            GL.BindVertexArray(0);
            GL.Enable(EnableCap.CullFace);
        }

        private void WriteVert(ref int ptr, Vector3 pos, float u, float v, float alpha, float seed)
        {
            verts[ptr++] = pos.X;
            verts[ptr++] = pos.Y;
            verts[ptr++] = pos.Z;
            verts[ptr++] = u;
            verts[ptr++] = v;
            verts[ptr++] = alpha;
            verts[ptr++] = seed;
        }
    }
}