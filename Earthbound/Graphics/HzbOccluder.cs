using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    /// <summary>
    /// CPU-side Hierarchical Z-Buffer аппроксимация.
    /// Хранит грубую 2D-сетку минимальных глубин (ближайшие непрозрачные чанки),
    /// и отсекает чанки, которые полностью за ними.
    /// </summary>
    public class HzbOccluder
    {
        private const int GRID_W = 32;
        private const int GRID_H = 18;

        // Минимальная глубина (ближайший чанк) в каждой ячейке экранного грида
        private float[] _minDepth = new float[GRID_W * GRID_H];
        private bool[] _opaque = new bool[GRID_W * GRID_H];

        private Matrix4 _viewProj;
        private float _screenW, _screenH;

        public void Begin(Matrix4 viewProjection, float screenW, float screenH)
        {
            _viewProj = viewProjection;
            _screenW = screenW;
            _screenH = screenH;

            Array.Fill(_minDepth, float.MaxValue);
            Array.Fill(_opaque, false);
        }

        /// <summary>
        /// Регистрируем ближний непрозрачный чанк как окклюдер.
        /// Вызывать front-to-back ПЕРЕД проверкой дальних.
        /// </summary>
        public void AddOccluder(Vector3 chunkMin, Vector3 chunkMax, float distSq)
        {
            if (!ProjectAABB(chunkMin, chunkMax, out int x0, out int y0, out int x1, out int y1, out float depth))
                return;

            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int idx = y * GRID_W + x;
                    if (depth < _minDepth[idx])
                    {
                        _minDepth[idx] = depth;
                        _opaque[idx] = true;
                    }
                }
        }

        /// <summary>
        /// Возвращает true если чанк ГАРАНТИРОВАННО окклюдирован (можно скипать).
        /// </summary>
        public bool IsOccluded(Vector3 chunkMin, Vector3 chunkMax, float distSq)
        {
            // Ближние чанки никогда не отсекаем (они сами окклюдеры)
            if (distSq < (32f * 32f)) return false;

            if (!ProjectAABB(chunkMin, chunkMax, out int x0, out int y0, out int x1, out int y1, out float depth))
                return false;

            // Чанк окклюдирован только если ВСЕ ячейки покрыты ближайшим непрозрачным
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int idx = y * GRID_W + x;
                    if (!_opaque[idx] || _minDepth[idx] >= depth)
                        return false;
                }
            return true;
        }

        private bool ProjectAABB(Vector3 min, Vector3 max,
            out int gx0, out int gy0, out int gx1, out int gy1, out float minDepth)
        {
            gx0 = gy0 = gx1 = gy1 = 0;
            minDepth = float.MaxValue;

            // Проецируем все 8 углов AABB
            ReadOnlySpan<Vector3> corners = stackalloc Vector3[8]
            {
                new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z),
                new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z),
                new(min.X, min.Y, max.Z), new(max.X, min.Y, max.Z),
                new(min.X, max.Y, max.Z), new(max.X, max.Y, max.Z),
            };

            float sxMin = float.MaxValue, sxMax = float.MinValue;
            float syMin = float.MaxValue, syMax = float.MinValue;
            bool anyVisible = false;

            foreach (var c in corners)
            {
                Vector4 clip = new Vector4(c, 1.0f) * _viewProj;
                if (clip.W <= 0.001f) continue; // За камерой

                float invW = 1.0f / clip.W;
                float ndcX = clip.X * invW;
                float ndcY = clip.Y * invW;
                float ndcZ = clip.Z * invW;

                if (ndcZ > 1.0f) continue; // За far plane

                float sx = (ndcX * 0.5f + 0.5f) * GRID_W;
                float sy = (1.0f - (ndcY * 0.5f + 0.5f)) * GRID_H;

                sxMin = MathF.Min(sxMin, sx);
                sxMax = MathF.Max(sxMax, sx);
                syMin = MathF.Min(syMin, sy);
                syMax = MathF.Max(syMax, sy);

                minDepth = MathF.Min(minDepth, ndcZ);
                anyVisible = true;
            }

            if (!anyVisible) return false;

            gx0 = Math.Clamp((int)MathF.Floor(sxMin), 0, GRID_W - 1);
            gx1 = Math.Clamp((int)MathF.Ceiling(sxMax), 0, GRID_W - 1);
            gy0 = Math.Clamp((int)MathF.Floor(syMin), 0, GRID_H - 1);
            gy1 = Math.Clamp((int)MathF.Ceiling(syMax), 0, GRID_H - 1);

            return gx0 <= gx1 && gy0 <= gy1;
        }
    }
}