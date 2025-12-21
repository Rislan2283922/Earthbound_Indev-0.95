using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    public class Camera
    {
        private float SCREENWIDTH;
        private float SCREENHEIGHT;

        // -- MOVEMENT SETTINGS --
        private const float ACCELERATION = 40.0f;
        private const float FRICTION = 10.0f;
        private const float AIR_FRICTION = 2.0f;

        private const float MAX_SPEED_WALK = 4.3f;
        private const float MAX_SPEED_SPRINT = 7.5f;
        private const float JUMP_FORCE = 9.0f;
        private const float GRAVITY = 28.0f;

        // -- CAMERA FEEL --
        private const float MOUSE_SENSITIVITY = 0.12f;
        private const float SMOOTH_LOOK_SPEED = 18.0f;
        private const float BOB_FREQUENCY = 10.0f;
        private const float BOB_AMPLITUDE = 0.08f;

        // -- STATE --
        public Vector3 position;
        public Vector3 rawRotation;
        public Vector3 smoothRotation;
        public Vector3 velocity;

        // Добавили публичное свойство для вектора взгляда
        public Vector3 Front { get; private set; }

        // -- COLLISION --
        // ИСПРАВЛЕНИЕ 1: Уменьшили ширину с 0.8 до 0.6 (стандарт Minecraft)
        // Это решит проблему, когда ты упираешься в воздух или камера входит в блоки
        private const float PLAYER_WIDTH = 0.6f;
        private const float PLAYER_HEIGHT = 1.8f;
        private const float EYE_LEVEL = 1.62f;

        private float currentFov = 75.0f;
        private float bobTimer = 0.0f;
        // Сохраняем текущее смещение от качания, чтобы использовать в Raycast
        private float currentBobOffset = 0.0f;

        private bool firstMove = true;
        private Vector2 lastPos;

        public Camera(float width, float height, Vector3 position)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
            this.position = position;
            this.rawRotation = new Vector3(0, -90, 0);
            this.smoothRotation = rawRotation;
            UpdateVectors(); // Инициализируем вектор Front
        }

        public void UpdateSize(float width, float height)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
        }

        // Метод для получения точной позиции глаз (для Raycast)
        public Vector3 GetEyePosition()
        {
            return position + new Vector3(0, EYE_LEVEL + currentBobOffset, 0);
        }

        private void UpdateVectors()
        {
            float pitchRad = MathHelper.DegreesToRadians(smoothRotation.X);
            float yawRad = MathHelper.DegreesToRadians(smoothRotation.Y);

            Front = new Vector3(
                MathF.Cos(pitchRad) * MathF.Cos(yawRad),
                MathF.Sin(pitchRad),
                MathF.Cos(pitchRad) * MathF.Sin(yawRad)
            ).Normalized();
        }

        public Matrix4 GetViewMatrix()
        {
            // Обновляем векторы перед созданием матрицы
            UpdateVectors();

            // Рассчитываем качание камеры
            currentBobOffset = MathF.Sin(bobTimer) * BOB_AMPLITUDE * (IsGrounded(null) ? 1 : 0);
            if (velocity.Length < 0.5f) currentBobOffset = 0;

            Vector3 eyePos = GetEyePosition();

            return Matrix4.LookAt(eyePos, eyePos + Front, Vector3.UnitY);
        }

        public Matrix4 GetProjectionMatrix()
        {
            // ИСПРАВЛЕНИЕ 2: Увеличили ближнюю плоскость с 0.05f до 0.1f
            // Это помогает уменьшить эффект X-Ray при втыкании в стену
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.1f, 300.0f);
        }

        internal void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world)
        {
            float dt = (float)e.Time;
            if (dt > 0.1f) dt = 0.1f;

            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            rawRotation.Y += deltaX * MOUSE_SENSITIVITY;
            rawRotation.X -= deltaY * MOUSE_SENSITIVITY;
            rawRotation.X = Math.Clamp(rawRotation.X, -89f, 89f);

            smoothRotation = Vector3.Lerp(smoothRotation, rawRotation, dt * SMOOTH_LOOK_SPEED);

            bool isSprinting = input.IsKeyDown(Keys.LeftAlt);
            bool inWater = world != null && world.IsWater(position.X, position.Y + EYE_LEVEL, position.Z);
            bool onGround = IsGrounded(world);

            float yawRad = MathHelper.DegreesToRadians(rawRotation.Y);
            Vector3 frontFlat = new Vector3(MathF.Cos(yawRad), 0, MathF.Sin(yawRad)).Normalized();
            Vector3 rightFlat = Vector3.Normalize(Vector3.Cross(frontFlat, Vector3.UnitY));

            Vector3 wishDir = Vector3.Zero;
            if (input.IsKeyDown(Keys.W)) wishDir += frontFlat;
            if (input.IsKeyDown(Keys.S)) wishDir -= frontFlat;
            if (input.IsKeyDown(Keys.A)) wishDir -= rightFlat;
            if (input.IsKeyDown(Keys.D)) wishDir += rightFlat;

            if (wishDir.LengthSquared > 0) wishDir.Normalize();

            float maxSpeed = inWater ? 3.0f : (isSprinting ? MAX_SPEED_SPRINT : MAX_SPEED_WALK);
            float friction = (onGround && !inWater) ? FRICTION : AIR_FRICTION;

            velocity.X -= velocity.X * friction * dt;
            velocity.Z -= velocity.Z * friction * dt;
            velocity += wishDir * ACCELERATION * dt;

            Vector2 horizontalVel = new Vector2(velocity.X, velocity.Z);
            if (horizontalVel.Length > maxSpeed)
            {
                horizontalVel = horizontalVel.Normalized() * maxSpeed;
                velocity.X = horizontalVel.X;
                velocity.Z = horizontalVel.Y;
            }

            if (inWater)
            {
                velocity.Y -= GRAVITY * 0.2f * dt;
                if (input.IsKeyDown(Keys.Space)) velocity.Y += ACCELERATION * dt * 0.5f;
                velocity.Y = Math.Clamp(velocity.Y, -4f, 4f);
            }
            else
            {
                velocity.Y -= GRAVITY * dt;
                if (onGround && input.IsKeyDown(Keys.Space))
                {
                    velocity.Y = JUMP_FORCE;
                }
            }

            // Коллизия X
            position.X += velocity.X * dt;
            if (CheckCollision(position, world)) position.X -= velocity.X * dt;

            // Коллизия Z
            position.Z += velocity.Z * dt;
            if (CheckCollision(position, world)) position.Z -= velocity.Z * dt;

            // Коллизия Y
            position.Y += velocity.Y * dt;
            if (CheckCollision(position, world))
            {
                position.Y -= velocity.Y * dt;
                velocity.Y = 0;
            }

            if (onGround && horizontalVel.Length > 0.1f)
            {
                bobTimer += dt * (isSprinting ? BOB_FREQUENCY * 1.3f : BOB_FREQUENCY);
            }
            else
            {
                bobTimer = 0;
            }

            float targetFov = (isSprinting && horizontalVel.Length > 4f) ? 85.0f : 75.0f;
            currentFov = MathHelper.Lerp(currentFov, targetFov, dt * 5.0f);
        }

        private bool IsGrounded(WorldClass world)
        {
            if (world == null) return false;
            // Проверяем чуть ниже ног
            return CheckCollision(position - new Vector3(0, 0.05f, 0), world);
        }

        private bool CheckCollision(Vector3 pos, WorldClass world)
        {
            if (world == null) return false;

            // Радиус игрока (половина ширины)
            float r = PLAYER_WIDTH / 2.0f;
            float h = PLAYER_HEIGHT;

            // Проверяем углы bounding box'а игрока
            // Floor важен, чтобы корректно работать с отрицательными координатами
            int minX = (int)MathF.Floor(pos.X - r);
            int maxX = (int)MathF.Floor(pos.X + r);
            int minZ = (int)MathF.Floor(pos.Z - r);
            int maxZ = (int)MathF.Floor(pos.Z + r);

            int minY = (int)MathF.Floor(pos.Y);
            int maxY = (int)MathF.Floor(pos.Y + h - 0.1f); // Чуть меньше высоты, чтобы головой не цеплять верхний блок при прыжке

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        if (world.IsBlockSolid(x, y, z)) return true;
                    }
                }
            }
            return false;
        }
    }
}