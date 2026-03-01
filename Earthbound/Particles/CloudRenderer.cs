using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using OpenTK.Graphics.OpenGL4;
using EarthBound.Graphics;

namespace EarthBound.Particles
{
    public class CloudRenderer
    {
        // --- НАСТРОЙКИ ОБЛАКОВ ---
        private const float CLOUD_SIZE = 32.0f;     // Размер одного "блока" облака (очень большие, как в Minetest)
        private const float CLOUD_HEIGHT = 8.0f;    // Толщина облака
        private const float CLOUD_Y = 160.0f;       // Высота, на которой они летят
        private const int RADIUS = 14;              // Дальность прорисовки облаков (в блоках облаков)

        // --- СИСТЕМА ПОГОДЫ ---
        public float CurrentCloudiness { get; private set; } = 0.4f; // Текущая облачность (0.0 - 1.0)
        public float TargetCloudiness { get; set; } = 0.4f;          // Целевая облачность (меняй её для смены погоды)

        private Vector2 cloudOffset = Vector2.Zero; // Глобальный сдвиг облаков ветром
        private Vector2 baseSpeed = new Vector2(1.5f, 0.5f); // Стандартная скорость ветра
        private float transitionSpeedMult = 1.0f;   // Множитель ускорения при смене погоды

        // Мешинг OpenGL
        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount = 0;
        private bool needRemesh = true;

        private Vector2i lastCameraCell = new Vector2i(-9999, -9999);
        private int cloudTextureLayer = 0;

        public void Initialize(TextureArray array)
        {
            // Загружаем ту самую текстуру
            cloudTextureLayer = array.GetOrLoadLayer("etc_like_sky/cloud.png");
            vao = new VAO();
            Console.WriteLine($"[CLOUDS] Initialized. Texture Layer: {cloudTextureLayer}");
        }

        public void Update(float dt, Vector3 cameraPos)
        {
            // --- ЛОГИКА УСКОРЕНИЯ ВЕТРА ПРИ СМЕНЕ ПОГОДЫ ---
            if (MathF.Abs(CurrentCloudiness - TargetCloudiness) > 0.005f)
            {
                // Плавно меняем плотность
                CurrentCloudiness = MathHelper.Lerp(CurrentCloudiness, TargetCloudiness, dt * 0.3f);

                // РЕЗКО ускоряем ветер, чтобы старые облака "улетели", а новые быстро натянулись
                transitionSpeedMult = MathHelper.Lerp(transitionSpeedMult, 20.0f, dt * 1.5f);
                needRemesh = true; // Перестраиваем меш, т.к. форма облаков меняется на ходу
            }
            else
            {
                // Погода установилась - плавно замедляем ветер обратно
                CurrentCloudiness = TargetCloudiness;
                transitionSpeedMult = MathHelper.Lerp(transitionSpeedMult, 1.0f, dt * 0.5f);
            }

            // Двигаем облака
            cloudOffset += baseSpeed * transitionSpeedMult * dt;

            // Проверяем, не перешла ли камера в следующий "облачный чанк"
            Vector2i currentCell = new Vector2i(
                (int)MathF.Floor(cameraPos.X / CLOUD_SIZE),
                (int)MathF.Floor(cameraPos.Z / CLOUD_SIZE)
            );

            if (currentCell != lastCameraCell)
            {
                lastCameraCell = currentCell;
                needRemesh = true; // Перестраиваем, чтобы облака генерировались впереди игрока
            }
        }

        // Псевдорандом для формы облаков
        private bool IsCloud(int cx, int cz)
        {
            if (CurrentCloudiness <= 0.0f) return false;
            if (CurrentCloudiness >= 1.0f) return true;

            // Смещаем чтение шума на основе ветра, чтобы облака реально "плыли"
            float sampleX = cx + (cloudOffset.X / CLOUD_SIZE);
            float sampleZ = cz + (cloudOffset.Y / CLOUD_SIZE);

            // Мягкий синусоидальный шум для органичной формы
            float n = MathF.Sin(sampleX * 0.3f) + MathF.Sin(sampleZ * 0.3f) +
                      MathF.Sin(sampleX * 0.7f + sampleZ * 0.1f) * 0.5f;

            // Нормализуем и применяем порог облачности
            n = (n + 2.5f) / 5.0f;
            return n < CurrentCloudiness;
        }

