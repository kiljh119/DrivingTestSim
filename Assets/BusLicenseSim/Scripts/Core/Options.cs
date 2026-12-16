using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    /// <summary>조작 설정. 다음에 켤 때도 남는다(자동 시험 중에는 저장하지 않고 기본값만 쓴다).</summary>
    public static class Options
    {
        public static readonly string[] SteerNames = { "느리게", "보통", "빠르게" };
        static int mouse = -1, clutch = -1, steer = -1, traffic = -1, manners = -1;

        static int Get(ref int v, string key, int def) { if (v < 0) v = PhoneDash.TestMode ? def : PlayerPrefs.GetInt(key, def); return v; }
        static void Set(ref int v, string key, int x) { v = x; if (!PhoneDash.TestMode) { PlayerPrefs.SetInt(key, x); PlayerPrefs.Save(); } }

        /// <summary>마우스를 좌우로 움직여 핸들을 돌린다. 마우스를 멈추면 핸들도 그 자리에 잡혀 있다.</summary>
        public static bool MouseSteer { get { return Get(ref mouse, "mouseSteer", 0) == 1; } set { Set(ref mouse, "mouseSteer", value ? 1 : 0); } }
        /// <summary>수동 차의 클러치를 대신 밟아 주는 연습용 도움.</summary>
        public static bool AutoClutch { get { return Get(ref clutch, "autoClutch", 0) == 1; } set { Set(ref clutch, "autoClutch", value ? 1 : 0); } }
        public static int Steer { get { return Mathf.Clamp(Get(ref steer, "steerSpeed", 1), 0, 2); } set { Set(ref steer, "steerSpeed", value); } }
        /// <summary>도로주행 코스의 차 수: 0 없음 … 3 많이.</summary>
        public static int Traffic { get { return Mathf.Clamp(Get(ref traffic, "traffic", PhoneDash.TestMode ? 0 : 2), 0, 3); } set { Set(ref traffic, "traffic", value); } }
        /// <summary>다른 차들이 내 깜빡이에 비켜 주는 정도: 0 잘 비켜 줌, 1 보통, 2 잘 안 비켜 줌.</summary>
        public static int Manners { get { return Mathf.Clamp(Get(ref manners, "manners", 1), 0, 2); } set { Set(ref manners, "manners", value); } }
        public static float SteerScale { get { return Steer == 0 ? 0.65f : Steer == 1 ? 1f : 1.45f; } }

        // ── 바꿀 수 있는 키 ──
        public struct Act { public K Key; public string Name; public Act(K k, string n) { Key = k; Name = n; } }
        public static readonly Act[] Acts =
        {
            new Act(K.W, "가속"), new Act(K.S, "브레이크"), new Act(K.A, "핸들 왼쪽"), new Act(K.D, "핸들 오른쪽"), new Act(K.LShift, "클러치"), new Act(K.LCtrl, "클러치 고정"),
            new Act(K.F, "기어 한 단 위로"), new Act(K.Z, "기어 한 단 아래로 / P"), new Act(K.R, "후진 기어"), new Act(K.N, "중립"),
            new Act(K.I, "시동"), new Act(K.P, "주차브레이크"), new Act(K.B, "안전벨트"), new Act(K.Q, "왼쪽 깜빡이"), new Act(K.E, "오른쪽 깜빡이"), new Act(K.H, "비상등"),
            new Act(K.L, "전조등"), new Act(K.K, "상향등"), new Act(K.J, "와이퍼"), new Act(K.X, "배기브레이크"),
            new Act(K.Comma, "왼쪽 보기"), new Act(K.Period, "오른쪽 보기"), new Act(K.C, "시점 바꾸기"), new Act(K.T, "마우스 핸들"), new Act(K.G, "길 안내"), new Act(K.V, "거울 화면"), new Act(K.M, "위에서 보기")
        };

        /// <summary>안내 문장 속 "(I)" 같은 기본 키 표시를 지금 쓰는 키로 바꾼다.</summary>
        public static string Keys(string s)
        {
            if (!GameInput.Changed) return s;
            var sb = new System.Text.StringBuilder(s);
            foreach (var a in Acts)
            {
                string d = GameInput.DefaultName(a.Key), n = GameInput.Name(a.Key);
                if (d != n) sb.Replace("(" + d + ")", "(\u0001" + n + ")"); // 이미 바꾼 자리는 다시 바꾸지 않는다
            }
            return sb.Replace("\u0001", "").ToString();
        }
    }
}
