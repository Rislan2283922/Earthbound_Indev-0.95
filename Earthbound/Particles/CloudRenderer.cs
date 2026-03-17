using EarthBound.Graphics;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using EarthBound.World; // Для FastNoiseLite
using OpenTK.Graphics.OpenGL4;

namespace EarthBound.Particles
{
    public class CloudRenderer
    {
        private VAO vao;
        private VBO vboPos, vboColor;
        private IBO ibo;
        private int indexCount = 0;

        private FastNoiseLite noise;

        // Настройки облаков (как в Luanti)
        private const float CLOUD_HEIGHT = 140.0f;
        private const float CLOUD_THICKNESS = 6.0f; // Сделали чуть толще
        private const float CLOUD_SCALE = 12.0f; // СИЛЬНО УМЕНЬШИЛИ (чтобы форма была детальной)
        private const int RENDER_RADIUS = 32; // Увеличили радиус, так как ячейки стали меньше

        public float TargetCloudiness = 0.5f;
        public float CurrentCloudiness = 0.5f;
        public Vector2 CloudOffset = Vector2.Zero;

        private Vector2i lastGridPos = new Vector2i(int.MaxValue, int.MaxValue);
        private float lastCloudiness = -1;

        public void Initialize(TextureArray texArray)
        {
            noise = new FastNoiseLite(1337);
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFrequency(0.015f); // Плавность
            noise.SetFractalType(FastNoiseLite.FractalType.FBm); // Включили фракталы для "рваности"
            noise.SetFractalOctaves(3); // 3 слоя шума

            vao = new VAO();
            vboPos = new VBO(new List<Vector3>());
            vboColor = new VBO(new List<Vector3>());
            ibo = new IBO(new List<uint>());

            vao.Bind();
            vao.LinkToVAO(0, 3, vboPos);
            vao.LinkToVAO(1, 3, vboColor);
            vao.Unbind();
        }

        public void Update(float dt, Vector3 playerPos)
        {
            // Плавное изменение плотности
            CurrentCloudiness = MathHelper.Lerp(CurrentCloudiness, TargetCloudiness, dt * 0.5f);

            // Движение облаков со временем
            CloudOffset.X += dt * 1.5f;
            CloudOffset.Y += dt * 1.0f;

            // Вычисляем "сеточную" позицию камеры, чтобы меш генерировался по сетке (без дрожания)
            Vector2 absPos = new Vector2(playerPos.X - CloudOffset.X, playerPos.Z - CloudOffset.Y);
            Vector2i gridPos = new Vector2i(
                (int)MathF.Floor(absPos.X / CLOUD_SCALE),
                (int)MathF.Floor(absPos.Y / CLOUD_SCALE)
            );

            // Перестраиваем меш только если мы перешли в новую ячейку сетки или изменилась плотность
            if (gridPos != lastGridPos || MathF.Abs(CurrentCloudiness - lastCloudiness) > 0.05f)
            {
                BuildMesh(gridPos);
                lastGridPos = gridPos;
                lastCloudiness = CurrentCloudiness;
            }
        }

        private bool IsCloud(int gridX, int gridZ)
        {
            // Берем шум с учетом масштаба
            float n = noise.GetNoise(gridX * CLOUD_SCALE, gridZ * CLOUD_SCALE);
            n = (n + 1.0f) / 2.0f; // Нормализуем в 0..1

            // Чтобы облака были разными по размеру, немного смещаем порог
            float dynamicThreshold = CurrentCloudiness + (MathF.Sin(gridX * 0.1f) * 0.05f);
            return n < dynamicThreshold;
        }

        private void BuildMesh(Vector2i centerGrid)
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            // Цвета граней
            Vector3 colorTop = new Vector3(1.0f, 1.0f, 1.0f);
            Vector3 colorBottom = new Vector3(0.6f, 0.6f, 0.6f);
            Vector3 colorSide = new Vector3(0.8f, 0.8f, 0.8f);

