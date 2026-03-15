using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public class WorldTime
    {
        // Total cycle length in real seconds (20 minutes = 1200 seconds)
        public const float DAY_LENGTH_SECONDS = 1200.0f;

        // Current time in seconds (0 to 1200)
        public float CurrentTime { get; private set; } = 300.0f; // Start at 5 mins (Day)

        // Visual properties
        public Vector3 SkyColor { get; private set; }
        public Vector3 GlobalLight { get; private set; }
        public float SunAngle { get; private set; } // Rotation in radians
        public float StarAlpha { get; private set; }

        // Cycle phases (in seconds)
        // 0-120: Dawn
        // 120-720: Day (10 mins)
        // 720-840: Sunset
        // 840-1200: Night (6 mins)

        public void Update(float dt)
        {
            CurrentTime += dt;
            if (CurrentTime >= DAY_LENGTH_SECONDS) CurrentTime -= DAY_LENGTH_SECONDS;

            CalculateVisuals();
        }

        public void SetTime(float time)
        {
            CurrentTime = time;
            CalculateVisuals();
        }

        private void CalculateVisuals()
        {
            // Вычисляем угол солнца
            float progress = CurrentTime / DAY_LENGTH_SECONDS;
            SunAngle = (progress * MathF.PI * 2.0f) - (MathF.PI / 2.0f);

            // Базовые цвета неба
            Vector3 colNight = new Vector3(0.05f, 0.05f, 0.12f); // Ночь
            Vector3 colDawn = new Vector3(0.9f, 0.4f, 0.2f);     // Рассвет
            Vector3 colDay = new Vector3(0.5f, 0.7f, 1.0f);      // День
            Vector3 colSunset = new Vector3(0.8f, 0.3f, 0.1f);   // Закат

            float lightIntensity = 0.25f;

            // --- ПЛАВНЫЕ ФАЗЫ ---
            if (CurrentTime < 100) // 1. РАССВЕТ (Из ночи в утреннюю зарю)
            {
                float t = CurrentTime / 100.0f;
                SkyColor = Vector3.Lerp(colNight, colDawn, t);
                lightIntensity = MathHelper.Lerp(0.25f, 0.8f, t);
                StarAlpha = MathHelper.Lerp(1.0f, 0.3f, t);
            }
            else if (CurrentTime < 200) // 2. УТРО (От зари до ясного неба)
            {
                float t = (CurrentTime - 100) / 100.0f;
                SkyColor = Vector3.Lerp(colDawn, colDay, t);
                lightIntensity = MathHelper.Lerp(0.8f, 1.0f, t);
                StarAlpha = MathHelper.Lerp(0.3f, 0.0f, t);
            }
            else if (CurrentTime < 600) // 3. ДЕНЬ (Солнце в зените)
            {
                SkyColor = colDay;
                lightIntensity = 1.0f;
                StarAlpha = 0.0f;
            }
            else if (CurrentTime < 700) // 4. ВЕЧЕР (Светлеет к закату)
            {
                float t = (CurrentTime - 600) / 100.0f;
                SkyColor = Vector3.Lerp(colDay, colSunset, t);
                lightIntensity = MathHelper.Lerp(1.0f, 0.8f, t);
                StarAlpha = MathHelper.Lerp(0.0f, 0.3f, t);
            }
            else if (CurrentTime < 800) // 5. СУМЕРКИ (От заката до ночи)
            {
                float t = (CurrentTime - 700) / 100.0f;
                SkyColor = Vector3.Lerp(colSunset, colNight, t);
                lightIntensity = MathHelper.Lerp(0.8f, 0.25f, t);
                StarAlpha = MathHelper.Lerp(0.3f, 1.0f, t);
            } 
            else // 6. НОЧЬ
            {
                SkyColor = colNight;
                lightIntensity = 0.25f;
                StarAlpha = 1.0f;
            }

            GlobalLight = new Vector3(lightIntensity);
        }
    }
}