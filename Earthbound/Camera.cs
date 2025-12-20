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

        private float SPEED = 6.0f;
        private float SENSITIVITY = 0.15f;
        private float GRAVITY = 32f;
        private float JUMP_FORCE = 11f;

        public Vector3 position;
        private float verticalVelocity = 0f;

        // Размеры хитбокса
        private const float PLAYER_WIDTH = 0.6f;
        private const float PLAYER_HEIGHT = 1.8f;
        private const float EYE_LEVEL = 1.6f;

        // FOV
        private float baseFov = 80.0f;
        private float currentFov = 80.0f;

        private Vector3 front = -Vector3.UnitZ;
        private Vector3 up = Vector3.UnitY;
        private Vector3 right = Vector3.UnitX;

        private float pitch;
        private float yaw = -90.0f;
        private bool firstMove = true;
        public Vector2 lastPos;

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
            Vector3 camPos = position + new Vector3(0, EYE_LEVEL, 0);
            return Matrix4.LookAt(camPos, camPos + front, up);
        }

        public Matrix4 GetProjectionMatrix()
        {
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.1f, 300.0f);
        }

        public void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world)
        {
            // Ограничиваем dt
            float dt = (float)e.Time;
            if (dt > 0.1f) dt = 0.1f;

            // --- Вращение ---
            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            yaw += deltaX * SENSITIVITY;
            pitch -= deltaY * SENSITIVITY;
            pitch = Math.Clamp(pitch, -89f, 89f);

            front.X = MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Cos(MathHelper.DegreesToRadians(yaw));
            front.Y = MathF.Sin(MathHelper.DegreesToRadians(pitch));
            front.Z = MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Sin(MathHelper.DegreesToRadians(yaw));
            front = Vector3.Normalize(front);
            right = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitY));
            up = Vector3.Normalize(Vector3.Cross(right, front));

            // --- Управление ---
            Vector3 movement = Vector3.Zero;
            Vector3 flatFront = Vector3.Normalize(new Vector3(front.X, 0, front.Z));

            bool isSprinting = input.IsKeyDown(Keys.LeftControl);

            if (input.IsKeyDown(Keys.W)) movement += flatFront;
            if (input.IsKeyDown(Keys.S)) movement -= flatFront;
            if (input.IsKeyDown(Keys.A)) movement -= right;
            if (input.IsKeyDown(Keys.D)) movement += right;

            float currentSpeed = isSprinting ? SPEED * 1.5f : SPEED;

            // Динамический FOV
            float targetFov = (isSprinting && movement.LengthSquared > 0) ? baseFov + 10f : baseFov;
            currentFov = MathHelper.Lerp(currentFov, targetFov, dt * 5f);

            if (movement.LengthSquared > 0)
                movement = Vector3.Normalize(movement) * currentSpeed;

            // --- ПРЫЖОК ---
            if (input.IsKeyDown(Keys.Space) && IsGrounded(world))
            {
                verticalVelocity = JUMP_FORCE;
            }

            // Гравитация
            verticalVelocity -= GRAVITY * dt;
            if (verticalVelocity < -50f) verticalVelocity = -50f;

            // --- ФИЗИКА ---
            MoveAxis(new Vector3(movement.X * dt, 0, 0), world); // X
            MoveAxis(new Vector3(0, 0, movement.Z * dt), world); // Z

            // ВОТ ТУТ БЫЛА ОШИБКА: world был внутри Vector3
            MoveAxis(new Vector3(0, verticalVelocity * dt, 0), world); // Y
        }

        private void MoveAxis(Vector3 moveStep, WorldClass world)
        {
            if (moveStep == Vector3.Zero) return;

            float length = moveStep.Length;
            float stepSize = 0.2f;

            if (length > stepSize)
            {
                int steps = (int)(length / stepSize);
                Vector3 smallStep = Vector3.Normalize(moveStep) * stepSize;

                for (int i = 0; i < steps; i++)
                {
                    if (!TryMove(smallStep, world)) return;
                }

                Vector3 remaining = moveStep - (smallStep * steps);
                TryMove(remaining, world);
            }
            else
            {
                TryMove(moveStep, world);
            }
        }

        private bool TryMove(Vector3 step, WorldClass world)
        {
            Vector3 nextPos = position + step;
            if (!CheckCollision(nextPos, world))
            {
                position = nextPos;
                return true;
            }
            else
            {
                if (step.Y != 0) verticalVelocity = 0;
                return false;
            }
        }

        private bool IsGrounded(WorldClass world)
        {
            return CheckCollision(position + new Vector3(0, -0.1f, 0), world);
        }

        private bool CheckCollision(Vector3 pos, WorldClass world)
        {
            float w = PLAYER_WIDTH / 2f;
            float h = PLAYER_HEIGHT;
            float[] yPoints = { 0, h / 2, h };
            float[] xPoints = { -w, w };
            float[] zPoints = { -w, w };

            foreach (var y in yPoints)
                foreach (var x in xPoints)
                    foreach (var z in zPoints)
                    {
                        if (world.IsBlockSolid(pos.X + x, pos.Y + y, pos.Z + z))
                            return true;
                    }
            return false;
        }
    }
}