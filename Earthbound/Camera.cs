using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    internal class Camera
    {
        private float SCREENWIDTH;
        private float SCREENHEIGHT;

        // Settings
        private float SPEED = 6f;
        private float SENSITIVITY = 0.1f;
        private float GRAVITY = 22f;
        private float JUMP_FORCE = 9f;

        // Position & Physics
        public Vector3 position;
        private float verticalVelocity = 0f;
        private bool isGrounded = false;

        // Player Dimensions (Tablet/Capsule)
        private const float PLAYER_WIDTH = 0.6f;
        private const float PLAYER_HEIGHT = 1.8f;

        // Rotation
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

        public Matrix4 GetViewMatrix() => Matrix4.LookAt(position + Vector3.UnitY * 1.6f, position + Vector3.UnitY * 1.6f + front, up); // Eyes at 1.6m
        public Matrix4 GetProjectionMatrix() => Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(70.0f), SCREENWIDTH / SCREENHEIGHT, 0.1f, 300.0f);

        private void UpdateVectors()
        {
            pitch = Math.Clamp(pitch, -89f, 89f);

            front.X = MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Cos(MathHelper.DegreesToRadians(yaw));
            front.Y = MathF.Sin(MathHelper.DegreesToRadians(pitch));
            front.Z = MathF.Cos(MathHelper.DegreesToRadians(pitch)) * MathF.Sin(MathHelper.DegreesToRadians(yaw));
            front = Vector3.Normalize(front);
            right = Vector3.Normalize(Vector3.Cross(front, Vector3.UnitY));
            up = Vector3.Normalize(Vector3.Cross(right, front));
        }

        public void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world)
        {
            float dt = (float)e.Time;

            // --- Mouse Look ---
            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);
            yaw += deltaX * SENSITIVITY;
            pitch -= deltaY * SENSITIVITY;
            UpdateVectors();

            // --- Movement Calculation ---
            Vector3 movement = Vector3.Zero;
            Vector3 flatFront = Vector3.Normalize(new Vector3(front.X, 0, front.Z)); // Ignore Y for walk

            if (input.IsKeyDown(Keys.W)) movement += flatFront;
            if (input.IsKeyDown(Keys.S)) movement -= flatFront;
            if (input.IsKeyDown(Keys.A)) movement -= right;
            if (input.IsKeyDown(Keys.D)) movement += right;

            if (movement.LengthSquared > 0) movement = Vector3.Normalize(movement) * SPEED * dt;

            // --- Physics (X/Z) ---
            ApplyVelocity(new Vector3(movement.X, 0, 0), world);
            ApplyVelocity(new Vector3(0, 0, movement.Z), world);

            // --- Physics (Y / Gravity / Jump) ---
            if (input.IsKeyDown(Keys.Space) && isGrounded)
            {
                verticalVelocity = JUMP_FORCE;
                isGrounded = false;
            }

            verticalVelocity -= GRAVITY * dt;

            // Terminal velocity check
            if (verticalVelocity < -50f) verticalVelocity = -50f;

            ApplyVelocity(new Vector3(0, verticalVelocity * dt, 0), world);
        }

        // Simple AABB Collision
        private void ApplyVelocity(Vector3 vel, WorldClass world)
        {
            Vector3 nextPos = position + vel;
            // Check bounding box corners at new position
            if (!Collides(nextPos, world))
            {
                position = nextPos;
                if (vel.Y != 0) isGrounded = false; // Moving Y but no collision
            }
            else
            {
                if (vel.Y < 0) { isGrounded = true; verticalVelocity = 0; } // Hit ground
                else if (vel.Y > 0) { verticalVelocity = 0; } // Hit head
            }
        }

        private bool Collides(Vector3 p, WorldClass world)
        {
            // Simple 1-point check at feet + width offset is better, but doing center-base check for simplicity
            // To be robust: Check min/max corners of the cylinder/box
            float w = PLAYER_WIDTH / 2f;

            // Check feet, waist, head
            return world.IsBlockSolid(p.X - w, p.Y, p.Z - w) || world.IsBlockSolid(p.X + w, p.Y, p.Z + w) ||
                   world.IsBlockSolid(p.X - w, p.Y, p.Z + w) || world.IsBlockSolid(p.X + w, p.Y, p.Z - w) ||
                   world.IsBlockSolid(p.X, p.Y + PLAYER_HEIGHT, p.Z) ||
                   world.IsBlockSolid(p.X, p.Y + 1f, p.Z);
        }
    }
}