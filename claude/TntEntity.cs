    using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    public class TntEntity : Entity
    {
        private float fuseTimer = 3.5f;
        private int audioSourceId = -1;
        private Camera cameraRef;
        private EarthBound.Audio.AudioSystem audioRef;
        private bool hasExploded = false;

        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;

        public TntEntity(Vector3 pos, EarthBound.Audio.AudioSystem audio, Camera cam, TextureArray texArray)
        {
            Position = pos;
            cameraRef = cam;
            audioRef = audio;
            Velocity = new Vector3(0, 3.0f, 0); // Легкий подскок при поджоге
            audioSourceId = audioRef.PlayFuse(pos); // Включаем звук шипения фитиля
            BuildMesh(texArray);
        }

        private void BuildMesh(TextureArray array)
        {
            int side = array.GetOrLoadLayer("blocks/utility/tnt_side.png");
            int bot = array.GetOrLoadLayer("blocks/utility/tnt_top.png");
            int top = array.GetOrLoadLayer("blocks/utility/tnt_top_activated.png"); // Новая текстура верха!

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();

            float s = 0.5f;

            void AddFace(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer, float shade)
            {
                uint start = (uint)verts.Count;
                verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);
                uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
                uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
                for (int i = 0; i < 4; i++) { colors.Add(new Vector3(shade)); lights.Add(new Vector2(15, 15)); }

                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
                indices.Add(start + 2);
                indices.Add(start + 3);
                indices.Add(start);
            }

            AddFace(new Vector3(-s, -s, s), new Vector3(s, -s, s), new Vector3(s, s, s), new Vector3(-s, s, s), side, 0.8f); // Front
            AddFace(new Vector3(s, -s, -s), new Vector3(-s, -s, -s), new Vector3(-s, s, -s), new Vector3(s, s, -s), side, 0.8f); // Back
            AddFace(new Vector3(-s, -s, -s), new Vector3(-s, -s, s), new Vector3(-s, s, s), new Vector3(-s, s, -s), side, 0.8f); // Left
            AddFace(new Vector3(s, -s, s), new Vector3(s, -s, -s), new Vector3(s, s, -s), new Vector3(s, s, s), side, 0.8f); // Right
            AddFace(new Vector3(-s, s, s), new Vector3(s, s, s), new Vector3(s, s, -s), new Vector3(-s, s, -s), top, 1.0f); // Top ACTIVATED
            AddFace(new Vector3(-s, -s, -s), new Vector3(s, -s, -s), new Vector3(s, -s, s), new Vector3(-s, -s, s), bot, 0.5f); // Bottom

            indexCount = indices.Count;
            vao = new VAO(); vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        public override void Update(float dt, WorldClass world)
        {
            fuseTimer -= dt;

            // Физика отскока
            Velocity.Y -= 20.0f * dt;
            Vector3 nextPos = Position + Velocity * dt;

            if (world.IsBlockSolid(nextPos.X, nextPos.Y - 0.5f, nextPos.Z))
            {
                Velocity.Y = -Velocity.Y * 0.3f; // Легкий отскок от земли
                Velocity.X *= 0.5f;
                Velocity.Z *= 0.5f;
                nextPos.Y = MathF.Floor(nextPos.Y) + 0.5f;
            }

            Position = nextPos;

            // ВЗРЫВ!
            if (fuseTimer <= 0 && !hasExploded)
            {
                hasExploded = true;
                IsDead = true;

                audioRef.StopSound(audioSourceId); // Глушим шипение
                audioRef.PlayExplosion(Position);  // Играем взрыв

                Delete();
                world.Explode(new Vector3i((int)Position.X, (int)Position.Y, (int)Position.Z));

                // Тряска камеры (дистанция влияет на силу)
                float dist = Vector3.Distance(Position, cameraRef.position);
                if (dist < 30.0f)
                {
                    float shakeForce = (30.0f - dist) / 10.0f;
                    cameraRef.AddShake(0.5f, shakeForce);
                }
            }
        }

        public override void Render(ShaderProgram shader, TextureArray array)
        {
            // Плавно расширяем перед взрывом для эффекта напряжения (пульсация)
            float scale = 1.0f + (MathF.Sin(fuseTimer * 20f) * 0.05f * (3.5f - fuseTimer));
            Matrix4 model = Matrix4.CreateScale(scale) * Matrix4.CreateTranslation(Position);

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            vao.Bind(); ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
        }

        public void Delete()
        {
            vao?.Delete(); vboPos?.Delete(); vboUV?.Delete(); vboColor?.Delete(); vboLight?.Delete(); ibo?.Delete();
        }
    }
}