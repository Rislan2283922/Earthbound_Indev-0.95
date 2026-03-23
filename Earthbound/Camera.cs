using EarthBound.World.Blocks;
using EarthBound.World;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
namespace EarthBound
{
    public class Camera
    {
        private float SCREENWIDTH;
        private float SCREENHEIGHT;

    // -- MOVEMENT SETTINGS --
    // Увеличили ускорение, чтобы персонаж сразу набирал скорость (фикс "вязкого" управления)
    private const float ACCELERATION = 80.0f;
        private const float FRICTION = 10.0f;
        private const float AIR_FRICTION = 2.0f;
        // --- SCREEN SHAKE ---
        public float ShakeTimer = 0.0f;
        public float ShakeIntensity = 0.0f;
        private static readonly Random _shakeRng = new Random();

        public void AddShake(float time, float intensity)
        {
            ShakeTimer = time;
            ShakeIntensity = intensity;
        }
        // Увеличили скорость ходьбы. Спринт оставили (или чуть подтянули для баланса)
        private const float MAX_SPEED_WALK = 6.0f;
        private const float MAX_SPEED_SPRINT = 7.5f;

        private const float JUMP_FORCE = 9.0f;
        private const float GRAVITY = 28.0f;
        private float safetyTimer = 0.0f; // Таймер безопасности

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

        // --- NEW: Walking Distance for Audio ---
        public float WalkDistance = 0.0f;
        // -------------------------------------

        public Vector3 Front { get; private set; }
        public bool JustLanded = false;

        // -- COLLISION --
        private const float PLAYER_WIDTH = 0.6f;
        // Increased height to accommodate higher camera
        private const float PLAYER_HEIGHT = 1.9f;
        // User requested ~1.8 blocks height for camera view
        private const float EYE_LEVEL = 1.8f;

        // Changed FOV to 70 as requested
        private float currentFov = 70.0f;
        public float bobTimer = 0.0f;
        private float currentBobOffset = 0.0f;

        public float currentBobOffsetX = 0.0f;
        public float strafeTilt = 0.0f; // Наклон при ходьбе вбок
        public float fallDip = 0.0f;    // Просадка камеры при приземлении

        private bool firstMove = true;
        private Vector2 lastPos;

        // --- DAMAGE & FALLING ---
        public float DamageFlash = 0.0f; // 0 to 1 (Red overlay alpha)
        public float DamageTilt = 0.0f;  // Angle in degrees

        private bool wasGrounded = false;
        private float airPeakY = 0.0f;
        public int PendingDamage = 0; // Read by Game.cs

        // --- DEATH CAM ---
        private float deathTimer = 0.0f;
        private Vector3 deathCenter = Vector3.Zero;

        public Camera(float width, float height, Vector3 position)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
            this.position = position;
            this.rawRotation = new Vector3(0, -90, 0);
            this.smoothRotation = rawRotation;
            this.airPeakY = position.Y;
            UpdateVectors();
        }
        // Вызывать сразу после телепортации или загрузки!
        public void ResetFallState()
        {
            airPeakY = position.Y;
            velocity = Vector3.Zero;
            PendingDamage = 0;
            wasGrounded = true;
            safetyTimer = 1.0f; // <-- Даем 1 секунду неуязвимости к гравитации
        }

        // Если мы мертвы, камера летает где попало. 
        // Сохранять эту позицию нельзя, иначе при загрузке мы будем в небе.
        // Возвращаем позицию тела (центра смерти).
        public Vector3 GetPositionForSave(bool isDead)
        {
            return isDead ? deathCenter : position;
        }

        // Чтобы при загрузке мертвого сохранения камера сразу начинала крутиться
        public void SetDeathState(Vector3 bodyPos)
        {
            deathCenter = bodyPos;
            deathTimer = 0.0f;
            // Ставим камеру чуть выше, чтобы сразу начать облет
            position = bodyPos + new Vector3(0, 5, 0);
        }
        public void UpdateSize(float width, float height)
        {
            SCREENWIDTH = width;
            SCREENHEIGHT = height;
        }

        public Vector3 GetEyePosition()
        {
            return position + new Vector3(0, EYE_LEVEL + currentBobOffset, 0);
        }

