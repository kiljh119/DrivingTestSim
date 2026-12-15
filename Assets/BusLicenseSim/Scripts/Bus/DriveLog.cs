using System.IO;
using System.Text;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 시동이 꺼진 이유 찾기용 기록. 최근 6초의 조작과 엔진 상태를 들고 있다가 시동이 꺼지면 파일에 적는다.
    /// 파일: %USERPROFILE%\AppData\LocalLow\DefaultCompany\BusLicenseSim\drive_log.txt (이 컴퓨터에만 남는다)
    /// </summary>
    public static class DriveLog
    {
        const int N = 60; const float Step = 0.1f;
        static readonly string[] rows = new string[N];
        static int count; static float t, acc;

        public static string FilePath { get { return Path.Combine(Application.persistentDataPath, PhoneDash.TestMode ? "drive_log_test.txt" : "drive_log.txt"); } }

        public static void Clear() { count = 0; t = acc = 0f; }

        public static void Sample(BusController b, float dt)
        {
            t += dt; acc += dt; if (acc < Step) return; acc = 0f; rows[count++ % N] = Row(b);
        }

        static string Row(BusController b)
        {
            string by = GameInput.Held(K.LShift) ? "키보드Shift" : GamePad.Held(Pad.LB) ? "패드LB" : PhoneDash.Clutch >= 0f ? "폰" : GamePad.S.RY < -0.02f ? "패드스틱" : b.ClutchHold ? "고정" : "뗌";
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0,7:0.0}초 {1,5:0}rpm {2,5:0.0}km/h {3}단 클러치{4:0.00}({5}) 가속{6:0.00} 브레이크{7:0.00} 주차{8} 경사{9:0.0}도",
                t, b.Rpm, b.Speed * 3.6f, b.GearName, b.ClutchPedal, by, b.Throttle, b.BrakePedal, b.ParkingBrake ? "채움" : "풀림", b.Pitch * Mathf.Rad2Deg);
        }

        /// <summary>시동이 꺼진 순간의 상태로 가장 그럴듯한 이유를 고른다.</summary>
        public static string StallReason(BusController b)
        {
            float kmh = b.SpeedKmh; bool up = b.Pitch * (b.Gear < 0 ? -1f : 1f) > 0.03f;
            if (b.ParkingBrake) return "주차브레이크를 채운 채 클러치를 뗐습니다";
            if (b.BrakePedal > 0.1f) return "브레이크를 밟을 때 클러치를 같이 밟지 않았습니다";
            if (b.Gear >= 3 && kmh < 10f) return b.Gear + "단은 이 속도에 너무 높은 기어입니다";
            if (up) return "오르막에서 가속이 부족했습니다";
            if (b.Gear == 2 && b.Spec.Style != VehicleStyle.Bus) return "2단으로 출발했습니다. 1단으로 출발하세요";
            return b.Throttle < 0.1f ? "가속 없이 클러치를 너무 빨리 뗐습니다" : "클러치를 너무 빨리 뗐습니다";
        }

        public static void Write(BusController b, string what)
        {
            try
            {
                var s = new StringBuilder();
                s.Append("\r\n[").Append(System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("] ").Append(b.Spec.Style).Append(" · ").Append(what).Append("\r\n");
                for (int i = Mathf.Max(0, count - N); i < count; i++) s.Append(rows[i % N]).Append("\r\n");
                s.Append(Row(b)).Append("  ← 꺼진 순간\r\n");
                string p = FilePath; var f = new FileInfo(p);
                if (f.Exists && f.Length > 1000000) f.Delete();
                File.AppendAllText(p, s.ToString(), Encoding.UTF8);
            }
            catch (System.Exception e) { Debug.Log("운전 기록을 쓰지 못함: " + e.Message); }
        }
    }
}