            for (int x = -RENDER_RADIUS; x <= RENDER_RADIUS; x++)
            {
                for (int z = -RENDER_RADIUS; z <= RENDER_RADIUS; z++)
                {
                    int gx = centerGrid.X + x;
                    int gz = centerGrid.Y + z;

                    if (!IsCloud(gx, gz)) continue;

                    // Локальные координаты для меша (относительно centerGrid)
                    float minX = x * CLOUD_SCALE;
                    float minZ = z * CLOUD_SCALE;
                    float maxX = minX + CLOUD_SCALE;
                    float maxZ = minZ + CLOUD_SCALE;
                    float minY = CLOUD_HEIGHT;
                    float maxY = CLOUD_HEIGHT + CLOUD_THICKNESS;

                    // Оптимизация как в Luanti: рисуем грань, только если сосед пустой
                    bool noLeft = !IsCloud(gx - 1, gz);
                    bool noRight = !IsCloud(gx + 1, gz);
                    bool noBack = !IsCloud(gx, gz - 1);
                    bool noFront = !IsCloud(gx, gz + 1);

                    // Top
                    AddQuad(verts, colors, indices, ref idx, colorTop,
                        new Vector3(minX, maxY, maxZ), new Vector3(maxX, maxY, maxZ),
                        new Vector3(maxX, maxY, minZ), new Vector3(minX, maxY, minZ));

                    // Bottom
                    AddQuad(verts, colors, indices, ref idx, colorBottom,
                        new Vector3(minX, minY, minZ), new Vector3(maxX, minY, minZ),
                        new Vector3(maxX, minY, maxZ), new Vector3(minX, minY, maxZ));

                    // Sides
                    if (noLeft) AddQuad(verts, colors, indices, ref idx, colorSide,
                        new Vector3(minX, minY, minZ), new Vector3(minX, minY, maxZ),
                        new Vector3(minX, maxY, maxZ), new Vector3(minX, maxY, minZ));

                    if (noRight) AddQuad(verts, colors, indices, ref idx, colorSide,
                        new Vector3(maxX, minY, maxZ), new Vector3(maxX, minY, minZ),
                        new Vector3(maxX, maxY, minZ), new Vector3(maxX, maxY, maxZ));

                    if (noBack) AddQuad(verts, colors, indices, ref idx, colorSide,
                        new Vector3(maxX, minY, minZ), new Vector3(minX, minY, minZ),
                        new Vector3(minX, maxY, minZ), new Vector3(maxX, maxY, minZ));

                    if (noFront) AddQuad(verts, colors, indices, ref idx, colorSide,
                        new Vector3(minX, minY, maxZ), new Vector3(maxX, minY, maxZ),
                        new Vector3(maxX, maxY, maxZ), new Vector3(minX, maxY, maxZ));
                }
            }

            indexCount = indices.Count;

            if (indexCount > 0)
            {
                vao.Bind();
                vboPos.UpdateData(verts);
                vboColor.UpdateData(colors);
                ibo.UpdateData(indices);
                vao.Unbind();
            }
        }

        private void AddQuad(List<Vector3> v, List<Vector3> c, List<uint> i, ref uint idx, Vector3 color, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4)
        {
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            for (int j = 0; j < 4; j++) c.Add(color);
            i.Add(idx); i.Add(idx + 1); i.Add(idx + 2);
            i.Add(idx + 2); i.Add(idx + 3); i.Add(idx + 0);
            idx += 4;
        }

        public void Render(ShaderProgram cloudShader, Camera cam)
        {
            if (indexCount == 0) return;

            cloudShader.Bind();

            // Магия Luanti: мы привязываем меш к целочисленной сетке, 
            // а дробную часть движения камеры и облаков компенсируем через Model Matrix.
            float fractionX = CloudOffset.X % CLOUD_SCALE;
            float fractionZ = CloudOffset.Y % CLOUD_SCALE;

            // Вычисляем базовую позицию сетки в мировых координатах
            Vector2 absPos = new Vector2(cam.position.X - CloudOffset.X, cam.position.Z - CloudOffset.Y);
            float gridBaseX = MathF.Floor(absPos.X / CLOUD_SCALE) * CLOUD_SCALE;
            float gridBaseZ = MathF.Floor(absPos.Y / CLOUD_SCALE) * CLOUD_SCALE;

            // Сдвигаем модель в мир + добавляем смещение самих облаков
            Matrix4 model = Matrix4.CreateTranslation(gridBaseX + CloudOffset.X, 0, gridBaseZ + CloudOffset.Y);

            Matrix4 view = cam.GetViewMatrix();
            Matrix4 proj = cam.GetProjectionMatrix();

            GL.UniformMatrix4(GL.GetUniformLocation(cloudShader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(cloudShader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(cloudShader.ID, "projection"), true, ref proj);

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Enable(EnableCap.CullFace);
            GL.DepthMask(false); // Запрещаем облакам ломать Z-буфер для дождя

            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
            GL.DepthMask(true); // Включаем обратно
            // Отключаем запись в буфер глубины, чтобы облака не перекрывали прозрачную воду криво
            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();

        }
    }
}