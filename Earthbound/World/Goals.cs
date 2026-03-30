using OpenTK.Mathematics;
using System;

namespace EarthBound.World.AI.Goals
{
    // ══════════════════════════════════════════════════════════════════════════
    //  WanderGoal — бесцельно гуляет по поверхности
    //  Ищет случайный блок ПОВЕРХНОСТИ (как в Minecraft: самый верхний твёрдый),
    //  идёт к нему, стоит немного, потом ищет новый.
    // ══════════════════════════════════════════════════════════════════════════
    public class WanderGoal : MobGoal
    {
        private float _wanderRadius;
        private float _pauseMin, _pauseMax;

        private Vector3 _wanderTarget;
        private float _pauseTimer = 0f;
        private bool _pausing = false;
        private static readonly Random _rnd = new();

        /// <param name="wanderRadius">Радиус в блоках для выбора цели прогулки</param>
        /// <param name="pauseMin">Минимальное время паузы (сек)</param>
        /// <param name="pauseMax">Максимальное время паузы (сек)</param>
        public WanderGoal(float wanderRadius = 10f, float pauseMin = 1f, float pauseMax = 4f)
        {
            _wanderRadius = wanderRadius;
            _pauseMin = pauseMin;
            _pauseMax = pauseMax;
        }

        public override bool CanStart(MobBrain brain) => true; // всегда доступен как fallback

        public override bool ShouldContinue(MobBrain brain) => true;

        public override void OnStart(MobBrain brain)
        {
            PickNewTarget(brain);
        }

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            if (_pausing)
            {
                _pauseTimer -= dt;
                if (_pauseTimer <= 0f)
                {
                    _pausing = false;
                    PickNewTarget(brain);
                }
                return;
            }

            float dist = Vector3.Distance(
                new Vector3(brain.Owner.Position.X, 0, brain.Owner.Position.Z),
                new Vector3(_wanderTarget.X, 0, _wanderTarget.Z));

            if (dist < 0.8f)
            {
                // Дошли — берём паузу
                _pausing = true;
                _pauseTimer = _pauseMin + (float)_rnd.NextDouble() * (_pauseMax - _pauseMin);
                return;
            }

            brain.MoveTarget = _wanderTarget;
            brain.WantsToMove = true;
            brain.MoveSpeed = 1.8f; // медленный шаг
        }

        private void PickNewTarget(MobBrain brain)
        {
            // Ищем случайный поверхностный блок в радиусе
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float ox = ((float)_rnd.NextDouble() * 2 - 1) * _wanderRadius;
                float oz = ((float)_rnd.NextDouble() * 2 - 1) * _wanderRadius;
                int tx = (int)(brain.Owner.Position.X + ox);
                int tz = (int)(brain.Owner.Position.Z + oz);

                int surfaceY = FindSurface(brain.World, tx, tz);
                if (surfaceY >= 0)
                {
                    _wanderTarget = new Vector3(tx + 0.5f, surfaceY + 1f, tz + 0.5f);
                    return;
                }
            }