        public void Render(ShaderProgram shader, Camera cam, TextureArray array)
        {
            if (CurrentCloudiness <= 0) return;

            if (needRemesh)
            {
                BuildMesh(cam.position);
                needRemesh = false;
            }

            if (indexCount == 0 || vao == null) return;

            // Подготавливаем рендер (полупрозрачность, отключаем куллинг)
            GL.Enable(EnableCap.Blend);
            GL.Disable(EnableCap.CullFace);
            GL.DepthMask(false); // Чтобы облака не перекрывали друг друга криво

            shader.Bind();

            // Плавное движение модели облаков между "клетками" сетки
            Vector3 smoothOffset = new Vector3(
                -(cloudOffset.X % CLOUD_SIZE),
                0,
                -(cloudOffset.Y % CLOUD_SIZE)
            );

            Matrix4 model = Matrix4.CreateTranslation(smoothOffset);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            array.Bind();

            // === ВОТ ТОТ САМЫЙ ФИКС ===
            vao.Bind();
            ibo.Bind(); // Без этого OpenGL рисовал пустоту!
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            ibo.Unbind();
            vao.Unbind();
            // ==========================

            GL.DepthMask(true);
            GL.Enable(EnableCap.CullFace);
        }

        private void BuildMesh(Vector3 cameraPos)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            // Цвета для объема (чтобы облако не было плоским куском мыла)
            Vector3 colTop = Vector3.One;
            Vector3 colSide = new Vector3(0.85f);
            Vector3 colBot = new Vector3(0.70f);

            int startX = lastCameraCell.X - RADIUS;
            int startZ = lastCameraCell.Y - RADIUS;

            for (int x = -RADIUS; x <= RADIUS; x++)
            {
                for (int z = -RADIUS; z <= RADIUS; z++)
                {
                    int cx = startX + x + RADIUS;
                    int cz = startZ + z + RADIUS;

                    if (!IsCloud(cx, cz)) continue;

                    // Координаты блока
                    float px = (lastCameraCell.X + x) * CLOUD_SIZE;
                    float pz = (lastCameraCell.Y + z) * CLOUD_SIZE;
                    float py = CLOUD_Y;

                    // Culling - не рисуем грани, которые касаются других облаков
                    bool cTop = true;
                    bool cBot = true;
                    bool cLeft = !IsCloud(cx - 1, cz);
                    bool cRight = !IsCloud(cx + 1, cz);
                    bool cFront = !IsCloud(cx, cz + 1);
                    bool cBack = !IsCloud(cx, cz - 1);

                    Vector3 p000 = new Vector3(px, py, pz);
                    Vector3 p100 = new Vector3(px + CLOUD_SIZE, py, pz);
                    Vector3 p110 = new Vector3(px + CLOUD_SIZE, py + CLOUD_HEIGHT, pz);
                    Vector3 p010 = new Vector3(px, py + CLOUD_HEIGHT, pz);
                    Vector3 p001 = new Vector3(px, py, pz + CLOUD_SIZE);
                    Vector3 p101 = new Vector3(px + CLOUD_SIZE, py, pz + CLOUD_SIZE);
                    Vector3 p111 = new Vector3(px + CLOUD_SIZE, py + CLOUD_HEIGHT, pz + CLOUD_SIZE);
                    Vector3 p011 = new Vector3(px, py + CLOUD_HEIGHT, pz + CLOUD_SIZE);

                    // Метод добавления квада с текстурой
                    void AddQuad(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 color)
                    {
                        verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);

                        // Тайлинг текстуры, чтобы cloud.png ложилась красиво и повторялась
                        float t = CLOUD_SIZE / 16.0f;
                        uvs.Add(new Vector3(0, 0, cloudTextureLayer));
                        uvs.Add(new Vector3(t, 0, cloudTextureLayer));
                        uvs.Add(new Vector3(t, t, cloudTextureLayer));
                        uvs.Add(new Vector3(0, t, cloudTextureLayer));

                        for (int i = 0; i < 4; i++)
                        {
                            colors.Add(color);
                            lights.Add(new Vector2(15, 15)); // Облака всегда светлые
                        }

                        indices.Add(idx); indices.Add(idx + 1); indices.Add(idx + 2);
                        indices.Add(idx + 2); indices.Add(idx + 3); indices.Add(idx);
                        idx += 4;
                    }

                    // Собираем кубик облака
                    if (cTop) AddQuad(p011, p111, p110, p010, colTop);
                    if (cBot) AddQuad(p000, p100, p101, p001, colBot);
                    if (cLeft) AddQuad(p001, p011, p010, p000, colSide);
                    if (cRight) AddQuad(p100, p110, p111, p101, colSide);
                    if (cFront) AddQuad(p101, p111, p011, p001, colSide);
                    if (cBack) AddQuad(p000, p010, p110, p100, colSide);
                }
            }

            indexCount = indices.Count;
            if (indexCount == 0) return;

            // Чистим старые буферы
            if (vboPos != null) vboPos.Delete();
            if (vboUV != null) vboUV.Delete();
            if (vboColor != null) vboColor.Delete();
            if (vboLight != null) vboLight.Delete();
            if (ibo != null) ibo.Delete();

            // Заливаем в видеокарту
            vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);

            vao.Bind(); // Убеждаемся, что VAO активен
            ibo = new IBO(indices);
            vao.Unbind();
        }
    }
}