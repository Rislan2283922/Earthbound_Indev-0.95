using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    // ИЗМЕНЕНО: public class, чтобы был доступен везде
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

        // -- COLLISION --
        private const float PLAYER_WIDTH = 0.8f;
        private const float PLAYER_HEIGHT = 1.8f;
        private const float EYE_LEVEL = 1.62f;

        private float currentFov = 75.0f;
        private float bobTimer = 0.0f;

        private bool firstMove = true;
        private Vector2 lastPos;

        public Camera(float width, float height, Vector3 position)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
            this.position = position;
            this.rawRotation = new Vector3(0, -90, 0);
            this.smoothRotation = rawRotation;
        }

        public void UpdateSize(float width, float height)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
        }

        public Matrix4 GetViewMatrix()
        {
            float pitchRad = MathHelper.DegreesToRadians(smoothRotation.X);
            float yawRad = MathHelper.DegreesToRadians(smoothRotation.Y);

            Vector3 front = new Vector3(
                MathF.Cos(pitchRad) * MathF.Cos(yawRad),
                MathF.Sin(pitchRad),
                MathF.Cos(pitchRad) * MathF.Sin(yawRad)
            ).Normalized();

            float bobOffsetY = MathF.Sin(bobTimer) * BOB_AMPLITUDE * (IsGrounded(null) ? 1 : 0);
            if (velocity.Length < 0.5f) bobOffsetY = 0;

            Vector3 eyePos = position + new Vector3(0, EYE_LEVEL + bobOffsetY, 0);

            return Matrix4.LookAt(eyePos, eyePos + front, Vector3.UnitY);
        }

        public Matrix4 GetProjectionMatrix()
        {
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.05f, 300.0f);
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

            bool isSprinting = input.IsKeyDown(Keys.LeftControl);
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

            position.X += velocity.X * dt;
            if (CheckCollision(position, world)) position.X -= velocity.X * dt;

            position.Z += velocity.Z * dt;
            if (CheckCollision(position, world)) position.Z -= velocity.Z * dt;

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
            return CheckCollision(position - new Vector3(0, 0.05f, 0), world);
        }

        private bool CheckCollision(Vector3 pos, WorldClass world)
        {
            if (world == null) return false;
            float w = PLAYER_WIDTH / 2.0f;

            int minX = (int)MathF.Floor(pos.X - w);
            int maxX = (int)MathF.Floor(pos.X + w);
            int minY = (int)MathF.Floor(pos.Y);
            int maxY = (int)MathF.Floor(pos.Y + PLAYER_HEIGHT);
            int minZ = (int)MathF.Floor(pos.Z - w);
            int maxZ = (int)MathF.Floor(pos.Z + w);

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