using OpenTK.Mathematics;
using System;

namespace EarthBound.Graphics
{
    public class Particle
    {
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public float Lifetime { get; set; }
        public float MaxLifetime { get; set; }
        public float Size { get; set; }
        public Vector3 Color { get; set; }
        public float Alpha { get; set; }

        public Particle(Vector3 pos, Vector3 vel, float lifetime, float size, Vector3 color)
        {
            Position = pos;
            Velocity = vel;
            Lifetime = lifetime;
            MaxLifetime = lifetime;
            Size = size;
            Color = color;
            Alpha = 1.0f;
        }

        public void Update(float dt)
        {
            Position += Velocity * dt;
            Lifetime -= dt;

            // Fade out towards end of life
            if (Lifetime < MaxLifetime * 0.2f)
            {
                Alpha = Lifetime / (MaxLifetime * 0.2f);
            }
        }

        public bool IsAlive => Lifetime > 0;
    }
}
