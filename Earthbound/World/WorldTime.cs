using OpenTK.Mathematics;
using System;

namespace EarthBound.World
{
    public enum WeatherState { Auto, ForceClear, ForceRain }

    public class WorldTime
    {
        public const float DAY_LENGTH_SECONDS = 1200.0f;
        public float CurrentTime { get; private set; } = 300.0f;

        public Vector3 SkyColor { get; private set; }
        public Vector3 GlobalLight { get; private set; }
        public float SunAngle { get; private set; }
        public float StarAlpha { get; private set; }

        private float _rainIntensity = 0.0f;
        public float RainIntensity => _rainIntensity;

        private float rainTarget = 0.0f;
        // Wind
        public float WindStrength { get; set; } = 0f;      // 0..1
        public float WindAngleDeg { get; set; } = 0f;       // градусы: 0=Восток, 90=Север, 180=Запад, 270=Юг
        public Vector2 WindDir => new Vector2(
            MathF.Cos(WindAngleDeg * MathF.PI / 180f),
           -MathF.Sin(WindAngleDeg * MathF.PI / 180f));

        public float WeatherTimer { get; private set; } = 0.0f;
        public float NextWeatherTarget { get; private set; } = 600.0f;

        public WeatherState CurrentWeatherState = WeatherState.Auto;
        public float ManualIntensityOverride = -1f; // -1 = авто, 0..1 = ручное

        public void Update(float dt)
        {
            CurrentTime += dt;
            if (CurrentTime >= DAY_LENGTH_SECONDS)
                CurrentTime -= DAY_LENGTH_SECONDS;

            if (CurrentWeatherState == WeatherState.Auto)
            {
                WeatherTimer += dt;

                if (WeatherTimer > NextWeatherTarget)
                {
                    WeatherTimer = 0.0f;

                    Random rnd = new Random();

                    if (rainTarget > 0.5f)
                    {
                        rainTarget = 0.0f;
                        NextWeatherTarget = rnd.Next(600, 1200);
                    }
                    else
                    {
                        rainTarget = 1.0f;
                        NextWeatherTarget = rnd.Next(120, 360);
                    }
                }
            }
            else if (CurrentWeatherState == WeatherState.ForceClear)
            {
                rainTarget = 0.0f;
            }
            else if (CurrentWeatherState == WeatherState.ForceRain)
            {
                rainTarget = 1.0f;
            }

            _rainIntensity = MathHelper.Lerp(_rainIntensity, rainTarget, dt * 0.05f);

            CalculateVisuals();
        }

        public void SetTime(float time)
        {
            CurrentTime = time;
            CalculateVisuals();
        }

        public void SetWeatherState(float rainIntensity, float weatherTimer, float nextWeatherTarget, WeatherState state)
        {
            _rainIntensity = rainIntensity;
            WeatherTimer = weatherTimer;
            NextWeatherTarget = nextWeatherTarget;
            CurrentWeatherState = state;

            rainTarget = rainIntensity > 0.1f ? 1f : 0f;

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

            if (_rainIntensity > 0.01f)
            {
                Vector3 rainCloudColor = new Vector3(0.4f, 0.45f, 0.5f);

                SkyColor = Vector3.Lerp(SkyColor, rainCloudColor, _rainIntensity * 0.8f);
                lightIntensity *= (1.0f - (_rainIntensity * 0.4f));
            }

            GlobalLight = new Vector3(lightIntensity);
        }
    }
}