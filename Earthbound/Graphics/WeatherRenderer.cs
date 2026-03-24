using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;

namespace EarthBound.Graphics
{
    /// <summary>
    /// Дождь и снег через фиксированный пул частиц.
    /// Каждая частица — мировая XZ позиция + высота спауна + seed.
    /// Y считается в шейдере: Y = spawnY - (time * fallSpeed + seed*cycleH) % cycleH
    /// Никакого Age/Lifetime — частица бесконечная, мгновенно "телепортируется" вверх.
    /// При движении игрока — частицы за радиусом мгновенно переназначаются.
    /// </summary>
    internal class WeatherRenderer
    {
        // GPU объекты
        private int vaoId, vboId, iboId;

        public Texture TexRain;
        public Texture TexSnow;

        private Random rnd = new Random();

        // ---- Пул частиц (CPU side: только позиция и seed) ----
        private struct Drop
        {
            public float WorldX, WorldZ; // мировые координаты
            public float SpawnY;         // верхняя точка (откуда падает)
            public float GroundY;        // нижняя точка (куда падает)
            public float Seed;           // рандом [0..1] для десинхрона
            public float Dist;           // расстояние от игрока (для LOD)
        }

        private const int MAX_DROPS = 3000; // дождь
        private const int MAX_FLAKES = 1000; // снег
        private Drop[] drops = new Drop[MAX_DROPS];
        private Drop[] flakes = new Drop[MAX_FLAKES];
        private int dropCount = 0;
        private int flakeCount = 0;
        // sound
        private int _splashCountThisTick = 0;
        public int GetAndResetSplashCount() { int c = _splashCountThisTick; _splashCountThisTick = 0; return c; }

        // Радиус зон LOD
        private const float R_NEAR = 10f;
        private const float R_MID = 22f;
        private const float R_FAR = 42f;
        private const float SPAWN_ABOVE = 30f; // высота спауна над землёй

        // Размеры капли по LOD
        private const float RW0 = 0.05f, RH0 = 0.65f; // ближняя
        private const float RW1 = 0.025f, RH1 = 0.38f;
        private const float RW2 = 0.010f, RH2 = 0.18f; // дальняя
        private const float SW = 0.20f, SH = 0.20f; // снег

        // Буфер вершин: 4 vert × 7 float = 28 float на каплю
        private float[] verts;
        private uint[] idxBuf;

        // Скорость падения
        private const float RAIN_FALL_SPEED = 14f; // блоков/сек
        private const float SNOW_FALL_SPEED = 1.8f;

        // Сплэши
        private float splashTimer = 0f;
        private const float SPLASH_INTERVAL = 0.04f;
        private const int SPLASH_COUNT = 4;

        // Запоминаем позицию игрока для детекта движения
        private Vector2 lastPlayerXZ = new Vector2(float.MaxValue, float.MaxValue);
        private const float REGEN_DIST = 2f; // если прошли больше — обновляем дропы за радиусом

