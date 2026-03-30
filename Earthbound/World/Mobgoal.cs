using OpenTK.Mathematics;
using System;

namespace EarthBound.World.AI
{
    /// <summary>
    /// Базовый интерфейс для любого поведения моба.
    /// Каждый Goal — это одна задача: гулять, атаковать, убегать и т.д.
    /// </summary>
    public abstract class MobGoal
    {
        /// <summary>
        /// Приоритет: чем МЕНЬШЕ число — тем ВЫШЕ приоритет (1 = самый важный).
        /// </summary>
        public int Priority { get; set; }

        /// <summary>
        /// Может ли этот Goal начать выполняться прямо сейчас?
        /// </summary>
        public abstract bool CanStart(MobBrain brain);

        /// <summary>
        /// Должен ли этот Goal продолжать выполняться?
        /// (вызывается каждый тик пока Goal активен)
        /// </summary>
        public abstract bool ShouldContinue(MobBrain brain);

        /// <summary>
        /// Вызывается один раз при старте Goal.
        /// </summary>
        public virtual void OnStart(MobBrain brain) { }

        /// <summary>
        /// Вызывается каждый тик пока Goal активен.
        /// </summary>
        public abstract void Tick(MobBrain brain, float dt, WorldClass world);

        /// <summary>
        /// Вызывается один раз при остановке Goal.
        /// </summary>
        public virtual void OnStop(MobBrain brain) { }
    }
}