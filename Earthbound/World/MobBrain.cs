using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.Linq;

namespace EarthBound.World.AI
{
    /// <summary>
    /// Мозг моба. Хранит всё состояние ИИ и каждый тик выбирает,
    /// какой Goal выполнять (по приоритету).
    /// 
    /// Использование:
    ///   brain = new MobBrain(entity);
    ///   brain.AddGoal(new WanderGoal(),       priority: 3);
    ///   brain.AddGoal(new LookAtPlayerGoal(), priority: 2);
    ///   brain.AddGoal(new MeleeAttackGoal(),  priority: 1);
    ///   // В Update моба:
    ///   brain.Tick(dt, world, playerCamera);
    /// </summary>
    public class MobBrain
    {
        // ── Ссылки ──────────────────────────────────────────────────────────
        public MobEntity Owner { get; }          // моб, которым управляем
        public Camera? Target { get; set; }    // игрок (может быть null)
        public WorldClass World { get; private set; }

        // ── Навигация (заполняется Goals) ────────────────────────────────
        public Vector3 MoveTarget;              // куда идти
        public bool WantsToMove;             // хочет ли моб двигаться
        public float MoveSpeed = 3.0f;      // скорость передвижения (м/с)
        public bool WantsToJump;             // хочет прыгнуть (для моба-прыгуна)

        // ── Кэшированные данные (обновляются 1 раз в тик) ────────────────
        public float DistToPlayer { get; private set; } = float.MaxValue;
        public bool CanSeePlayer { get; private set; } = false;

        // ── Внутреннее ──────────────────────────────────────────────────
        private readonly List<MobGoal> _goals = new();
        private MobGoal? _activeGoal = null;
        private float _senseTimer = 0f;   // обновляем LOS раз в 0.25с

        // ── Таймер обновления пути (чтобы не пересчитывать каждый тик) ──
        private float _pathTimer = 0f;

        public MobBrain(MobEntity owner)
        {
            Owner = owner;
        }

        // ────────────────────────────────────────────────────────────────────
        //  Публичное API
        // ────────────────────────────────────────────────────────────────────

        public void AddGoal(MobGoal goal, int priority)
        {
            goal.Priority = priority;
            _goals.Add(goal);
            // Держим список отсортированным по приоритету (1 = важнее)
            _goals.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        /// <summary>
        /// Главный тик ИИ. Вызывай из MobEntity.Update().
        /// </summary>
        public void Tick(float dt, WorldClass world, Camera? player)
        {
            World = world;
            Target = player;

            // Обновляем восприятие (LOS, дистанция) не каждый тик — экономим CPU
            _senseTimer -= dt;
            if (_senseTimer <= 0f)
            {
                _senseTimer = 0.25f;
                UpdateSenses();
            }

            // Выбираем активный Goal
            SelectGoal();

            // Выполняем активный Goal
            if (_activeGoal != null)
            {
                _activeGoal.Tick(this, dt, world);
            }

            // Применяем движение (навигация)
            ApplyNavigation(dt, world);
        }

        // ────────────────────────────────────────────────────────────────────
        //  Приватные методы
        // ────────────────────────────────────────────────────────────────────

        private void UpdateSenses()
        {
            if (Target == null) { DistToPlayer = float.MaxValue; CanSeePlayer = false; return; }

            DistToPlayer = Vector3.Distance(Owner.Position, Target.position);

            // Простой raycast — проверяем 8 точек по лучу
            CanSeePlayer = DistToPlayer < 24f && HasLineOfSight(Owner.Position + Vector3.UnitY, Target.GetEyePosition());
        }

        private bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float dist = dir.Length;
            if (dist < 0.001f) return true;

            dir /= dist;
            int steps = (int)(dist / 0.5f) + 1;
            for (int i = 1; i < steps; i++)
            {
                Vector3 p = from + dir * (i * 0.5f);
                if (World.IsBlockSolid(p.X, p.Y, p.Z)) return false;
            }
            return true;
        }

        private void SelectGoal()
        {
            // Ищем первый Goal (с наименьшим Priority), который может стартовать
            MobGoal? best = null;
            foreach (var g in _goals)
            {
                if (g.CanStart(this)) { best = g; break; }
            }

            if (best == _activeGoal) return; // ничего не изменилось

            // Останавливаем старый Goal
            if (_activeGoal != null)
            {
                _activeGoal.OnStop(this);
                _activeGoal = null;
            }

            // Стартуем новый Goal
            if (best != null)
            {
                _activeGoal = best;
                _activeGoal.OnStart(this);
            }
        }

        /// <summary>
        /// Двигает моба к MoveTarget используя простую навигацию
        /// (ищет поверхностный блок, шагает к нему).
        /// </summary>
        private void ApplyNavigation(float dt, WorldClass world)
        {
            if (!WantsToMove) { Decelerate(dt); return; }

            Vector3 dir = MoveTarget - Owner.Position;
            dir.Y = 0;
            float dist = dir.Length;

            if (dist < 0.3f) { Decelerate(dt); return; }

            dir /= dist;

            // Плавное ускорение
            float accel = 40f * dt;
            Owner.Velocity.X = Lerp(Owner.Velocity.X, dir.X * MoveSpeed, accel);
            Owner.Velocity.Z = Lerp(Owner.Velocity.Z, dir.Z * MoveSpeed, accel);

            // Авто-прыжок через блок высотой 1
            if (WantsToJump && IsGrounded(world))
            {
                Owner.Velocity.Y = 7.5f;
                WantsToJump = false;
            }

            // Попытка обойти препятствие (прыжок если уткнулись)
            TryStepUp(dt, world);

            WantsToMove = false; // Goal должен выставлять каждый тик заново
        }

        private void Decelerate(float dt)
        {
            Owner.Velocity.X = Lerp(Owner.Velocity.X, 0, 15f * dt);
            Owner.Velocity.Z = Lerp(Owner.Velocity.Z, 0, 15f * dt);
        }

        private bool IsGrounded(WorldClass world)
            => world.IsBlockSolid(Owner.Position.X, Owner.Position.Y - Owner.Height / 2f - 0.05f, Owner.Position.Z);

        private void TryStepUp(float dt, WorldClass world)
        {
            // Если горизонтальное движение заблокировано — пробуем прыгнуть
            Vector3 next = Owner.Position + new Vector3(Owner.Velocity.X * dt, 0, Owner.Velocity.Z * dt);
            bool blocked = world.IsBlockSolid(next.X, Owner.Position.Y, next.Z);
            bool aboveFree = !world.IsBlockSolid(next.X, Owner.Position.Y + 1.1f, next.Z);

            if (blocked && aboveFree && IsGrounded(world))
            {
                Owner.Velocity.Y = 6.5f;
            }
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * MathF.Min(t, 1f);
    }
}