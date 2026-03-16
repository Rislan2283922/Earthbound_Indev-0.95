using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    // Weather states for Dev Menu control
    public enum WeatherState { Auto, ForceClear, ForceRain }

    public class WorldTime
    {
        public const float DAY_LENGTH_SECONDS = 1200.0f;
        public float CurrentTime { get; private set; } = 300.0f;

        public Vector3 SkyColor { get; private set; }
        public Vector3 GlobalLight { get; private set; }
        public float SunAngle { get; private set; }
        public float StarAlpha { get; private set; }

        public float RainIntensity { get; private set; } = 0.0f;
        public float ManualIntensityOverride = -1f; // -1 = авто, 0..1 = ручное
        private float rainTarget = 0.0f;

        // Timers for realistic auto weather
        private float weatherTimer = 0.0f;
        private float nextWeatherTarget = 600.0f; // Initial clear weather duration

        public WeatherState CurrentWeatherState = WeatherState.Auto;

        public void Update(float dt)
        {
            CurrentTime += dt;
            if (CurrentTime >= DAY_LENGTH_SECONDS) CurrentTime -= DAY_LENGTH_SECONDS;

            // Handle realistic randomized weather durations
            if (CurrentWeatherState == WeatherState.Auto)
            {
                weatherTimer += dt;
                if (weatherTimer > nextWeatherTarget)
                {
                    weatherTimer = 0.0f;
                    Random rnd = new Random();
                    if (rainTarget > 0.5f)
                    {
                        // Stop rain, set clear weather for 10 to 20 minutes (real time)
                        rainTarget = 0.0f;
                        nextWeatherTarget = rnd.Next(600, 1200);
                    }
                    else
                    {
                        // Start rain, set rain duration for 2 to 6 minutes (real time)
                        rainTarget = 1.0f;
                        nextWeatherTarget = rnd.Next(120, 360);
                    }
                }
            }
            else if (CurrentWeatherState == WeatherState.ForceClear) rainTarget = 0.0f;
            else if (CurrentWeatherState == WeatherState.ForceRain) rainTarget = 1.0f;

            // Smoothly transition weather intensity (visuals and sound depend on this)
            float finalTarget = ManualIntensityOverride >= 0f ? ManualIntensityOverride : rainTarget;
            RainIntensity = MathHelper.Lerp(RainIntensity, finalTarget, dt * 0.05f);

            CalculateVisuals();
        }

        public void SetTime(float time)
        {
            CurrentTime = time;
            CalculateVisuals();
        }

        private void CalculateVisuals()
        {
            float progress = CurrentTime / DAY_LENGTH_SECONDS;
            SunAngle = (progress * MathF.PI * 2.0f) - (MathF.PI / 2.0f);

            Vector3 colNight = new Vector3(0.05f, 0.05f, 0.12f);
            Vector3 colDawn = new Vector3(0.9f, 0.4f, 0.2f);
            Vector3 colDay = new Vector3(0.5f, 0.7f, 1.0f);
            Vector3 colSunset = new Vector3(0.8f, 0.3f, 0.1f);

            float lightIntensity = 0.25f;

            if (CurrentTime < 100)
            {
                float t = CurrentTime / 100.0f;
                SkyColor = Vector3.Lerp(colNight, colDawn, t);
                lightIntensity = MathHelper.Lerp(0.25f, 0.8f, t);
                StarAlpha = MathHelper.Lerp(1.0f, 0.3f, t);
            }
            else if (CurrentTime < 200)
            {
                float t = (CurrentTime - 100) / 100.0f;
                SkyColor = Vector3.Lerp(colDawn, colDay, t);
                lightIntensity = MathHelper.Lerp(0.8f, 1.0f, t);
                StarAlpha = MathHelper.Lerp(0.3f, 0.0f, t);
            }
            else if (CurrentTime < 600)
            {
                SkyColor = colDay;
                lightIntensity = 1.0f;
                StarAlpha = 0.0f;
            }
            else if (CurrentTime < 700)
            {
                float t = (CurrentTime - 600) / 100.0f;
                SkyColor = Vector3.Lerp(colDay, colSunset, t);
                lightIntensity = MathHelper.Lerp(1.0f, 0.8f, t);
                StarAlpha = MathHelper.Lerp(0.0f, 0.3f, t);
            }
            else if (CurrentTime < 800)
            {
                float t = (CurrentTime - 700) / 100.0f;
                SkyColor = Vector3.Lerp(colSunset, colNight, t);
                lightIntensity = MathHelper.Lerp(0.8f, 0.25f, t);
                StarAlpha = MathHelper.Lerp(0.3f, 1.0f, t);
            }
            else
            {
                SkyColor = colNight;
                lightIntensity = 0.25f;
                StarAlpha = 1.0f;
            }

            // Darken sky and light during rain
            if (RainIntensity > 0.01f)
            {
                Vector3 rainCloudColor = new Vector3(0.4f, 0.45f, 0.5f);
                SkyColor = Vector3.Lerp(SkyColor, rainCloudColor, RainIntensity * 0.8f);
                lightIntensity *= (1.0f - (RainIntensity * 0.4f));
            }

            GlobalLight = new Vector3(lightIntensity);
        }
    }
}