using SharpGLTF.Schema2;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.Graphics.Model
{
    public static class ModelCache
    {
        public static List<Vector3> Vertices = new List<Vector3>();
        public static List<Vector3> UVs = new List<Vector3>();
        public static List<uint> Indices = new List<uint>();
        public static bool IsLoaded = false;

        public static void LoadModel(string path, float scale, Vector3 offset)
        {
            if (IsLoaded) return;
            var model = SharpGLTF.Schema2.ModelRoot.Load(path);
            var primitive = model.LogicalMeshes[0].Primitives[0];

            var posList = primitive.GetVertexAccessor("POSITION").AsVector3Array();
            var uvList = primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array();
            var indList = primitive.GetIndexAccessor().AsIndicesArray();

            for (int i = 0; i < posList.Count; i++)
            {
                Vertices.Add(new Vector3(posList[i].X, posList[i].Y, posList[i].Z) * scale + offset);
                // Оставляем слой текстуры пустым (0), мы назначим его при сборке чанка
                UVs.Add(new Vector3(uvList[i].X, 1f - uvList[i].Y, 0));
            }
            for (int i = 0; i < indList.Count; i++) Indices.Add(indList[i]);
            IsLoaded = true;
        }
    }
}