using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using PKey = UnityEngine.InputSystem.Key;
#else
using PKey = UnityEngine.KeyCode;
#endif

namespace BusSim
{
    /// <summary>게임에서 쓰는 키 목록(이름 = 기본 키). 구 Input Manager / 신 Input System 어느 쪽이든 동작하도록 감쌉니다.</summary>
    public enum K
    {
        W, A, S, D, Up, Down, Left, Right,
        LShift, LCtrl,
        D1, D2, D3, D4, D5, D6, D0,
        R, N, I, P, Q, E, H, B, X, C, M, V, T, G,
        Z, L, K, J, F, Comma, Period,
        Enter, Backspace, Escape, F1, F11, Tab, Space
    }

    public static class GameInput
    {
        // ── 키 바꾸기 ──
        static Dictionary<K, PKey> custom;
        static Dictionary<K, PKey> Custom
        {
            get
            {
                if (custom != null) return custom;
                custom = new Dictionary<K, PKey>();
                if (!PhoneDash.TestMode)
                    foreach (var part in PlayerPrefs.GetString("keys", "").Split(';'))
                    {
                        var kv = part.Split('='); K k; PKey p;
                        if (kv.Length == 2 && System.Enum.TryParse(kv[0], out k) && System.Enum.TryParse(kv[1], out p)) custom[k] = p;
                    }
                return custom;
            }
        }
        static void Save()
        {
            if (PhoneDash.TestMode) return;
            var l = new List<string>(); foreach (var kv in Custom) l.Add(kv.Key + "=" + kv.Value);
            PlayerPrefs.SetString("keys", string.Join(";", l.ToArray())); PlayerPrefs.Save();
        }

        public static bool Changed { get { return Custom.Count > 0; } }
        /// <summary>k 의 기본 키를 다른 동작이 쓰고 있는가.</summary>
        public static bool Taken(K k) { foreach (var kv in Custom) if (kv.Value == Default(k)) return true; return false; }
        public static void ResetKeys() { Custom.Clear(); Save(); }
        static PKey Map(K k) { PKey p; return Custom.TryGetValue(k, out p) ? p : Default(k); }
        static void Put(K k, PKey p) { if (p == Default(k)) Custom.Remove(k); else Custom[k] = p; }

        /// <summary>이번 프레임에 눌린 키를 동작 k 에 준다. 다른 동작이 쓰던 키면 서로 맞바꾼다. 게임 진행용 키는 줄 수 없다.</summary>
        public static bool Capture(K k)
        {
            foreach (PKey p in System.Enum.GetValues(typeof(PKey)))
            {
                if (!Pressed(p)) continue;
                foreach (K f in new[] { K.Escape, K.Enter, K.Backspace, K.F1, K.F11, K.D0, K.D1, K.D2, K.D3, K.D4, K.D5, K.D6, K.Up, K.Down, K.Left, K.Right }) if (p == Default(f)) return false;
                PKey old = Map(k);
                foreach (var a in Options.Acts) if (a.Key != k && Map(a.Key) == p) { Put(a.Key, old); break; }
                Put(k, p); Save(); return true;
            }
            return false;
        }

        public static string Name(K k) { return Pretty(Map(k)); }
        public static string DefaultName(K k) { return Pretty(Default(k)); }
        static string Pretty(PKey p)
        {
            string s = p.ToString();
            switch (s)
            {
                case "LeftShift": return "Shift"; case "RightShift": return "오른쪽 Shift"; case "LeftControl": case "LeftCtrl": return "Ctrl"; case "RightControl": case "RightCtrl": return "오른쪽 Ctrl";
                case "LeftAlt": return "Alt"; case "RightAlt": return "한/영"; case "Comma": return ","; case "Period": return "."; case "Slash": return "/"; case "Semicolon": return ";"; case "Quote": return "'"; case "Minus": return "-"; case "Equals": return "=";
                case "LeftBracket": return "["; case "RightBracket": return "]"; case "Backslash": return "\\"; case "BackQuote": case "Backquote": return "`"; case "Space": return "Space"; case "CapsLock": return "Caps";
                case "UpArrow": return "↑"; case "DownArrow": return "↓"; case "LeftArrow": return "←"; case "RightArrow": return "→";
                case "PageUp": return "PgUp"; case "PageDown": return "PgDn"; case "Insert": return "Ins"; case "Delete": return "Del";
            }
            if (s.StartsWith("Alpha")) return s.Substring(5); if (s.StartsWith("Digit")) return s.Substring(5);
            return s.Replace("Keypad", "숫자판 ").Replace("Numpad", "숫자판 ").Replace("Mouse", "마우스 ");
        }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static PKey Default(K k)
        {
            switch (k)
            {
                case K.Up: return Key.UpArrow; case K.Down: return Key.DownArrow; case K.Left: return Key.LeftArrow; case K.Right: return Key.RightArrow;
                case K.LShift: return Key.LeftShift; case K.LCtrl: return Key.LeftCtrl;
                case K.D0: return Key.Digit0; case K.D1: return Key.Digit1; case K.D2: return Key.Digit2; case K.D3: return Key.Digit3; case K.D4: return Key.Digit4; case K.D5: return Key.Digit5; case K.D6: return Key.Digit6;
            }
            return (Key)System.Enum.Parse(typeof(Key), k.ToString());
        }