        private void UpdateVectors()
        {
            float pitchRad = MathHelper.DegreesToRadians(smoothRotation.X);
            float yawRad = MathHelper.DegreesToRadians(smoothRotation.Y);

            Front = new Vector3(
                MathF.Cos(pitchRad) * MathF.Cos(yawRad),
                MathF.Sin(pitchRad),
                MathF.Cos(pitchRad) * MathF.Sin(yawRad)
            ).Normalized();
        }

        public Matrix4 GetViewMatrix()
        {
            UpdateVectors();

            // Делаем реалистичное покачивание "восьмеркой"
            float bobMultiplier = IsGrounded(null) ? 1.0f : 0.0f;
            currentBobOffset = MathF.Sin(bobTimer) * BOB_AMPLITUDE * bobMultiplier;
            currentBobOffsetX = MathF.Cos(bobTimer * 0.5f) * (BOB_AMPLITUDE * 0.8f) * bobMultiplier;

            if (velocity.Length < 0.5f)
            {
                currentBobOffset = MathHelper.Lerp(currentBobOffset, 0, 0.1f);
                currentBobOffsetX = MathHelper.Lerp(currentBobOffsetX, 0, 0.1f);
            }

            Vector3 eyePos = GetEyePosition();
            // Сдвигаем камеру по X для эффекта переваливания
            Vector3 rightFlat = Vector3.Normalize(Vector3.Cross(Front, Vector3.UnitY));
            eyePos += rightFlat * currentBobOffsetX;
            // Просадка при приземлении
            eyePos.Y -= fallDip;

            // --- CAMERA SHAKE ---
            if (ShakeTimer > 0)
            {
                float sx = ((float)_shakeRng.NextDouble() - 0.5f) * ShakeIntensity;
                float sy = ((float)_shakeRng.NextDouble() - 0.5f) * ShakeIntensity;
                float sz = ((float)_shakeRng.NextDouble() - 0.5f) * ShakeIntensity;
                eyePos += new Vector3(sx, sy, sz);
            }

            // Комбинируем наклон от урона и наклон от стрейфа (A/D)
            Matrix4 tiltMat = Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(DamageTilt + strafeTilt));

