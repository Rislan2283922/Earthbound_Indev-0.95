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

        // -- MOVEMENT SETTINGS --
        private const float ACCELERATION = 40.0f; // How fast we reach max speed
        private const float FRICTION = 10.0f;     // How fast we stop on ground
        private const float AIR_FRICTION = 2.0f;  // Less friction in air

        private const float MAX_SPEED_WALK = 4.3f;
        private const float MAX_SPEED_SPRINT = 7.5f;
        private const float JUMP_FORCE = 9.0f;
        private const float GRAVITY = 28.0f;

        // -- CAMERA FEEL --
        private const float MOUSE_SENSITIVITY = 0.12f;
        private const float SMOOTH_LOOK_SPEED = 18.0f; // Higher = Snappier, Lower = Heavier head
        private const float BOB_FREQUENCY = 10.0f;
        private const float BOB_AMPLITUDE = 0.08f;

        // -- STATE --
        public Vector3 position;      // Physical foot position
        private Vector3 rawRotation;  // Target rotation (instant)
        private Vector3 smoothRotation; // Smoothed rotation for rendering

        public Vector3 velocity;

        // -- COLLISION --
        // Increased width slightly to prevent camera clipping into walls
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
            this.rawRotation = new Vector3(0, -90, 0); // Pitch, Yaw, Roll
            this.smoothRotation = rawRotation;
        }

        public void UpdateSize(float width, float height)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
        }

        public Matrix4 GetViewMatrix()
        {
            // Calculate direction from smoothed rotation
            float pitchRad = MathHelper.DegreesToRadians(smoothRotation.X);
            float yawRad = MathHelper.DegreesToRadians(smoothRotation.Y);

            Vector3 front = new Vector3(
                MathF.Cos(pitchRad) * MathF.Cos(yawRad),
                MathF.Sin(pitchRad),
                MathF.Cos(pitchRad) * MathF.Sin(yawRad)
            ).Normalized();

            // Calculate Bobbing Offset
            float bobOffsetY = MathF.Sin(bobTimer) * BOB_AMPLITUDE * (IsGrounded(null) ? 1 : 0);
            if (velocity.Length < 0.5f) bobOffsetY = 0; // Stop bobbing if standing still

            Vector3 eyePos = position + new Vector3(0, EYE_LEVEL + bobOffsetY, 0);

            return Matrix4.LookAt(eyePos, eyePos + front, Vector3.UnitY);
        }

        public Matrix4 GetProjectionMatrix()
        {
            // Near plane 0.05f allows getting close, but collider keeps us 0.4f away. Safe.
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.05f, 300.0f);
        }

        public void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world)
        {
            float dt = (float)e.Time;
            if (dt > 0.1f) dt = 0.1f; // Lag spike protection

            // 1. MOUSE LOOK (Smoothed)
            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            rawRotation.Y += deltaX * MOUSE_SENSITIVITY;
            rawRotation.X -= deltaY * MOUSE_SENSITIVITY;
            rawRotation.X = Math.Clamp(rawRotation.X, -89f, 89f);

            // Interpolate current rotation to target rotation
            smoothRotation = Vector3.Lerp(smoothRotation, rawRotation, dt * SMOOTH_LOOK_SPEED);

            // 2. MOVEMENT INPUT
            bool isSprinting = input.IsKeyDown(Keys.LeftControl);
            bool inWater = world.IsWater(position.X, position.Y + EYE_LEVEL, position.Z);
            bool onGround = IsGrounded(world);

            // Calculate forward/right vectors based on Yaw only (flat movement)
            float yawRad = MathHelper.DegreesToRadians(rawRotation.Y);
            Vector3 frontFlat = new Vector3(MathF.Cos(yawRad), 0, MathF.Sin(yawRad)).Normalized();
            Vector3 rightFlat = Vector3.Normalize(Vector3.Cross(frontFlat, Vector3.UnitY));

            Vector3 wishDir = Vector3.Zero;
            if (input.IsKeyDown(Keys.W)) wishDir += frontFlat;
            if (input.IsKeyDown(Keys.S)) wishDir -= frontFlat;
            if (input.IsKeyDown(Keys.A)) wishDir -= rightFlat;
            if (input.IsKeyDown(Keys.D)) wishDir += rightFlat;

            if (wishDir.LengthSquared > 0) wishDir.Normalize();

            // 3. PHYSICS & INERTIA
            float maxSpeed = inWater ? 3.0f : (isSprinting ? MAX_SPEED_SPRINT : MAX_SPEED_WALK);
            float friction = (onGround && !inWater) ? FRICTION : AIR_FRICTION;

            // Apply Friction
            velocity.X -= velocity.X * friction * dt;
            velocity.Z -= velocity.Z * friction * dt;

            // Apply Acceleration
            velocity += wishDir * ACCELERATION * dt;

            // Clamp horizontal speed
            Vector2 horizontalVel = new Vector2(velocity.X, velocity.Z);
            if (horizontalVel.Length > maxSpeed)
            {
                horizontalVel = horizontalVel.Normalized() * maxSpeed;
                velocity.X = horizontalVel.X;
                velocity.Z = horizontalVel.Y;
            }

            // Gravity & Jumping
            if (inWater)
            {
                velocity.Y -= GRAVITY * 0.2f * dt; // Lower gravity in water
                if (input.IsKeyDown(Keys.Space)) velocity.Y += ACCELERATION * dt * 0.5f; // Swim up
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

            // 4. APPLY VELOCITY & COLLISION
            // X Axis
            position.X += velocity.X * dt;
            if (CheckCollision(position, world)) position.X -= velocity.X * dt;

            // Z Axis
            position.Z += velocity.Z * dt;
            if (CheckCollision(position, world)) position.Z -= velocity.Z * dt;

            // Y Axis
            position.Y += velocity.Y * dt;
            if (CheckCollision(position, world))
            {
                position.Y -= velocity.Y * dt;
                velocity.Y = 0;
            }

            // 5. GAME FEEL EFFECTS
            // Head Bobbing calculation
            if (onGround && horizontalVel.Length > 0.1f)
            {
                bobTimer += dt * (isSprinting ? BOB_FREQUENCY * 1.3f : BOB_FREQUENCY);
            }
            else
            {
                bobTimer = 0; // Reset when stopped
            }

            // Dynamic FOV
            float targetFov = (isSprinting && horizontalVel.Length > 4f) ? 85.0f : 75.0f;
            currentFov = MathHelper.Lerp(currentFov, targetFov, dt * 5.0f);
        }

        private bool IsGrounded(WorldClass world)
        {
            if (world == null) return false;
            // Check tiny bit below feet
            return CheckCollision(position - new Vector3(0, 0.05f, 0), world);
        }

        private bool CheckCollision(Vector3 pos, WorldClass world)
        {
            // AABB Collision
            float w = PLAYER_WIDTH / 2.0f; // Half width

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