        static bool Pressed(PKey p) { var kb = Keyboard.current; return p != Key.None && kb != null && kb[p].wasPressedThisFrame; }

        public static bool Held(K k)
        {
            var kb = Keyboard.current;
            return kb != null && kb[Map(k)].isPressed;
        }

        public static bool Down(K k)
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (k == K.Enter && kb[Key.NumpadEnter].wasPressedThisFrame) return true;
            return kb[Map(k)].wasPressedThisFrame;
        }

        public static Vector2 MouseDelta()
        {
            var m = Mouse.current;
            return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
        }

        public static bool RightMouse()
        {
            var m = Mouse.current;
            return m != null && m.rightButton.isPressed;
        }

        public static float Scroll()
        {
            var m = Mouse.current;
            return m == null ? 0f : m.scroll.ReadValue().y / 120f;
        }
#else
        static PKey Default(K k)
        {
            switch (k)
            {
                case K.W: return KeyCode.W; case K.A: return KeyCode.A; case K.S: return KeyCode.S; case K.D: return KeyCode.D;
                case K.Up: return KeyCode.UpArrow; case K.Down: return KeyCode.DownArrow; case K.Left: return KeyCode.LeftArrow; case K.Right: return KeyCode.RightArrow;
                case K.LShift: return KeyCode.LeftShift; case K.LCtrl: return KeyCode.LeftControl;
                case K.D0: return KeyCode.Alpha0; case K.D1: return KeyCode.Alpha1; case K.D2: return KeyCode.Alpha2; case K.D3: return KeyCode.Alpha3; case K.D4: return KeyCode.Alpha4; case K.D5: return KeyCode.Alpha5; case K.D6: return KeyCode.Alpha6;
                case K.R: return KeyCode.R; case K.N: return KeyCode.N; case K.I: return KeyCode.I; case K.P: return KeyCode.P; case K.Q: return KeyCode.Q; case K.E: return KeyCode.E; case K.H: return KeyCode.H; case K.B: return KeyCode.B;
                case K.X: return KeyCode.X; case K.C: return KeyCode.C; case K.M: return KeyCode.M; case K.V: return KeyCode.V; case K.T: return KeyCode.T; case K.G: return KeyCode.G; case K.Z: return KeyCode.Z;
                case K.L: return KeyCode.L; case K.K: return KeyCode.K; case K.J: return KeyCode.J; case K.F: return KeyCode.F; case K.Comma: return KeyCode.Comma; case K.Period: return KeyCode.Period;
                case K.Enter: return KeyCode.Return; case K.Backspace: return KeyCode.Backspace; case K.Escape: return KeyCode.Escape;
                case K.F1: return KeyCode.F1; case K.F11: return KeyCode.F11; case K.Tab: return KeyCode.Tab; case K.Space: return KeyCode.Space;
            }
            return KeyCode.None;
        }

        // 마우스 왼쪽·오른쪽 단추와 패드 단추는 키로 쓰지 않는다
        static bool Pressed(PKey p) { return p != KeyCode.None && p < KeyCode.JoystickButton0 && p != KeyCode.Mouse0 && p != KeyCode.Mouse1 && Input.GetKeyDown(p); }

        public static bool Held(K k) { return Input.GetKey(Map(k)); }

        public static bool Down(K k)
        {
            if (k == K.Enter && Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
            return Input.GetKeyDown(Map(k));
        }

        public static Vector2 MouseDelta()
        {
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        }

        public static bool RightMouse() { return Input.GetMouseButton(1); }

        public static float Scroll() { return Input.mouseScrollDelta.y; }
#endif
    }
}
