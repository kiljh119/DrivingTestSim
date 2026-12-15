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

        static bool muted;      // 게임 창이 앞에 없음: 다시 앞으로 올 때까지 아무것도 보내지 않는다
        static float quietT;    // 멈춘 뒤 정지 신호를 되풀이해 보내는 남은 시간
        static float calm;      // 가속 없이 공회전한 시간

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
            if (muted) return;
            float lo = 0f, hi = 0f, t = Time.unscaledTime;
            calm = driving && b != null && b.EngineOn && b.Throttle < 0.05f ? calm + dt : 0f;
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
                // 공회전 떨림은 2초 뒤부터 서서히 잦아든다(손이 계속 저리지 않게)
                float ease = Mathf.Lerp(1f, 0.15f, (calm - 2f) / 2f); lo *= ease; hi *= ease;
                // 반클러치: 판이 미끄러지며 붙는 동안 차가 부르르 떤다. 시동이 꺼질 만큼 회전이 떨어지면 크게 덜컹거린다.
                lo += b.ClutchShake * (0.24f + 0.16f * Mathf.Sin(t * 2f * Mathf.PI * 8f));
                hi += b.ClutchShake * 0.14f;
                lo += b.LugShake * (0.42f + 0.33f * Mathf.Sin(t * 2f * Mathf.PI * 4.5f));
            }
            if (driving && b != null && b.SpeedKmh > 1f) hi += 0.05f * Mathf.Clamp01(b.SpeedKmh / 25f); // 노면
            if (kickT > 0f)
            {
                float k = Mathf.Clamp01(kickT / kickDur);
                lo = Mathf.Max(lo, kickLow * k); hi = Mathf.Max(hi, kickHigh * k);
                kickT -= dt;
            }
            PhoneLow = Mathf.Clamp01(lo * Gain[Level]); PhoneHigh = Mathf.Clamp01(hi * Gain[Level]);
            float g = GamePad.Connected && (GamePad.Active || !driving) ? Gain[Level] : 0f;
            Low = Mathf.Clamp01(lo * g); High = Mathf.Clamp01(hi * g);
            if (Low < 0.02f) Low = 0f; // 모터가 돌지 못하고 웅웅거리기만 하는 세기
            if (High < 0.02f) High = 0f;
            bool zero = Low == 0f && High == 0f, stop = zero && (sentLow != 0f || sentHigh != 0f);
            if (stop) quietT = 1.5f;
            else if (zero && quietT > 0f) quietT -= dt; // 무선 패드가 정지 신호를 놓쳐도 멈추도록 잠시 되풀이한다
            bool repeat = zero && quietT > 0f;
            // 초당 25번까지만: 더 자주 보내면 블루투스에 신호가 밀려 진동이 늦게 멈춘다
            if (!stop && (t < nextSend || (!repeat && Mathf.Abs(Low - sentLow) < 0.02f && Mathf.Abs(High - sentHigh) < 0.02f))) return;
            nextSend = t + (repeat && !stop ? 0.15f : 0.04f); sentLow = Low; sentHigh = High;
            GamePad.Rumble(Low, High);
        }

        /// <summary>게임 창이 앞에 있는지. 뒤로 가면 바로 멈추고, 마지막 프레임이 진동을 다시 켜지 못하게 막는다.</summary>
        public static void Focus(bool on) { muted = !on; if (!on) Stop(true); }

        /// <summary>바로 멈춘다. last = 뒤이어 프레임이 돌지 않을 때(창 전환·종료): 정지 신호를 세 번 보낸다.</summary>
        public static void Stop(bool last = false)
        {
            if (last) for (int i = 0; i < 2; i++) { GamePad.Rumble(0f, 0f); System.Threading.Thread.Sleep(15); }
            quietT = 1.5f;
            kickT = 0f; Low = High = PhoneLow = PhoneHigh = 0f; sentLow = sentHigh = 0f;
            GamePad.Rumble(0f, 0f);
        }
    }
}
