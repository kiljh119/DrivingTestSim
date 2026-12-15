using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BusSim
{
    /// <summary>패드 버튼. South = A, East = B, West = X, North = Y (PS 패드는 같은 위치의 버튼).</summary>
    [Flags]
    public enum Pad
    {
        None = 0, Up = 1, Down = 2, Left = 4, Right = 8, Start = 16, Back = 32, L3 = 64, R3 = 128,
        LB = 256, RB = 512, South = 4096, East = 8192, West = 16384, North = 32768
    }

    public struct PadState
    {
        public float LX, LY, RX, RY; // -1..1 (위·오른쪽이 +)
        public float LT, RT;         // 0..1
        public Pad Buttons;
    }

    /// <summary>
    /// 콘솔 패드 입력(Windows). Xbox 방식(8BitDo 포함)은 XInput, 그 밖의 패드는 유니티 기본 입력으로 읽는다.
    /// 실행 중에 꽂거나 빼도 된다. (winmm 조이스틱 API는 연결이 끊길 때 불안정할 수 있어 쓰지 않는다.)
    /// 기본 입력에 쓰는 축(BusPad1~8)은 BuildTool 이 InputManager 에 등록한다.
    /// </summary>
    public static class GamePad
    {
        public static bool Connected { get; private set; }
        public static bool Sony { get; private set; }
        public static string Name { get; private set; }
        /// <summary>연결되거나 빠진 순간 한 번 호출된다.</summary>
        public static event Action<bool> OnConnection;
        /// <summary>화면 안내를 패드용으로 보여줄지. 연결되면 바로 켜지고, 키보드로 운전하면 꺼졌다가 패드를 만지면 다시 켜진다.</summary>
        public static bool Active { get; private set; }
        /// <summary>자동 점검용 가상 입력. null 이면 실제 패드를 읽는다.</summary>
        public static PadState? Simulated;

        public static PadState S;
        static Pad prev;
        static float nextScan;
        static int xi = -1;

        public static bool Held(Pad b) { return (S.Buttons & b) != 0; }
        public static bool Pressed(Pad b) { return (S.Buttons & b) != 0 && (prev & b) == 0; }

        // 화면에 쓰는 버튼 이름: 기종과 관계없이 X Y A B 로 통일
        public static string South { get { return "A"; } }
        public static string East { get { return "B"; } }
        public static string West { get { return "X"; } }
        public static string North { get { return "Y"; } }
        public static string LB { get { return "LB"; } }
        public static string RB { get { return "RB"; } }
        public static string LT { get { return "LT"; } }
        public static string RT { get { return "RT"; } }
        public static string Start { get { return "메뉴(≡)"; } }

        public static void Poll()
        {
            prev = S.Buttons;
            PadState n = default(PadState);
            bool ok;
            if (Simulated.HasValue) { n = Simulated.Value; ok = true; Name = "가상 패드"; }
            else ok = Application.isFocused ? Read(out n) : Connected; // 다른 창을 쓰는 동안에는 입력을 무시
            bool changed = ok != Connected;
            Connected = ok;
            S = ok ? n : default(PadState);
            if (changed) { Active = ok; if (OnConnection != null) OnConnection(ok); }
            if (!ok) { Active = false; return; }
            if (S.Buttons != 0 || Mathf.Abs(S.LX) + Mathf.Abs(S.LY) + Mathf.Abs(S.RX) + Mathf.Abs(S.RY) + S.LT + S.RT > 0.3f) Active = true;
            else if (Input_AnyKey()) Active = false;
        }

        static bool Input_AnyKey()
        {
            return GameInput.Held(K.W) || GameInput.Held(K.A) || GameInput.Held(K.S) || GameInput.Held(K.D) || GameInput.Held(K.LShift)
                || GameInput.Held(K.Up) || GameInput.Held(K.Down) || GameInput.Held(K.Left) || GameInput.Held(K.Right);
        }

        /// <summary>스틱 중앙의 흔들림을 무시하고 0..1 로 다시 펼친다.</summary>
        static float Dead(float v, float dz)
        {
            float a = Mathf.Abs(v);
            return a <= dz ? 0f : Mathf.Sign(v) * Mathf.Clamp01((a - dz) / (0.97f - dz));
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState(uint index, out XState s);

        [StructLayout(LayoutKind.Sequential)]
        struct XVib { public ushort Low, High; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")] static extern uint XInputSetState(uint index, ref XVib v);

        /// <summary>마지막으로 보낸 진동 신호와 횟수(점검용).</summary>
        public static float LastLow, LastHigh; public static int Sent;

        /// <summary>진동 세기 0..1. 가상 패드로 점검하는 동안에는 실제 패드를 울리지 않는다.</summary>
        public static void Rumble(float low, float high)
        {
            Sent++; LastLow = low; LastHigh = high;
            if (xi < 0 || noXInput || Simulated.HasValue || PhoneDash.TestMode) return; // 자동 시험은 사용자의 실제 패드를 울리지 않는다
            var v = new XVib { Low = (ushort)(Mathf.Clamp01(low) * 65535f), High = (ushort)(Mathf.Clamp01(high) * 65535f) };
            try { XInputSetState((uint)xi, ref v); } catch (Exception) { }
        }
        /// <summary>진동을 낼 수 있는 패드인지(XInput 방식).</summary>
        public static bool CanRumble { get { return Simulated.HasValue || xi >= 0; } }

        static bool noXInput, noAxes, swapTriggers;
        static string other = ""; // XInput 이 아닌 패드의 이름

        static bool XGet(int i, out XState s)
        {
            s = default(XState);
            if (noXInput) return false;
            try { return XInputGetState((uint)i, out s) == 0; }
            catch (Exception) { noXInput = true; return false; }
        }

        static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

        static void Scan()
        {
            XState x;
            for (int i = 0; i < 4; i++) if (XGet(i, out x)) { xi = i; other = ""; Sony = false; Name = "패드"; return; }
            other = "";
#if ENABLE_LEGACY_INPUT_MANAGER
            if (noAxes) return;
            foreach (var n in Input.GetJoystickNames())
            {
                // 이름이 "Controller (…)" 이거나 Xbox 이면 XInput 패드이므로 위에서 잡힐 때까지 기다린다
                if (string.IsNullOrEmpty(n) || n.StartsWith("Controller (") || Has(n, "xbox")) continue;
                if (!Has(n, "controller") && !Has(n, "gamepad") && !Has(n, "8bitdo") && !Has(n, "dualsense")) continue;
                other = n;
                bool pro = Has(n, "pro controller"), bit = Has(n, "8bitdo");
                Sony = !pro && !bit && (Has(n, "wireless controller") || Has(n, "dualsense"));
                Name = Sony ? "플레이스테이션 패드" : (pro ? "스위치 프로 패드" : (bit ? "8BitDo 패드" : "일반 패드"));
                return;
            }
#endif
        }

        static bool Read(out PadState s)
        {
            s = default(PadState);
            bool due = Time.unscaledTime >= nextScan;
            if (xi < 0 && due) { nextScan = Time.unscaledTime + 2f; Scan(); } // XInput 패드가 없을 때만 2초에 한 번 찾는다
            if (xi >= 0)
            {
                XState x;
                if (!XGet(xi, out x)) { xi = -1; nextScan = Time.unscaledTime + 1f; return false; }
                s.LX = Dead(x.LX / 32767f, 0.12f); s.LY = Dead(x.LY / 32767f, 0.2f); s.RX = Dead(x.RX / 32767f, 0.2f); s.RY = Dead(x.RY / 32767f, 0.14f);
                s.LT = Mathf.Clamp01((x.LT - 12f) / 238f); s.RT = Mathf.Clamp01((x.RT - 12f) / 238f);
                s.Buttons = (Pad)x.Buttons;
                return true;
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            if (other.Length > 0)
            {
                try { ReadOther(ref s); return true; }
                catch (ArgumentException) { noAxes = true; other = ""; Debug.LogWarning("패드 축이 등록되지 않았습니다. 메뉴 Bus License > Build 를 한 번 실행하세요."); }
            }
#endif
            return false;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        static bool B(int k) { return Input.GetKey(KeyCode.JoystickButton0 + k); }

        static void ReadOther(ref PadState s)
        {
            bool pro = Has(other, "pro controller"), bit = Has(other, "8bitdo");
            s.LX = Dead(Input.GetAxisRaw("BusPad1"), 0.12f); s.LY = Dead(-Input.GetAxisRaw("BusPad2"), 0.2f);
            s.RX = Dead(Input.GetAxisRaw(pro ? "BusPad4" : "BusPad3"), 0.2f); s.RY = Dead(-Input.GetAxisRaw(pro ? "BusPad5" : "BusPad6"), 0.14f);
            if (Sony)
            {
                float u = Input.GetAxisRaw("BusPad4"), v = Input.GetAxisRaw("BusPad5");
                // 한 번도 움직이지 않은 축은 0(절반 당김)으로 읽히므로 안 당긴 것으로 본다
                if (u == 0f && !B(6)) u = -1f;
                if (v == 0f && !B(7)) v = -1f;
                // L2·R2 축 순서가 다를 수 있어, 함께 들어오는 버튼 신호로 어느 축인지 확인한다
                if (B(6) != B(7) && Mathf.Abs(u - v) > 0.2f) swapTriggers = B(6) ? v > u : u > v;
                if (swapTriggers) { float w = u; u = v; v = w; }
                s.LT = Mathf.Clamp01(((u + 1f) * 0.5f - 0.04f) / 0.94f); s.RT = Mathf.Clamp01(((v + 1f) * 0.5f - 0.04f) / 0.94f);
            }
            else { s.LT = B(bit ? 8 : 6) ? 1f : 0f; s.RT = B(bit ? 9 : 7) ? 1f : 0f; } // 트리거가 눌림만 감지되는 패드
            // 버튼 번호 순서: A B X Y LB RB Back Start L3 R3 (닌텐도·8BitDo 는 인쇄된 글자를 따른다)
            int[] m = pro ? new[] { 1, 0, 3, 2, 4, 5, 8, 9, 10, 11 } : (bit ? new[] { 0, 1, 3, 4, 6, 7, 10, 11, 13, 14 } : new[] { 1, 2, 0, 3, 4, 5, 8, 9, 10, 11 });
            for (int i = 0; i < m.Length; i++) if (B(m[i])) s.Buttons |= Order[i];
            float hx = Input.GetAxisRaw("BusPad7"), hy = Input.GetAxisRaw("BusPad8");
            if (hx > 0.5f) s.Buttons |= Pad.Right; if (hx < -0.5f) s.Buttons |= Pad.Left;
            if (hy > 0.5f) s.Buttons |= Pad.Up; if (hy < -0.5f) s.Buttons |= Pad.Down;
        }
        static readonly Pad[] Order = { Pad.South, Pad.East, Pad.West, Pad.North, Pad.LB, Pad.RB, Pad.Back, Pad.Start, Pad.L3, Pad.R3 };
#endif
#else
        static bool Read(out PadState s) { s = default(PadState); return false; }
        public static void Rumble(float low, float high) { }
        public static bool CanRumble { get { return false; } }
#endif
    }
}
