using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenTK.Graphics.OpenGL4;

namespace EarthBound.Graphics
{
    internal class IBO
    {
        public int ID;
        public IBO(List<uint> data)
        {
            ID = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ID);
            GL.BufferData(BufferTarget.ElementArrayBuffer, data.Count * sizeof(uint), data.ToArray(), BufferUsageHint.StaticDraw);
        }

        public void Bind() { GL.BindBuffer(BufferTarget.ElementArrayBuffer, ID); }
        public void Unbind() { GL.BindBuffer(BufferTarget.ElementArrayBuffer, 0); }
        public void Delete() { GL.DeleteBuffer(ID); }
        public void UpdateData(List<uint> data)
        {
            Bind();
            var arr = data.ToArray();
            GL.BufferData(BufferTarget.ElementArrayBuffer, arr.Length * sizeof(uint), arr, BufferUsageHint.DynamicDraw);
        }
        public IBO(uint[] data)
        {
            ID = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ID);
            GL.BufferData(BufferTarget.ElementArrayBuffer, data.Length * sizeof(uint), data, BufferUsageHint.DynamicDraw);
        }
        public void UpdateData(uint[] data)
        {
            Bind();
            // Orphan the buffer first to prevent GPU stall
            GL.BufferData(BufferTarget.ElementArrayBuffer, data.Length * sizeof(uint), IntPtr.Zero, BufferUsageHint.DynamicDraw);
            // Upload actual data
            GL.BufferData(BufferTarget.ElementArrayBuffer, data.Length * sizeof(uint), data, BufferUsageHint.DynamicDraw);
        }
    }
}
