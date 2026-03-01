using OpenTK.Mathematics;
using EarthBound.Graphics;

namespace EarthBound.World
{
    // Базовый класс для всех будущих мобов, падающих блоков, снарядов и т.д.
    public abstract class Entity
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;
        public float Pitch;
        public bool IsDead = false;

        // Размеры хитбокса (для будущих коллизий)
        public float Width = 0.6f;
        public float Height = 1.8f;

        // Базовые методы, которые будут переопределяться у конкретных мобов
        public abstract void Update(float dt, WorldClass world);
        public abstract void Render(ShaderProgram shader, TextureArray array);
    }
}