        public WeatherRenderer()
        {
            TexRain = new Texture("textures/environment/rain.png");
            TexSnow = new Texture("textures/environment/snow.png");

            int totalMax = MAX_DROPS + MAX_FLAKES;
            verts = new float[totalMax * 4 * 7];
            idxBuf = new uint[totalMax * 6];

            for (uint i = 0, v = 0; i < totalMax; i++, v += 4)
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
            GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
            GL.EnableVertexAttribArray(1);
            GL.VertexAttribPointer(2, 1, VertexAttribPointerType.Float, false, stride, 5 * sizeof(float));
            GL.EnableVertexAttribArray(2);
            GL.VertexAttribPointer(3, 1, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
            GL.EnableVertexAttribArray(3);

            GL.BindVertexArray(0);
        }

        // Устарело — оставляем для совместимости
        public void UpdateMesh(WorldClass world, Vector3 playerPos) { }
        // ---- Главный Update ----
        public void Update(float dt, WorldClass world, Vector3 playerPos, WorldTime time)
        {
            if (time.RainIntensity < 0.01f) { dropCount = 0; flakeCount = 0; return; }

            float temp = world.Generator.GetTemperature(playerPos.X, playerPos.Z);
            bool isSnow = temp < 0.35f;

            Vector2 pxz = new Vector2(playerPos.X, playerPos.Z);
            float moved = Vector2.Distance(pxz, lastPlayerXZ);

            bool forceRegen = (isSnow ? (flakeCount == 0) : (moved > REGEN_DIST || dropCount == 0));
            if (isSnow) lastPlayerXZ = pxz; // всё равно обновляем чтобы не мусорить

            if (forceRegen)
            {
                lastPlayerXZ = pxz;
                if (isSnow) RegenSnow(world, playerPos, time.RainIntensity);
                else RegenRain(world, playerPos, time.RainIntensity);
            }
        }
        public void ResetParticles()
        {
            dropCount = 0;
            flakeCount = 0;
            lastPlayerXZ = new Vector2(float.MaxValue, float.MaxValue);
        }
        private void RegenRain(WorldClass world, Vector3 playerPos, float intensity)
        {
            // Сколько капель хотим
            int want = (int)(MAX_DROPS * Math.Min(intensity, 1f));
            dropCount = 0;

            // Заполняем ВСЕ позиции сразу равномерно по кругу с LOD-плотностью
            // Зона 0: 0..R_NEAR  — 40% от want
            // Зона 1: R_NEAR..R_MID — 35%
            // Зона 2: R_MID..R_FAR  — 25%
            int n0 = (int)(want * 0.40f);
            int n1 = (int)(want * 0.35f);
            int n2 = want - n0 - n1;

            SpawnZone(world, playerPos, 0, R_NEAR, n0, false);
            SpawnZone(world, playerPos, R_NEAR, R_MID, n1, false);
            SpawnZone(world, playerPos, R_MID, R_FAR, n2, false);
        }

        private void RegenSnow(WorldClass world, Vector3 playerPos, float intensity)
        {
            int want = (int)(MAX_FLAKES * Math.Min(intensity, 1f));
            flakeCount = 0;
            SpawnZone(world, playerPos, 0, R_FAR, want, true);
        }

        private void SpawnZone(WorldClass world, Vector3 playerPos, float rMin, float rMax, int count, bool isSnow)
        {
            for (int i = 0; i < count; i++)
            {
                // Равномерно по кольцу
                float r = rMin + (float)rnd.NextDouble() * (rMax - rMin);
                float a = (float)rnd.NextDouble() * MathF.PI * 2f;
                float wx = playerPos.X + MathF.Cos(a) * r;
                float wz = playerPos.Z + MathF.Sin(a) * r;

                int groundY = world.GetHighestSolidBlockY((int)wx, (int)wz);
                float spawnY = Math.Max(groundY + SPAWN_ABOVE, playerPos.Y + 5f);

                Drop d = new Drop
                {
                    WorldX = wx,
                    WorldZ = wz,
                    SpawnY = spawnY,
                    GroundY = groundY + 0.1f,
                    Seed = (float)rnd.NextDouble(),
                    Dist = r
                };

                if (isSnow) { if (flakeCount < MAX_FLAKES) flakes[flakeCount++] = d; }
                else { if (dropCount < MAX_DROPS) drops[dropCount++] = d; }
            }
        }

        // Сплэши
        public void UpdateRainSplashes(float dt, WorldClass world, Vector3 playerPos, ParticleEmitter emitter, WorldTime time)
        {
            if (time.RainIntensity < 0.05f) return;
            if (world.Generator.GetTemperature(playerPos.X, playerPos.Z) < 0.35f) return;

            splashTimer -= dt;
            if (splashTimer > 0f) return;
            splashTimer = SPLASH_INTERVAL;

            int spawned = 0, att = 0;
            while (spawned < SPLASH_COUNT && att < 20)
            {
                att++;
                float ox = ((float)rnd.NextDouble() - 0.5f) * R_NEAR * 2f;
                float oz = ((float)rnd.NextDouble() - 0.5f) * R_NEAR * 2f;
                int gY = world.GetHighestSolidBlockY((int)(playerPos.X + ox), (int)(playerPos.Z + oz));
                if (gY < playerPos.Y - 25 || gY > playerPos.Y + 5) continue;
                emitter.EmitRainSplash(new Vector3(playerPos.X + ox + (float)rnd.NextDouble(),
                                                    gY + 1.01f,
                                                    playerPos.Z + oz + (float)rnd.NextDouble()));
                spawned++;
                _splashCountThisTick += SPLASH_COUNT;
            }
        }

        public void Render(ShaderProgram shader, Camera cam, WorldTime time, float realTime)
        {
            if (time.RainIntensity < 0.01f) return;

            Matrix4 view = cam.GetViewMatrix();
            Vector3 camRight = new Vector3(view.Row0.X, view.Row1.X, view.Row2.X);
            Vector3 camUp = new Vector3(view.Row0.Y, view.Row1.Y, view.Row2.Y);
            Vector3 camFront = Vector3.Cross(camRight, camUp);

            int ptr = 0;
            int drawnRain = 0, drawnSnow = 0;

            // ---- ДОЖДЬ ----
            // Каждая капля: Y = spawnY - ((realTime * FALL + seed * cycleH) % cycleH)
            // cycleH = spawnY - groundY
            for (int i = 0; i < dropCount; i++)
            {
                ref Drop d = ref drops[i];
                float cycleH = d.SpawnY - d.GroundY;
                if (cycleH < 0.5f) continue;

                float phase = (realTime * RAIN_FALL_SPEED + d.Seed * cycleH) % cycleH;
                float y = Math.Max(d.SpawnY - phase, d.GroundY + RH0);

                // Лёгкий ветер по X
                float windScale = time.WindStrength * 8f; // макс 8 блоков/сек сноса
                float windX = time.WindDir.X * windScale;
                float windZ = time.WindDir.Y * windScale;
                Vector3 pos = new Vector3(
                    d.WorldX + windX * (phase / cycleH),
                    y,
                    d.WorldZ + windZ * (phase / cycleH));
                // Обновить billboard направление:
                Vector3 dir = new Vector3(windX, -cycleH, windZ).Normalized();

                // Fade у земли и у неба
                float t = phase / cycleH; // 0=верх 1=земля
                float alpha = 1f - MathF.Abs(t * 2f - 1f) * 0.5f;
                alpha *= time.RainIntensity;

                // LOD размер
                float rW, rH;
                if (d.Dist < R_NEAR) { rW = RW0; rH = RH0; }
                else if (d.Dist < R_MID) { rW = RW1; rH = RH1; alpha *= 0.75f; }
                else { rW = RW2; rH = RH2; alpha *= 0.45f; }

                // Billboard вдоль направления падения
                Vector3 right = Vector3.Cross(dir, camFront).Normalized();
                if (right.LengthSquared < 0.001f) right = camRight;

                Vector3 up = dir * rH;
                Vector3 rr = right * rW;

                WriteQuad(ref ptr, pos, rr, up, alpha, d.Seed);
                drawnRain++;
            }

            // ---- СНЕГ ----
            for (int i = 0; i < flakeCount; i++)
            {
                ref Drop d = ref flakes[i];
                float cycleH = d.SpawnY - d.GroundY;
                if (cycleH < 0.5f) continue;

                float phase = (realTime * SNOW_FALL_SPEED + d.Seed * cycleH) % cycleH;
                float y = d.SpawnY - phase;

                float phaseRad = d.Seed * 6.2831853f;
                float swirl = MathF.Sin(realTime * 1.1f + phaseRad) * 2.0f
                             + MathF.Sin(realTime * 0.7f + phaseRad + 1.4f) * 1.0f;
                float swirlZ = MathF.Cos(realTime * 0.9f + phaseRad + 0.8f) * 1.4f;

                float t = phase / cycleH;

                // Ветер смещает снежинки
                float wx = time.WindDir.X * time.WindStrength * 3f;
                float wz = time.WindDir.Y * time.WindStrength * 3f;
                Vector3 pos = new Vector3(
                    d.WorldX + swirl * t * 0.3f + wx * t,
                    y,
                    d.WorldZ + swirlZ * t * 0.3f + wz * t);

                float alpha = MathF.Min(t * 4f, 1f) * MathF.Min((1f - t) * 4f, 1f);
                alpha *= time.RainIntensity;

                // Вращающийся billboard
                float angle = realTime * (0.4f + d.Seed * 0.5f) + phaseRad;
                float s = MathF.Sin(angle), c = MathF.Cos(angle);
                Vector3 rAxis = (camRight * c + camUp * s) * SW;
                Vector3 uAxis = (camRight * -s + camUp * c) * SH;

                Vector3 bl = pos - rAxis - uAxis;
                Vector3 br = pos + rAxis - uAxis;
                Vector3 tr = pos + rAxis + uAxis;
                Vector3 tl = pos - rAxis + uAxis;

                WriteVert(ref ptr, bl, 0, 1, alpha, d.Seed);
                WriteVert(ref ptr, br, 1, 1, alpha, d.Seed);
                WriteVert(ref ptr, tr, 1, 0, alpha, d.Seed);
                WriteVert(ref ptr, tl, 0, 0, alpha, d.Seed);
                drawnSnow++;
            }

            if (drawnRain + drawnSnow == 0) return;

            GL.BindBuffer(BufferTarget.ArrayBuffer, vboId);
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, ptr * sizeof(float), verts);

            shader.Bind();
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Disable(EnableCap.CullFace);
            GL.DepthMask(false);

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
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fallSpeed"), 0f);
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
                // Снег идёт после дождя в том же буфере
                GL.DrawElements(PrimitiveType.Triangles, drawnSnow * 6, DrawElementsType.UnsignedInt,
                    drawnRain * 6 * sizeof(uint));
            }

            GL.DepthMask(true);
            GL.BindVertexArray(0);
            GL.Enable(EnableCap.CullFace);
        }

        private void WriteQuad(ref int ptr, Vector3 pos, Vector3 right, Vector3 up, float alpha, float seed)
        {
            WriteVert(ref ptr, pos - right - up * 0.5f, 0, 1, alpha, seed);
            WriteVert(ref ptr, pos + right - up * 0.5f, 1, 1, alpha, seed);
            WriteVert(ref ptr, pos + right + up * 0.5f, 1, 0, alpha, seed);
            WriteVert(ref ptr, pos - right + up * 0.5f, 0, 0, alpha, seed);
        }

        private void WriteVert(ref int ptr, Vector3 pos, float u, float v, float alpha, float seed)
        {
            verts[ptr++] = pos.X; verts[ptr++] = pos.Y; verts[ptr++] = pos.Z;
            verts[ptr++] = u; verts[ptr++] = v;
            verts[ptr++] = alpha; verts[ptr++] = seed;
        }
    }
}