            // Не нашли — остаёмся на месте
            _wanderTarget = brain.Owner.Position;
        }

        /// <summary>
        /// Возвращает Y самого верхнего твёрдого блока в колонке (x, z).
        /// Ищет сверху вниз от Y=128.
        /// </summary>
        public static int FindSurface(WorldClass world, int x, int z)
        {
            for (int y = 128; y >= 0; y--)
            {
                if (world.IsBlockSolid(x + 0.5f, y + 0.5f, z + 0.5f))
                    return y;
            }
            return -1;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  LookAtPlayerGoal — поворачивается лицом к игроку когда тот рядом.
    //  Не двигается сам — просто обновляет Yaw моба.
    // ══════════════════════════════════════════════════════════════════════════
    public class LookAtPlayerGoal : MobGoal
    {
        private float _lookRange;

        public LookAtPlayerGoal(float lookRange = 8f)
        {
            _lookRange = lookRange;
        }

        public override bool CanStart(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer <= _lookRange;

        public override bool ShouldContinue(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer <= _lookRange * 1.2f;

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            if (brain.Target == null) return;

            Vector3 dir = brain.Target.position - brain.Owner.Position;
            dir.Y = 0;
            if (dir.LengthSquared < 0.001f) return;

            float targetYaw = MathF.Atan2(dir.X, dir.Z) * (180f / MathF.PI);
            brain.Owner.Yaw = LerpAngle(brain.Owner.Yaw, targetYaw, 8f * dt);
        }

        private static float LerpAngle(float a, float b, float t)
        {
            float diff = ((b - a + 540f) % 360f) - 180f;
            return a + diff * MathF.Min(t, 1f);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  FollowPlayerGoal — следует за игроком в диапазоне [stopDist, startDist]
    // ══════════════════════════════════════════════════════════════════════════
    public class FollowPlayerGoal : MobGoal
    {
        private float _startDist;   // начинает идти если дальше
        private float _stopDist;    // останавливается если ближе
        private float _speed;

        public FollowPlayerGoal(float startDist = 12f, float stopDist = 2.5f, float speed = 3.5f)
        {
            _startDist = startDist;
            _stopDist = stopDist;
            _speed = speed;
        }

        public override bool CanStart(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer > _startDist && brain.CanSeePlayer;

        public override bool ShouldContinue(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer > _stopDist;

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            if (brain.Target == null) return;

            brain.MoveTarget = brain.Target.position;
            brain.WantsToMove = true;
            brain.MoveSpeed = _speed;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  MeleeAttackGoal — когда игрок близко — несётся к нему и бьёт.
    //  Наносит урон через MobEntity.OnAttackPlayer (реализуй там сам).
    // ══════════════════════════════════════════════════════════════════════════
    public class MeleeAttackGoal : MobGoal
    {
        private float _aggroRange;    // дистанция агро
        private float _attackRange;   // дистанция удара
        private float _attackCooldown;
        private float _speed;
        private float _attackTimer = 0f;

        public MeleeAttackGoal(float aggroRange = 16f, float attackRange = 1.8f,
                               float attackCooldown = 1.2f, float speed = 4.5f)
        {
            _aggroRange = aggroRange;
            _attackRange = attackRange;
            _attackCooldown = attackCooldown;
            _speed = speed;
        }

        public override bool CanStart(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer <= _aggroRange && brain.CanSeePlayer;

        public override bool ShouldContinue(MobBrain brain)
            => brain.Target != null && brain.DistToPlayer <= _aggroRange * 1.5f;

        public override void OnStart(MobBrain brain)
        {
            _attackTimer = 0.3f; // небольшая задержка перед первым ударом
        }

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            if (brain.Target == null) return;

            _attackTimer -= dt;

            if (brain.DistToPlayer > _attackRange)
            {
                // Бежим к игроку
                brain.MoveTarget = brain.Target.position;
                brain.WantsToMove = true;
                brain.MoveSpeed = _speed;
            }
            else if (_attackTimer <= 0f)
            {
                // Бьём!
                _attackTimer = _attackCooldown;
                brain.Owner.OnAttackPlayer(brain.Target);
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  PanicGoal — убегает от игрока.
    //  Активируется когда моб получил урон (Owner.JustHurt).
    // ══════════════════════════════════════════════════════════════════════════
    public class PanicGoal : MobGoal
    {
        private float _panicDuration;
        private float _panicTimer = 0f;
        private float _speed;
        private Vector3 _fleeTarget;
        private static readonly Random _rnd = new();

        public PanicGoal(float panicDuration = 5f, float speed = 5.5f)
        {
            _panicDuration = panicDuration;
            _speed = speed;
        }

        public override bool CanStart(MobBrain brain)
            => brain.Owner.JustHurt; // триггер — моба ударили

        public override bool ShouldContinue(MobBrain brain)
            => _panicTimer > 0f;

        public override void OnStart(MobBrain brain)
        {
            _panicTimer = _panicDuration;
            PickFleeTarget(brain);
        }

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            _panicTimer -= dt;

            float dist = Vector3.Distance(
                new Vector3(brain.Owner.Position.X, 0, brain.Owner.Position.Z),
                new Vector3(_fleeTarget.X, 0, _fleeTarget.Z));

            if (dist < 1.5f) PickFleeTarget(brain);

            brain.MoveTarget = _fleeTarget;
            brain.WantsToMove = true;
            brain.MoveSpeed = _speed;
        }

        private void PickFleeTarget(MobBrain brain)
        {
            if (brain.Target != null)
            {
                // Бежим В ПРОТИВОПОЛОЖНОМ направлении от игрока
                Vector3 away = brain.Owner.Position - brain.Target.position;
                away.Y = 0;
                if (away.LengthSquared > 0.001f) away.Normalize();

                // Случайное отклонение чтобы не застрять
                float angle = ((float)_rnd.NextDouble() - 0.5f) * 60f * MathF.PI / 180f;
                float cos = MathF.Cos(angle), sin = MathF.Sin(angle);
                away = new Vector3(away.X * cos - away.Z * sin, 0, away.X * sin + away.Z * cos);

                Vector3 candidate = brain.Owner.Position + away * 12f;
                int surfaceY = WanderGoal.FindSurface(brain.World, (int)candidate.X, (int)candidate.Z);
                _fleeTarget = surfaceY >= 0
                    ? new Vector3(candidate.X, surfaceY + 1f, candidate.Z)
                    : candidate;
            }
            else
            {
                // Нет игрока — рандомное направление
                float angle = (float)_rnd.NextDouble() * MathF.PI * 2f;
                _fleeTarget = brain.Owner.Position + new Vector3(MathF.Sin(angle) * 10f, 0, MathF.Cos(angle) * 10f);
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  SwimGoal — не тонет в воде (всплывает).
    //  Ставь с приоритетом 0 (выше всех).
    // ══════════════════════════════════════════════════════════════════════════
    public class SwimGoal : MobGoal
    {
        public override bool CanStart(MobBrain brain)
            => IsInWater(brain);

        public override bool ShouldContinue(MobBrain brain)
            => IsInWater(brain);

        public override void Tick(MobBrain brain, float dt, WorldClass world)
        {
            // Просто толкаем вверх
            brain.Owner.Velocity.Y += 8f * dt;
            if (brain.Owner.Velocity.Y > 4f) brain.Owner.Velocity.Y = 4f;
        }

        private static bool IsInWater(MobBrain brain)
        {
            // Проверяем: если блок на уровне центра — вода (не твёрдый, но моб утопает)
            // Можно расширить когда добавишь воду
            return false; // пока заглушка
        }
    }
}