            return Matrix4.LookAt(eyePos, eyePos + Front, Vector3.UnitY) * tiltMat;
        }

        public Matrix4 GetProjectionMatrix()
        {
            // Увеличили дальность с 300.0f до 800.0f, чтобы облака не обрезались по краям экрана
            return Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(currentFov), SCREENWIDTH / SCREENHEIGHT, 0.1f, 800.0f);
        }

        public void TriggerDamageEffect()
        {
            DamageFlash = 0.8f; // Bright red flash
            DamageTilt = 10.0f; // Tilt left
        }
        // Сброс мыши при выходе из меню, чтобы камеру не дергало
        public void ResetMouse()
        {
            firstMove = true;
        }
        public void Reset()
        {
            velocity = Vector3.Zero;
            DamageFlash = 0;
            DamageTilt = 0;
            PendingDamage = 0;
            airPeakY = position.Y;
            smoothRotation = rawRotation;
            deathTimer = 0;
        }

        internal void Update(KeyboardState input, MouseState mouse, FrameEventArgs e, WorldClass world, bool isDead)
        {
            float dt = (float)e.Time;
            if (dt > 0.1f) dt = 0.1f;

            // --- DAMAGE EFFECTS DECAY ---
            if (DamageFlash > 0)
            {
                DamageFlash -= dt * 2.0f; // Fade out red
                if (DamageFlash < 0) DamageFlash = 0;
            }

            if (MathF.Abs(DamageTilt) > 0.1f)
            {
                // Smoothly return tilt to 0
                DamageTilt = MathHelper.Lerp(DamageTilt, 0, dt * 5.0f);
            }

            // --- DEATH CAMERA LOGIC ---
            if (isDead)
            {
                if (deathTimer == 0) deathCenter = position; // Capture death spot
                deathTimer += dt;

                if (ShakeTimer > 0)
                {
                    ShakeTimer -= dt;
                    ShakeIntensity = MathHelper.Lerp(ShakeIntensity, 0, dt * 2.0f);

                    // Если таймер вышел, ЖЕСТКО обнуляем интенсивность
                    if (ShakeTimer <= 0)
                    {
                        ShakeTimer = 0;
                        ShakeIntensity = 0;
                    }
                }
                // Spiral up and around
                float radius = 5.0f;
                float speed = 0.5f;
                float height = Math.Min(deathTimer * 2.0f, 10.0f);

                position.X = deathCenter.X + MathF.Cos(deathTimer * speed) * radius;
                position.Z = deathCenter.Z + MathF.Sin(deathTimer * speed) * radius;
                position.Y = deathCenter.Y + height;

                // Look at death body (center)
                Vector3 direction = (deathCenter - position).Normalized();
                rawRotation.Y = MathHelper.RadiansToDegrees(MathF.Atan2(direction.Z, direction.X));
                rawRotation.X = MathHelper.RadiansToDegrees(MathF.Asin(direction.Y));

                smoothRotation = Vector3.Lerp(smoothRotation, rawRotation, dt * 5.0f);
                return; // Stop processing movement
            }


            // --- NORMAL MOVEMENT ---

            if (firstMove) { lastPos = new Vector2(mouse.X, mouse.Y); firstMove = false; }
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            float multX = Settings.InvertMouseX ? -1 : 1;
            float multY = Settings.InvertMouseY ? 1 : -1; // Y по дефолту инвертирован формулами OpenTK

            rawRotation.Y += deltaX * MOUSE_SENSITIVITY * Settings.Sensitivity * multX;
            rawRotation.X += deltaY * MOUSE_SENSITIVITY * Settings.Sensitivity * multY;
            rawRotation.X = Math.Clamp(rawRotation.X, -89f, 89f);

            smoothRotation = Vector3.Lerp(smoothRotation, rawRotation, dt * SMOOTH_LOOK_SPEED);
            float yawRad = MathHelper.DegreesToRadians(rawRotation.Y);
            Vector3 frontFlat = new Vector3(MathF.Cos(yawRad), 0, MathF.Sin(yawRad)).Normalized();
            Vector3 rightFlat = Vector3.Normalize(Vector3.Cross(frontFlat, Vector3.UnitY));

            // ТЕПЕРЬ БЕГ НА CTRL
            bool isSprinting = input.IsKeyDown(Keys.LeftControl);

            float r = 0.25f; // радиус туловища игрока
            bool feetInWater = world != null && (
                world.IsWater(position.X, position.Y + 0.2f, position.Z) ||
                world.IsWater(position.X - r, position.Y + 0.2f, position.Z - r) ||
                world.IsWater(position.X + r, position.Y + 0.2f, position.Z + r)
            );
            bool eyesInWater = world != null && (
                world.IsWater(position.X, position.Y + EYE_LEVEL, position.Z) ||
                world.IsWater(position.X - r, position.Y + EYE_LEVEL, position.Z - r) ||
                world.IsWater(position.X + r, position.Y + EYE_LEVEL, position.Z + r)
            );


            // Мы "в жидкости", если хотя бы ноги или глаза в воде
            bool isInLiquid = eyesInWater || feetInWater;

            bool onGround = IsGrounded(world);

            // === ФИКС НАКОПЛЕНИЯ УРОНА ===
            if (isInLiquid)
            {
                // Если мы в воде - мы в безопасности.
                // Сбрасываем точку "начала падения" на текущую позицию.
                airPeakY = position.Y;
                PendingDamage = 0;
                wasGrounded = true; // Считаем, что мы "на земле", чтобы логика прыжков работала
            }
            else if (!onGround)
            {
                // Мы в воздухе и НЕ в воде. Запоминаем максимальную высоту.
                if (position.Y > airPeakY) airPeakY = position.Y;
            }

            if (onGround && !wasGrounded && !isInLiquid)
            {
                float fallDistance = airPeakY - position.Y;

                if (fallDistance > 0.3f) { JustLanded = true; }
                if (fallDistance > 4.0f)
                {
                    int dmg = (int)(fallDistance - 3.0f);
                    if (dmg > 0) PendingDamage += dmg;
                }
                airPeakY = position.Y;
            }

            // Жестко привязываем высшую точку к текущей высоте, когда стоим на земле (убирает баг скольжения по лестницам)
            if (onGround && !isInLiquid)
            {
                airPeakY = position.Y;
            }

            // Если на земле — постоянно обновляем airPeakY чтобы не копился ложный перепад
            if (onGround && !isInLiquid)
            {
                airPeakY = Math.Max(airPeakY, position.Y);
            }

            wasGrounded = onGround || isInLiquid; // В воде мы как бы "на земле" для логики состояний
                                                  // -------------------------

            // ====== NOCLIP LOGIC ======
            if (Settings.NoClip)
            {
                velocity = Vector3.Zero; // Нет инерции в NoClip
                float noclipSpeed = input.IsKeyDown(Keys.LeftControl) ? 30.0f : 10.0f;

                Vector3 nextPos;
                nextPos = position + Front * noclipSpeed * dt;
                if (input.IsKeyDown(Keys.W) && (world == null || world.IsChunkReady(nextPos.X, nextPos.Z))) position = nextPos;
                nextPos = position - Front * noclipSpeed * dt;
                if (input.IsKeyDown(Keys.S) && (world == null || world.IsChunkReady(nextPos.X, nextPos.Z))) position = nextPos;
                nextPos = position - rightFlat * noclipSpeed * dt;
                if (input.IsKeyDown(Keys.A) && (world == null || world.IsChunkReady(nextPos.X, nextPos.Z))) position = nextPos;
                nextPos = position + rightFlat * noclipSpeed * dt;
                if (input.IsKeyDown(Keys.D) && (world == null || world.IsChunkReady(nextPos.X, nextPos.Z))) position = nextPos;
                if (input.IsKeyDown(Keys.Space)) position.Y += noclipSpeed * dt;
                if (input.IsKeyDown(Keys.LeftShift)) position.Y -= noclipSpeed * dt;

                return; // Полностью пропускаем коллизии и гравитацию!
            }
            // ==========================

            Vector3 wishDir = Vector3.Zero;
            if (input.IsKeyDown(Keys.W)) wishDir += frontFlat;
            if (input.IsKeyDown(Keys.S)) wishDir -= frontFlat;
            if (input.IsKeyDown(Keys.A)) wishDir -= rightFlat;
            if (input.IsKeyDown(Keys.D)) wishDir += rightFlat;

            if (wishDir.LengthSquared > 0) wishDir.Normalize();

            // Скорость. В воде медленнее.
            float maxSpeed = isInLiquid ? 3.5f : (isSprinting ? MAX_SPEED_SPRINT : MAX_SPEED_WALK);
            float friction = (onGround && !isInLiquid) ? FRICTION : AIR_FRICTION;

            // Если в воде - сильное трение, чтобы не скользить
            if (isInLiquid) friction = 5.0f;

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

            if (safetyTimer > 0)
            {
                safetyTimer -= dt;
                velocity.Y = 0; // Держим игрока в воздухе
            }
            else
            {
                // Стандартная логика гравитации
                if (isInLiquid)
                {
                    velocity.Y -= GRAVITY * 0.2f * dt; // Медленное падение в воде
                    if (input.IsKeyDown(Keys.Space)) velocity.Y += ACCELERATION * dt * 0.5f; // Плывем вверх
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
            }


            // Collisions X
            float nextX = position.X + velocity.X * dt;
            // Блокируем движение если чанк впереди ещё не загружен
            bool chunkReadyX = world == null || world.IsChunkReady(nextX, position.Z);
            if (chunkReadyX)
            {
                position.X += velocity.X * dt;
                if (CheckCollision(position, world))
                {
                    if (onGround && !CheckCollision(position + new Vector3(0, 0.6f, 0), world))
                    {
                        position.Y += 0.6f;
                        if (CheckCollision(position, world))
                        {
                            position.Y -= 0.6f;
                            position.X -= velocity.X * dt;
                        }
                    }
                    else
                    {
                        position.X -= velocity.X * dt;
                    }
                }
            }
            else
            {
                velocity.X *= 0.0f; // тормозим чтобы не накапливалась скорость
            }

            // Collisions Z
            float nextZ = position.Z + velocity.Z * dt;
            bool chunkReadyZ = world == null || world.IsChunkReady(position.X, nextZ);
            if (chunkReadyZ)
            {
                position.Z += velocity.Z * dt;
                if (CheckCollision(position, world))
                {
                    if (onGround && !CheckCollision(position + new Vector3(0, 0.6f, 0), world))
                    {
                        position.Y += 0.6f;
                        if (CheckCollision(position, world))
                        {
                            position.Y -= 0.6f;
                            position.Z -= velocity.Z * dt;
                        }
                    }
                    else
                    {
                        position.Z -= velocity.Z * dt;
                    }
                }
            }
            else
            {
                velocity.Z *= 0.0f;
            }

            // Collisions Y
            position.Y += velocity.Y * dt;
            if (CheckCollision(position, world))
            {
                position.Y -= velocity.Y * dt; // Откатываем полный шаг

                // Двигаем игрока мелкими шажками вплотную к земле или потолку
                float step = velocity.Y * dt;
                for (int i = 0; i < 8; i++) // 8 итераций дают отличную точность
                {
                    step /= 2.0f;
                    position.Y += step;

                    // Если при этом микрошаге врезались - откатываем его
                    if (CheckCollision(position, world))
                    {
                        position.Y -= step;
                    }
                }

                velocity.Y = 0; // Теперь мы лежим идеально ровно на блоке, скорость можно обнулять
            }

            if (onGround && horizontalVel.Length > 0.1f && Settings.ViewBobbing)
            {
                bobTimer += dt * (isSprinting ? BOB_FREQUENCY * 1.3f : BOB_FREQUENCY);
                WalkDistance += horizontalVel.Length * dt;
            }
            else if (!Settings.ViewBobbing) bobTimer = 0; // Если выключено, не трясемся

            float targetFov = (isSprinting && horizontalVel.Length > 4f) ? Settings.FOV + 10.0f : Settings.FOV;
            currentFov = MathHelper.Lerp(currentFov, targetFov, dt * 5.0f);

            // --- ЛОГИКА НАКЛОНОВ И ТОЛЧКОВ ---
            // Наклон при стрейфе
            float targetTilt = 0.0f;
            if (onGround && !isInLiquid && Settings.NoClip == false)
            {
                if (input.IsKeyDown(Keys.A)) targetTilt = 1.5f;
                if (input.IsKeyDown(Keys.D)) targetTilt = -1.5f;
            }
            strafeTilt = MathHelper.Lerp(strafeTilt, targetTilt, dt * 8.0f);

            // Затухание толчка при приземлении
            if (fallDip > 0)
            {
                fallDip = MathHelper.Lerp(fallDip, 0, dt * 10.0f);
            }
        }

        private bool IsGrounded(WorldClass world)
        {
            if (world == null) return false;
            // Уменьшаем ширину хитбокса на 0.05f только для проверки земли, 
            // чтобы трение боком о стену (серфинг по скале) не считалось приземлением.
            return CheckCollision(position - new Vector3(0, 0.05f, 0), world, 0.05f);
        }

        private bool CheckCollision(Vector3 pos, WorldClass world, float shrink = 0.0f)
        {
            if (world == null) return false;

            // Отнимаем shrink, чтобы сделать хитбокс тоньше (если нужно)
            float r = (PLAYER_WIDTH / 2.0f) - shrink;
            float h = PLAYER_HEIGHT;

            // Определяем диапазон блоков, которые может задеть игрок
            int minX = (int)MathF.Floor(pos.X - r + 0.5f);
            int maxX = (int)MathF.Floor(pos.X + r + 0.5f);
            int minY = (int)MathF.Floor(pos.Y + 0.5f);
            int maxY = (int)MathF.Floor(pos.Y + h - 0.1f + 0.5f);
            int minZ = (int)MathF.Floor(pos.Z - r + 0.5f);
            int maxZ = (int)MathF.Floor(pos.Z + r + 0.5f);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        BlockType type = world.GetBlock(new Vector3(x, y, z));
                        if (type == BlockType.AIR || !EarthBound.World.Blocks.BlocksManager.GetBlock(type).IsSolid) continue;

                        byte data = world.GetBlockData(new Vector3(x, y, z));
                        var boxes = EarthBound.World.Blocks.BlocksManager.GetBlock(type).GetBoundingBoxes(data);

                        Vector3 blockCenter = new Vector3(x, y, z);

                        foreach (var box in boxes)
                        {
                            // ИСПРАВЛЕНИЕ: Убрано +0.5f. Координата блока (x,y,z) — это уже его центр.
                            // box.Min/Max — это смещение от центра (-0.5 до 0.5).
                            Vector3 bMin = blockCenter + box.Min;
                            Vector3 bMax = blockCenter + box.Max;

                            if (pos.X + r > bMin.X && pos.X - r < bMax.X &&
                                pos.Y + h > bMin.Y && pos.Y < bMax.Y &&
                                pos.Z + r > bMin.Z && pos.Z - r < bMax.Z)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            return false;
        }
    }
}
