using EarthBound.Graphics;
using EarthBound.World.AI;
using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public abstract class MobEntity : Entity
    {
        public float MaxHealth = 10f;
        public float Health = 10f;

        public float HurtTimer = 0f;
        public bool JustHurt = false;

        public float Yaw = 0f;

        protected const float GRAVITY = 22f;
        protected const float MAX_FALL = -18f;
        protected const float GROUND_FRIC = 0.35f;

        protected MobBrain Brain { get; private set; }

        protected virtual float AttackDamage => 2f;
        protected virtual float KnockbackForce => 4f;

        protected MobEntity()
        {
            Brain = new MobBrain(this);
        }

        protected abstract void SetupBrain();
        public abstract void BuildMesh(TextureArray texArray);
        public abstract override void Render(ShaderProgram shader, TextureArray texArray);

        public virtual void TakeDamage(float amount, Vector3 knockbackDir)
        {
            if (HurtTimer > 0f) return;

            Health -= amount;
            HurtTimer = 0.5f;
            JustHurt = true;

            knockbackDir.Y = 0;
            if (knockbackDir.LengthSquared > 0.001f) knockbackDir.Normalize();
            Velocity += knockbackDir * KnockbackForce;
            Velocity.Y = 3.5f;

            if (Health <= 0f) Die();
        }

        protected virtual void Die()
        {
            IsDead = true;
            OnDeath();
        }

        public virtual void OnAttackPlayer(Camera cam)
        {
            Vector3 dir = cam.position - Position;
            dir.Y = 0;
            if (dir.LengthSquared > 0.001f) dir.Normalize();

            cam.velocity += dir * KnockbackForce;
            cam.velocity.Y = 4f;
            cam.TriggerDamageEffect();
            cam.PendingDamage += (int)AttackDamage;
        }

        protected virtual void OnDeath() { }

        protected float LerpAngle(float a, float b, float t)
        {
            float diff = ((b - a + 540f) % 360f) - 180f;
            return a + diff * MathF.Min(t, 1f);
        }

        // БАЗОВАЯ ФИЗИКА ДЛЯ ВСЕХ МОБОВ
        public override void Update(float dt, WorldClass world)
        {
            JustHurt = false;
            if (HurtTimer > 0f) HurtTimer -= dt;

            // 1. Даем мобу самому выбрать способ передвижения (прыжки или ходьба)
            OnUpdateMovement(dt, world);

            // 2. Гравитация
            Velocity.Y -= GRAVITY * dt;
            if (Velocity.Y < MAX_FALL) Velocity.Y = MAX_FALL;

            Vector3 next = Position + Velocity * dt;

            // 3. Точные коллизии по радиусу
            bool IsSolid(float px, float py, float pz) => world.IsBlockSolid(px, py, pz);
            float r = Width / 2.5f;

            if (IsSolid(next.X, next.Y - Height / 2f, next.Z) ||
                IsSolid(next.X - r, next.Y - Height / 2f, next.Z - r) ||
                IsSolid(next.X + r, next.Y - Height / 2f, next.Z + r) ||
                IsSolid(next.X - r, next.Y - Height / 2f, next.Z + r) ||
                IsSolid(next.X + r, next.Y - Height / 2f, next.Z - r))
            {
                Velocity.Y = 0;
                next.Y = MathF.Floor(next.Y - Height / 2f) + 1f + Height / 2f;
                Velocity.X *= GROUND_FRIC;
                Velocity.Z *= GROUND_FRIC;
            }

            if (IsSolid(next.X + (Velocity.X > 0 ? r : -r), Position.Y, Position.Z)) { Velocity.X = 0; next.X = Position.X; }
            if (IsSolid(Position.X, Position.Y, next.Z + (Velocity.Z > 0 ? r : -r))) { Velocity.Z = 0; next.Z = Position.Z; }

            Position = next;
        }

        // По умолчанию мобы просто скользят к цели (как свиньи или зомби)
        protected virtual void OnUpdateMovement(float dt, WorldClass world)
        {
            Brain.Tick(dt, world, GetCurrentPlayer(world));
            if (Velocity.X * Velocity.X + Velocity.Z * Velocity.Z > 0.05f)
            {
                float targetYaw = MathF.Atan2(Velocity.X, Velocity.Z) * (180f / MathF.PI);
                Yaw = LerpAngle(Yaw, targetYaw, 12f * dt);
            }
        }

        private Camera _cachedPlayer;
        protected virtual Camera GetCurrentPlayer(WorldClass world) => _cachedPlayer;
        public void SetPlayer(Camera cam) => _cachedPlayer = cam;
    }
}