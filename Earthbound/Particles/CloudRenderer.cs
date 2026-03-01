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
        private const float CLOUD_SIZE = 12.0f;     // УМЕНЬШИЛИ! Было 32. Теперь облака аккуратные
        private const float CLOUD_HEIGHT = 4.0f;    // Сделали их чуть более плоскими
        private const float CLOUD_Y = 140.0f;       // Высота полета
        private const int RADIUS = 24;              // УВЕЛИЧИЛИ РАДИУС! Теперь их много (24*24 сетка)

        // --- СИСТЕМА ПОГОДЫ ---
        public float CurrentCloudiness { get; private set; } = 0.4f;
        public float TargetCloudiness { get; set; } = 0.4f;

        private Vector2 cloudOffset = Vector2.Zero;
        private Vector2 baseSpeed = new Vector2(2.5f, 1.0f); // Ветер
        private float transitionSpeedMult = 1.0f;

        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount = 0;
        private bool needRemesh = true;

        private Vector2i lastCameraCell = new Vector2i(-9999, -9999);
        private int cloudTextureLayer = 0;

        public void Initialize(TextureArray array)
        {
            cloudTextureLayer = array.GetOrLoadLayer("etc_like_sky/cloud.png");
            vao = new VAO();
        }

        public void Update(float dt, Vector3 cameraPos)
        {
            // Плавная смена погоды и УСКОРЕНИЕ ветра
            if (MathF.Abs(CurrentCloudiness - TargetCloudiness) > 0.005f)
            {
                CurrentCloudiness = MathHelper.Lerp(CurrentCloudiness, TargetCloudiness, dt * 0.3f);
                transitionSpeedMult = MathHelper.Lerp(transitionSpeedMult, 15.0f, dt * 1.5f); // Резко ускоряем
                needRemesh = true;
            }
            else
            {
                CurrentCloudiness = TargetCloudiness;
                transitionSpeedMult = MathHelper.Lerp(transitionSpeedMult, 1.0f, dt * 0.5f); // Плавно замедляем
            }

            cloudOffset += baseSpeed * transitionSpeedMult * dt;

            Vector2i currentCell = new Vector2i(
                (int)MathF.Floor(cameraPos.X / CLOUD_SIZE),
                (int)MathF.Floor(cameraPos.Z / CLOUD_SIZE)
            );

            if (currentCell != lastCameraCell)
            {
                lastCameraCell = currentCell;
                needRemesh = true;
            }
        }

        // Шум теперь ПРИВЯЗАН К МИРУ. Облака больше не будут "появляться из ниоткуда"
        private bool IsCloud(int cellX, int cellZ)
        {
            if (CurrentCloudiness <= 0.0f) return false;
            if (CurrentCloudiness >= 1.0f) return true;

            float wx = cellX * CLOUD_SIZE + cloudOffset.X;
            float wz = cellZ * CLOUD_SIZE + cloudOffset.Y;

            float scale = 0.008f;
            float n = MathF.Sin(wx * scale) + MathF.Sin(wz * scale) + MathF.Sin((wx + wz) * scale * 1.2f) * 0.5f;
            n = (n + 2.5f) / 5.0f;

            return n < CurrentCloudiness;
        }

        public void Render(ShaderProgram shader, Camera cam, TextureArray array)
        {
            if (CurrentCloudiness <= 0) return;

            if (needRemesh)
            {
                BuildMesh();
                needRemesh = false;
            }

            if (indexCount == 0 || vao == null) return;

            // --- ИСПРАВЛЕНИЕ "ВЫВЕРНУТЫХ" ОБЛАКОВ ---
            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true); // ВАЖНО! Разрешаем облакам перекрывать друг друга
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.Enable(EnableCap.Blend);

            shader.Bind();

            // Оставляем только дробную часть сдвига для плавности (остальное делает смена ячеек)
            Vector3 smoothOffset = new Vector3(
                -(cloudOffset.X % CLOUD_SIZE),
                0,
                -(cloudOffset.Y % CLOUD_SIZE)
            );

            Matrix4 model = Matrix4.CreateTranslation(smoothOffset);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            array.Bind();

            vao.Bind();
            ibo.Bind(); // ВАЖНО: В прошлом коде я забыл эту строчку, поэтому ничего не рисовалось!
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            ibo.Unbind();
            vao.Unbind();
        }

        private void BuildMesh()
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            Vector3 colTop = Vector3.One;
            Vector3 colSide = new Vector3(0.85f);
            Vector3 colBot = new Vector3(0.70f);

            for (int x = -RADIUS; x <= RADIUS; x++)
            {
                for (int z = -RADIUS; z <= RADIUS; z++)
                {
                    int cx = lastCameraCell.X + x;
                    int cz = lastCameraCell.Y + z;

                    if (!IsCloud(cx, cz)) continue;

                    float px = cx * CLOUD_SIZE;
                    float pz = cz * CLOUD_SIZE;
                    float py = CLOUD_Y;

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

                    void AddQuad(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 color)
                    {
                        verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);

                        // --- ИСПРАВЛЕНИЕ СЕТКИ НА НЕБЕ ---
                        // Сужаем UV на 1%, чтобы не цеплять соседние пиксели атласа
                        uvs.Add(new Vector3(0.01f, 0.01f, cloudTextureLayer));
                        uvs.Add(new Vector3(0.99f, 0.01f, cloudTextureLayer));
                        uvs.Add(new Vector3(0.99f, 0.99f, cloudTextureLayer));
                        uvs.Add(new Vector3(0.01f, 0.99f, cloudTextureLayer));

                        for (int i = 0; i < 4; i++)
                        {
                            colors.Add(color);
                            lights.Add(new Vector2(15, 15));
                        }

                        indices.Add(idx); indices.Add(idx + 1); indices.Add(idx + 2);
                        indices.Add(idx + 2); indices.Add(idx + 3); indices.Add(idx);
                        idx += 4;
                    }

                    // Рисуем грани с правильным порядком вершин (чтобы CullFace их не сбрил)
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

            if (vboPos != null) vboPos.Delete();
            if (vboUV != null) vboUV.Delete();
            if (vboColor != null) vboColor.Delete();
            if (vboLight != null) vboLight.Delete();
            if (ibo != null) ibo.Delete();

            vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);

            ibo = new IBO(indices);
            vao.Unbind();
        }
    }
}