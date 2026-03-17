using System.Runtime.InteropServices;

namespace EarthBound.Graphics
{
    [StructLayout(LayoutKind.Sequential)]
    public struct DrawElementsIndirectCommand
    {
        public uint Count;         // Количество индексов для отрисовки
        public uint InstanceCount; // Количество инстансов (у нас 1)
        public uint FirstIndex;    // Смещение в индексном буфере
        public uint BaseVertex;    // Смещение вершин (оставим 0, т.к. индексы глобальные)
        public uint BaseInstance;  // Смещение инстансов (0)
    }
}