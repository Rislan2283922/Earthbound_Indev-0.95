using SharpGLTF.Schema2;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System.Linq;

namespace EarthBound.Graphics.Model
{
    public class CachedModel
    {
        public List<Vector3> Vertices = new List<Vector3>();
        public List<Vector3> UVs = new List<Vector3>();
        public List<uint> Indices = new List<uint>();
        public int TextureLayer = 0; // Слой текстуры, привязанный к этой модели
    }

    public static class ModelCache
    {
        private static Dictionary<string, CachedModel> _cache = new Dictionary<string, CachedModel>();

        public static CachedModel LoadModel(string path, float scale, Vector3 offset, TextureArray texArray)
        {
            // Если модель уже загружена — моментально отдаем её из кэша
            if (_cache.ContainsKey(path)) return _cache[path];

            var model = SharpGLTF.Schema2.ModelRoot.Load(path);
            var primitive = model.LogicalMeshes[0].Primitives[0];

            var posList = primitive.GetVertexAccessor("POSITION").AsVector3Array();
            var uvList = primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array();
            var indList = primitive.GetIndexAccessor().AsIndicesArray();

            CachedModel cached = new CachedModel();

            // 1. ИЗВЛЕКАЕМ ВСТРОЕННУЮ ТЕКСТУРУ ИЗ GLB (если она там есть)
            if (model.LogicalImages.Count > 0)
            {
                var imageBytes = model.LogicalImages[0].Content.Content.ToArray();
                string texKey = path + "_embedded_tex"; // Уникальный ключ для текстуры
                cached.TextureLayer = texArray.LoadLayerFromMemory(texKey, imageBytes);
            }

            // 2. ИЗВЛЕКАЕМ ГЕОМЕТРИЮ
            for (int i = 0; i < posList.Count; i++)
            {
                cached.Vertices.Add(new Vector3(posList[i].X, posList[i].Y, posList[i].Z) * scale + offset);
                // Записываем UV, но слой оставляем 0, он применится при рендере
                cached.UVs.Add(new Vector3(uvList[i].X, 1f - uvList[i].Y, 0));
            }

            for (int i = 0; i < indList.Count; i++)
            {
                cached.Indices.Add(indList[i]);
            }

            _cache[path] = cached;
            return cached;
        }
    }
}