using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    internal class Camera
    {
        private float SCREENWIDTH;
        private float SCREENHEIGHT;

        // Скорости
        private float SPEED_WALK = 4.3f;
        private float SPEED_SPRINT = 7.0f;
        private float SPEED_SWIM = 3.0f;
        private float JUMP_FORCE = 8.5f;
        private float GRAVITY = 26.0f;

        public Vector3 position;
        public Vector3 velocity; // Вектор текущей скорости (X, Y, Z)

        // Размеры хитбокса игрока
        private const float PLAYER_WIDTH = 0.7f;  // Жирненький, чтобы не пролезать в дыры
        private const float PLAYER_HEIGHT = 1.8f;
        private const float EYE_LEVEL = 1.6f;

        private float currentFov = 80.0f;

        // Вращение
        private Vector3 front = -Vector3.UnitZ;
        private Vector3 up = Vector3.UnitY;
        private Vector3 right = Vector3.UnitX;
        private float pitch;
        private float yaw = -90.0f;

        private bool firstMove = true;
        private Vector2 lastPos;

        public Camera(float width, float height, Vector3 position)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
            this.position = position;
        }

        public void UpdateSize(float width, float height)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
        }

        public Matrix4 GetViewMatrix()
        {
            return Matrix4.LookAt(position + new Vector3(0, EYE_LEVEL, 0), position + new Vector3(0, EYE_LEVEL, 0) + front, up);
        }

        public Matrix4 GetProjectionMatrix()
        {
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.05f, 500.0f);
        }

        public void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world)
        {
            float dt = (float)e.Time;
            if (dt > 0.05f) dt = 0.05f; // Защита от лагов (чтобы не пролететь сквозь пол)

            // 1. Вращение мышью
            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            yaw += deltaX * 0.15f;
            pitch -= deltaY * 0.15f;
            pitch = Math.Clamp(pitch, -89f, 89f);

            front = Vector3.Normalize(new Vector3(
                MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Cos(MathHelper.DegreesToRadians(yaw)),
                MathF.Sin(MathHelper.DegreesToRadians(pitch)),
                MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Sin(MathHelper.DegreesToRadians(yaw))
            ));
            right = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitY));
            up = Vector3.Normalize(Vector3.Cross(right, front));

            // 2. Управление и состояние
            bool isSprinting = input.IsKeyDown(Keys.LeftControl);
            bool inWater = world.IsWater(position.X, position.Y, position.Z) || world.IsWater(position.X, position.Y + 1, position.Z);
            bool onGround = IsGrounded(world);

            float speed = inWater ? SPEED_SWIM : (isSprinting ? SPEED_SPRINT : SPEED_WALK);

            // Вектор желаемого движения (WASD)
            Vector3 wishDir = Vector3.Zero;
            Vector3 flatFront = Vector3.Normalize(new Vector3(front.X, 0, front.Z));

            if (input.IsKeyDown(Keys.W)) wishDir += flatFront;
            if (input.IsKeyDown(Keys.S)) wishDir -= flatFront;
            if (input.IsKeyDown(Keys.A)) wishDir -= right;
            if (input.IsKeyDown(Keys.D)) wishDir += right;

            if (wishDir.LengthSquared > 0) wishDir = Vector3.Normalize(wishDir);

            // 3. Применяем скорость
            velocity.X = wishDir.X * speed;
            velocity.Z = wishDir.Z * speed;

            // Вертикальная скорость (Гравитация / Прыжок)
            if (inWater)
            {
                // В воде
                velocity.Y -= GRAVITY * 0.3f * dt; // Слабая гравитация
                if (input.IsKeyDown(Keys.Space)) velocity.Y = 3.0f; // Всплытие
                else if (input.IsKeyDown(Keys.LeftShift)) velocity.Y = -3.0f; // Погружение

                // Торможение в воде
                velocity.Y = Math.Clamp(velocity.Y, -5f, 5f);
            }
            else
            {
                // На суше
                if (onGround && input.IsKeyDown(Keys.Space))
                {
                    velocity.Y = JUMP_FORCE;
                }
                velocity.Y -= GRAVITY * dt;
                if (velocity.Y < -30f) velocity.Y = -30f; // Терминальная скорость
            }

            // 4. ФИЗИКА И КОЛЛИЗИИ (Separating Axis Theorem - по осям)
            // Сначала двигаем X, проверяем. Потом Z, проверяем. Потом Y.

            // Ось X
            if (velocity.X != 0)
            {
                position.X += velocity.X * dt;
                if (CheckCollision(position, world)) position.X -= velocity.X * dt; // Отмена движения
            }

            // Ось Z
            if (velocity.Z != 0)
            {
                position.Z += velocity.Z * dt;
                if (CheckCollision(position, world)) position.Z -= velocity.Z * dt; // Отмена движения
            }

            // Ось Y
            if (velocity.Y != 0)
            {
                position.Y += velocity.Y * dt;
                if (CheckCollision(position, world))
                {
                    position.Y -= velocity.Y * dt; // Отмена движения
                    velocity.Y = 0; // Обнуляем инерцию при ударе
                }
            }

            // 5. Динамический FOV
            float targetFov = (isSprinting && !inWater && wishDir.LengthSquared > 0) ? 90f : 80f;
            currentFov = MathHelper.Lerp(currentFov, targetFov, dt * 8f);
        }

        // Проверка: стоим ли мы на чем-то твердом
        private bool IsGrounded(WorldClass world)
        {
            // Проверяем коллизию чуть ниже ног
            return CheckCollision(position - new Vector3(0, 0.05f, 0), world);
        }

        // AABB Коллизия (проверяет, входит ли коробка игрока в твердый блок)
        private bool CheckCollision(Vector3 pos, WorldClass world)
        {
            // Границы игрока
            float minX = pos.X - PLAYER_WIDTH / 2f;
            float maxX = pos.X + PLAYER_WIDTH / 2f;
            float minY = pos.Y;
            float maxY = pos.Y + PLAYER_HEIGHT;
            float minZ = pos.Z - PLAYER_WIDTH / 2f;
            float maxZ = pos.Z + PLAYER_WIDTH / 2f;

            // Проходимся по всем блокам, которые теоретически могут пересекать игрока
            // Floor округляет вниз, Ceiling вверх
            int startX = (int)MathF.Floor(minX);
            int endX = (int)MathF.Floor(maxX);
            int startY = (int)MathF.Floor(minY);
            int endY = (int)MathF.Floor(maxY);
            int startZ = (int)MathF.Floor(minZ);
            int endZ = (int)MathF.Floor(maxZ);

            for (int x = startX; x <= endX; x++)
            {
                for (int y = startY; y <= endY; y++)
                {
                    for (int z = startZ; z <= endZ; z++)
                    {
                        if (world.IsBlockSolid(x, y, z))
                        {
                            return true; // Нашли твердый блок внутри хитбокса
                        }
                    }
                }
            }
            return false;
        }
    }
}