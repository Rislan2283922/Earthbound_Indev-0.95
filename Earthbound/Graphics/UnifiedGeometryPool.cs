using System;
using System.Collections.Concurrent;
using OpenTK.Graphics.OpenGL4;

namespace EarthBound.Graphics
{
    public class UnifiedGeometryPool
    {
        private int ssboId;
        private int eboId;
        private int vaoId;

        public int MaxChunks { get; private set; }
        public int MaxVerticesPerChunk { get; private set; }
        public int MaxIndicesPerChunk { get; private set; }

        private ConcurrentQueue<int> freeSlots = new ConcurrentQueue<int>();
        private int[] indexCounts;

        public UnifiedGeometryPool(int maxChunks, int maxVertsPerChunk = 25000, int maxIndsPerChunk = 35000)
        {
            MaxChunks = maxChunks;
            MaxVerticesPerChunk = maxVertsPerChunk;
            MaxIndicesPerChunk = maxIndsPerChunk;
            indexCounts = new int[maxChunks];

            for (int i = 0; i < maxChunks; i++) freeSlots.Enqueue(i);

            vaoId = GL.GenVertexArray();

            ssboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboId);
            long ssboSize = (long)maxChunks * maxVertsPerChunk * 2 * sizeof(uint);
            GL.BufferData(BufferTarget.ShaderStorageBuffer, (IntPtr)ssboSize, IntPtr.Zero, BufferUsageHint.DynamicDraw);

            eboId = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, eboId);
            long eboSize = (long)maxChunks * maxIndsPerChunk * sizeof(uint);
            GL.BufferData(BufferTarget.ElementArrayBuffer, (IntPtr)eboSize, IntPtr.Zero, BufferUsageHint.DynamicDraw);
        }

        public int AllocateSlot(uint[] vertices, uint[] indices)
        {
            if (vertices.Length / 2 > MaxVerticesPerChunk || indices.Length > MaxIndicesPerChunk)
            {
                Console.WriteLine($"[POOL ERROR] Chunk too big! Verts: {vertices.Length / 2}/{MaxVerticesPerChunk}, Inds: {indices.Length}/{MaxIndicesPerChunk}");
                return -1;
            }
            if (freeSlots.TryDequeue(out int slotId))
            {
                UpdateSlot(slotId, vertices, indices);
                return slotId;
            }
            return -1;
        }

        public void UpdateSlot(int slotId, uint[] vertices, uint[] indices)
        {
            indexCounts[slotId] = indices.Length;

            uint vertexOffset = (uint)(slotId * MaxVerticesPerChunk);
            uint[] offsetIndices = new uint[indices.Length];
            for (int i = 0; i < indices.Length; i++) offsetIndices[i] = indices[i] + vertexOffset;

            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboId);
            IntPtr vOffset = (IntPtr)(slotId * MaxVerticesPerChunk * 2 * sizeof(uint));
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer, vOffset, vertices.Length * sizeof(uint), vertices);

            GL.BindBuffer(BufferTarget.ElementArrayBuffer, eboId);
            IntPtr iOffset = (IntPtr)(slotId * MaxIndicesPerChunk * sizeof(uint));
            GL.BufferSubData(BufferTarget.ElementArrayBuffer, iOffset, offsetIndices.Length * sizeof(uint), offsetIndices);
        }

        public void FreeSlot(int slotId)
        {
            if (slotId >= 0) freeSlots.Enqueue(slotId);
        }

        // Биндим мега-буфер ОДИН раз за кадр!
        public void BindBuffers()
        {
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, ssboId);
            GL.BindVertexArray(vaoId);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, eboId);
        }

        // Моментальный вызов отрисовки со смещением
        public void DrawSlot(int slotId)
        {
            if (indexCounts[slotId] > 0)
            {
                IntPtr indexOffset = (IntPtr)(slotId * MaxIndicesPerChunk * sizeof(uint));
                GL.DrawElements(PrimitiveType.Triangles, indexCounts[slotId], DrawElementsType.UnsignedInt, indexOffset);
            }
        }
    }
}