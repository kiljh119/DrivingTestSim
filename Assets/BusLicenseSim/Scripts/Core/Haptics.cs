using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 패드 진동. 엔진 떨림(공회전·회전수), 반클러치 미끄럼, 시동이 꺼지기 직전의 덜컹거림, 연석·충돌 충격을 두 개의 모터로 낸다.
    /// Low = 왼쪽(묵직한) 모터, High = 오른쪽(잔잔한) 모터. XInput(Xbox 방식) 패드만 진동한다.
    /// </summary>
    public static class Haptics
    {
        public static readonly string[] LevelNames = { "끔", "약하게", "보통", "강하게" };
        static readonly float[] Gain = { 0f, 0.55f, 1f, 1.5f };
        static int level = -1;
        /// <summary>마지막으로 내보낸 세기(점검용).</summary>
        public static float Low, High;
        /// <summary>폰으로 보내는 세기(패드가 없어도 나온다).</summary>
        public static float PhoneLow, PhoneHigh;

        static float kickLow, kickHigh, kickT, kickDur, nextSend, sentLow = -1f, sentHigh = -1f;

        public static int Level
        {
            get { if (level < 0) level = Mathf.Clamp(PhoneDash.TestMode ? 2 : PlayerPrefs.GetInt("rumble", 2), 0, 3); return level; }
            set
            {
                level = Mathf.Clamp(value, 0, 3);
                if (!PhoneDash.TestMode) { PlayerPrefs.SetInt("rumble", level); PlayerPrefs.Save(); }
            }
        }

        /// <summary>짧은 충격. 더 센 충격이 진행 중이면 그것을 유지한다.</summary>
        public static void Kick(float low, float high, float sec)
        {
            float left = kickDur > 0f ? Mathf.Clamp01(kickT / kickDur) : 0f;
            if (low + high < (kickLow + kickHigh) * left) return;
            kickLow = low; kickHigh = high; kickT = kickDur = sec;
        }

        /// <summary>매 프레임 호출. driving 이 아니면 충격만 남기고 조용히 한다(메뉴에서 세기를 바꿀 때 맛보기용).</summary>
        public static void Tick(BusController b, bool driving, float dt)
        {
            float lo = 0f, hi = 0f, t = Time.unscaledTime;
            if (driving && b != null && b.EngineRadS > 1f)
            {
                var s = b.Spec;
                float rev = Mathf.Clamp01((b.Rpm - s.IdleRpm) / (s.MaxRpm - s.IdleRpm));
                if (b.EngineOn)
                {
                    lo += s.Style == VehicleStyle.Bus ? 0.11f : (s.Style == VehicleStyle.Truck ? 0.09f : 0.045f); // 공회전 떨림
                    lo += 0.06f * rev;
                    hi += 0.16f * rev + 0.05f * b.Throttle;
                    if (s.AutoTransmission && (b.AutoSlot == 1 || b.AutoSlot == 3) && b.SpeedKmh < 0.5f) lo += 0.04f; // D단에서 브레이크로 잡고 있을 때
                }
                // 반클러치: 판이 미끄러지며 붙는 동안 차가 부르르 떤다. 시동이 꺼질 만큼 회전이 떨어지면 크게 덜컹거린다.
                lo += b.ClutchShake * (0.24f + 0.16f * Mathf.Sin(t * 2f * Mathf.PI * 8f));
                hi += b.ClutchShake * 0.14f;
                lo += b.LugShake * (0.42f + 0.33f * Mathf.Sin(t * 2f * Mathf.PI * 4.5f));
            }
            if (driving && b != null) hi += 0.05f * Mathf.Clamp01(b.SpeedKmh / 25f); // 노면
            if (kickT > 0f)
            {
                float k = Mathf.Clamp01(kickT / kickDur);
                lo = Mathf.Max(lo, kickLow * k); hi = Mathf.Max(hi, kickHigh * k);
                kickT -= dt;
            }
            PhoneLow = Mathf.Clamp01(lo * Gain[Level]); PhoneHigh = Mathf.Clamp01(hi * Gain[Level]);
            float g = GamePad.Connected && (GamePad.Active || !driving) ? Gain[Level] : 0f;
            Low = Mathf.Clamp01(lo * g); High = Mathf.Clamp01(hi * g);
            bool stop = Low == 0f && High == 0f && (sentLow != 0f || sentHigh != 0f);
            if (!stop && (t < nextSend || (Mathf.Abs(Low - sentLow) < 0.012f && Mathf.Abs(High - sentHigh) < 0.012f))) return;
            nextSend = t + 0.02f; sentLow = Low; sentHigh = High;
            GamePad.Rumble(Low, High);
        }

        public static void Stop()
        {
            kickT = 0f; Low = High = PhoneLow = PhoneHigh = 0f; sentLow = sentHigh = -1f;
            GamePad.Rumble(0f, 0f);
        }
    }
}
