using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.Graphics
{
    public enum ParticleType
    {
        RAIN,
        SNOW
    }

    public class ParticleEmitter
    {
        private List<Particle> particles = new List<Particle>();
        private ParticleType type;
        private Texture particleTexture;
        private VAO vao;
        private VBO vbo;
        private int particleCount = 0;

        // Emission parameters
        private float emissionRate = 100.0f; // particles per second
        private float emissionTimer = 0.0f;
        private Vector3 emitterPos;
        private float emitterRadius = 50.0f; // Spawn radius around player

        // Physics
        private Vector3 gravity = new Vector3(0, -9.8f, 0);
        private float windForce = 0.5f;
        private Random rand = new Random();

        public ParticleEmitter(ParticleType pType, Vector3 initialPos)
        {
            type = pType;
            emitterPos = initialPos;

            // Load texture
            string texturePath = type == ParticleType.RAIN ? "assets/particles/rain.png" : "assets/particles/snow.png";
            try
            {
                particleTexture = new Texture(texturePath);
            }
            catch
            {
                // If texture fails to load, create a simple white texture as fallback
                particleTexture = new Texture("UI/HUD/crosshair.png"); // Use a default texture
            }

            // Setup VAO/VBO for particle rendering
            vao = new VAO();
            vao.Bind();

            List<Vector3> emptyVerts = new List<Vector3>();
            vbo = new VBO(emptyVerts);
            vao.LinkToVAO(0, 3, vbo);

            vao.Unbind();
        }

        public void SetEmitterPos(Vector3 pos)
        {
            emitterPos = pos;
        }

        public void Update(float dt)
        {
            // Update existing particles
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                particles[i].Update(dt);
                
                // Apply gravity and wind
                particles[i].Velocity += gravity * dt;
                
                if (type == ParticleType.RAIN)
                {
                    particles[i].Velocity += new Vector3(windForce * 0.5f, 0, 0) * dt;
                }
                else if (type == ParticleType.SNOW)
                {
                    particles[i].Velocity += new Vector3(windForce, 0, 0) * dt;
                    Vector3 vel = particles[i].Velocity;
                    vel.Y = Math.Max(vel.Y, -3.0f); // Slower falling
                    particles[i].Velocity = vel;
                }

                if (!particles[i].IsAlive)
                {
                    // Быстрое удаление (Swap and Pop) - не сдвигает массив!
                    int lastIndex = particles.Count - 1;
                    particles[i] = particles[lastIndex];
                    particles.RemoveAt(lastIndex);
                }
            }

            // Emit new particles
            emissionTimer += dt;
            int particlesToEmit = (int)(emissionTimer * emissionRate);

            for (int i = 0; i < particlesToEmit; i++)
            {
                EmitParticle();
            }

            emissionTimer -= particlesToEmit / emissionRate;
        }

        private void EmitParticle()
        {
            // Random position within emitter radius
            float angle = (float)(rand.NextDouble() * Math.PI * 2);
            float distance = (float)(rand.NextDouble() * emitterRadius);
            
            Vector3 pos = emitterPos + new Vector3(
                (float)Math.Cos(angle) * distance,
                emitterRadius * 0.5f, // Spawn at top
                (float)Math.Sin(angle) * distance
            );

            // Velocity
            Vector3 vel = type == ParticleType.RAIN 
                ? new Vector3((float)(rand.NextDouble() - 0.5f) * 2, -10.0f, (float)(rand.NextDouble() - 0.5f) * 2)
                : new Vector3((float)(rand.NextDouble() - 0.5f) * 2, -2.0f, (float)(rand.NextDouble() - 0.5f) * 2);

            float lifetime = type == ParticleType.RAIN ? 3.0f : 5.0f;
            float size = type == ParticleType.RAIN ? 0.1f : 0.15f;
            Vector3 color = type == ParticleType.RAIN ? new Vector3(0.8f, 0.9f, 1.0f) : Vector3.One;

            Particle p = new Particle(pos, vel, lifetime, size, color);
            particles.Add(p);
        }

        public void Render(Camera cam, Matrix4 view, Matrix4 proj)
        {
            if (particles.Count == 0) return;

            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            // This is a simplified version - full particle rendering would require proper billboarding
            // For now, particles update but simplified rendering
            particleCount = particles.Count;
        }

        public int GetParticleCount => particles.Count;
    }
}
