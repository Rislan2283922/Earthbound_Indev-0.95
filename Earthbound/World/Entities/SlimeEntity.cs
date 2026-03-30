using EarthBound.Graphics;
using EarthBound.World.AI;
using EarthBound.World.AI.Goals;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    public class SlimeEntity : MobEntity
    {
        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;

        private float _squishTimer = 0f;
        private float _squishY = 1f;
        private float _squishXZ = 1f;

        private float jumpCooldown = 0f;

        protected override float AttackDamage => 3f;
        protected override float KnockbackForce => 5f;

        public SlimeEntity(Vector3 spawnPos, TextureArray texArray, Camera player)
        {
            Width = 0.85f;
            Height = 0.85f;

            Health = MaxHealth = 15f;
            Position = spawnPos;
            Velocity = Vector3.Zero;

            SetPlayer(player);
            SetupBrain();
            BuildMesh(texArray);
        }

        protected override void SetupBrain()
        {
            Brain.AddGoal(new SwimGoal(), priority: 0);
            Brain.AddGoal(new PanicGoal(panicDuration: 4f, speed: 5f), priority: 1);
            Brain.AddGoal(new MeleeAttackGoal(aggroRange: 16f, attackRange: 1.4f, attackCooldown: 1.5f, speed: 4.2f), priority: 2);
            Brain.AddGoal(new LookAtPlayerGoal(lookRange: 8f), priority: 3);
            Brain.AddGoal(new WanderGoal(wanderRadius: 12f, pauseMin: 2f, pauseMax: 5f), priority: 4);
        }

        public override void BuildMesh(TextureArray texArray)
        {
            int layer = texArray.GetOrLoadLayer("textures/entity/TestMob/slime.png");

            var verts = new List<Vector3>();
            var uvs = new List<Vector3>();
            var colors = new List<Vector3>();
            var lights = new List<Vector2>();
            var indices = new List<uint>();

            float s = Height / 2f;

            void Face(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, float u1, float v1, float u2, float v2, float shade)
            {
                uint start = (uint)verts.Count;
                verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);

                uvs.Add(new Vector3(u1, v2, layer)); uvs.Add(new Vector3(u2, v2, layer));
                uvs.Add(new Vector3(u2, v1, layer)); uvs.Add(new Vector3(u1, v1, layer));

                for (int i = 0; i < 4; i++) { colors.Add(new Vector3(shade)); lights.Add(new Vector2(15, 15)); }

                indices.AddRange(new uint[6] { start, start + 1, start + 2, start + 2, start + 3, start });
            }

            Face(new Vector3(-s, -s, s), new Vector3(s, -s, s), new Vector3(s, s, s), new Vector3(-s, s, s),
                 16f / 64f, 16f / 32f, 32f / 64f, 32f / 32f, 1.0f);   // Front
            Face(new Vector3(s, -s, -s), new Vector3(-s, -s, -s), new Vector3(-s, s, -s), new Vector3(s, s, -s),
                 48f / 64f, 16f / 32f, 64f / 64f, 32f / 32f, 0.8f);   // Back
            Face(new Vector3(-s, -s, -s), new Vector3(-s, -s, s), new Vector3(-s, s, s), new Vector3(-s, s, -s),
                 32f / 64f, 16f / 32f, 48f / 64f, 32f / 32f, 0.9f);   // Left
            Face(new Vector3(s, -s, s), new Vector3(s, -s, -s), new Vector3(s, s, -s), new Vector3(s, s, s),
                 0f, 16f / 32f, 16f / 64f, 32f / 32f, 0.9f);   // Right
            Face(new Vector3(-s, s, s), new Vector3(s, s, s), new Vector3(s, s, -s), new Vector3(-s, s, -s),
                 16f / 64f, 0f, 32f / 64f, 16f / 32f, 1.0f);   // Top
            Face(new Vector3(-s, -s, -s), new Vector3(s, -s, -s), new Vector3(s, -s, s), new Vector3(-s, -s, s),
                 32f / 64f, 0f, 48f / 64f, 16f / 32f, 0.5f);   // Bottom

            indexCount = indices.Count;
            vao = new VAO(); vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        // ЛОГИКА ПРЫЖКА СЛАЙМА
        protected override void OnUpdateMovement(float dt, WorldClass world)
        {
            // Отключаем прямое управление скоростью от мозга, но даем ему подумать
            Vector3 preVel = Velocity;
            Brain.Tick(dt, world, GetCurrentPlayer(world));
            Velocity = preVel;

            bool onGround = world.IsBlockSolid(Position.X, Position.Y - Height / 2f - 0.05f, Position.Z);

            if (onGround)
            {
                // На земле слайм жестко тормозит
                Velocity.X *= 0.1f;
                Velocity.Z *= 0.1f;

                if (jumpCooldown > 0f) jumpCooldown -= dt;

                // Прыжок в сторону цели от ИИ
                Vector3 dir = Brain.MoveTarget - Position;
                dir.Y = 0;

                if (dir.LengthSquared > 0.5f && jumpCooldown <= 0f)
                {
                    dir.Normalize();
                    Velocity.Y = 6.5f;
                    Velocity.X = dir.X * 5.0f;
                    Velocity.Z = dir.Z * 5.0f;

                    jumpCooldown = 1.0f + (float)new Random().NextDouble() * 1.5f;
                    Yaw = MathF.Atan2(dir.X, dir.Z) * (180f / MathF.PI);
                }
            }

            // Анимация сплющивания
            bool nowOnGround = world.IsBlockSolid(Position.X, Position.Y - Height / 2f - 0.05f, Position.Z);
            if (!onGround && nowOnGround)
            {
                _squishTimer = 0.25f;
                _squishY = 0.55f;
                _squishXZ = 1.35f;
            }
            else if (onGround && !nowOnGround)
            {
                _squishY = 1.35f;
                _squishXZ = 0.75f;
                _squishTimer = 0.18f;
            }

            if (_squishTimer > 0f)
            {
                _squishTimer -= dt;
                float t = MathF.Max(0, _squishTimer) / 0.25f;
                _squishY = Lerp(1f, _squishY, t);
                _squishXZ = Lerp(1f, _squishXZ, t);
            }
            else
            {
                _squishY = _squishXZ = 1f;
            }
        }

        public override void Render(ShaderProgram shader, TextureArray texArray)
        {
            if (vao == null) return;

            float flash = HurtTimer > 0 ? 0.65f : 0.0f;
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), new Vector4(1, 0, 0, flash));

            Matrix4 model = Matrix4.CreateScale(_squishXZ, _squishY, _squishXZ)
                          * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(Yaw))
                          * Matrix4.CreateTranslation(Position);

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            vao.Bind();
            if (ibo != null) ibo.Bind();

            // МАГИЯ OpenGL ДЛЯ ИДЕАЛЬНОГО ЖЕЛЕ
            // Сначала рисуем задние (внутренние) стенки, чтобы они не перекрывались передними
            GL.CullFace(TriangleFace.Front);
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);

            // Затем рисуем передние (внешние) стенки поверх них
            GL.CullFace(TriangleFace.Back);
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);

            vao.Unbind();

            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
        }

        protected override void OnDeath() { }

        public void Delete()
        {
            if (vao != null) vao.Delete();
            if (vboPos != null) vboPos.Delete();
            if (vboUV != null) vboUV.Delete();
            if (vboColor != null) vboColor.Delete();
            if (vboLight != null) vboLight.Delete();
            if (ibo != null) ibo.Delete();
        }

        public static SlimeEntity SpawnOnSurface(int x, int z, WorldClass world, TextureArray texArray, Camera player)
        {
            int surfaceY = WanderGoal.FindSurface(world, x, z);
            float spawnY = surfaceY >= 0 ? surfaceY + 1f + 0.85f / 2f : 64f;
            return new SlimeEntity(new Vector3(x + 0.5f, spawnY, z + 0.5f), texArray, player);
        }
    }
}