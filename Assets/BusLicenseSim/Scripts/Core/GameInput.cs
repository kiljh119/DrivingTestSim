using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace BusSim
{
    /// <summary>게임에서 쓰는 키 목록. 구 Input Manager / 신 Input System 어느 쪽이든 동작하도록 감쌉니다.</summary>
    public enum K
    {
        W, A, S, D, Up, Down, Left, Right,
        LShift, LCtrl,
        D1, D2, D3, D4, D5, D6, D0,
        R, N, I, P, Q, E, H, B, X, C, M, V, T, G,
        Z, L, K, J,
        Enter, Backspace, Escape, F1, F11, Tab, Space
    }

    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        static Key Map(K k)
        {
            switch (k)
            {
                case K.W: return Key.W;
                case K.A: return Key.A;
                case K.S: return Key.S;
                case K.D: return Key.D;
                case K.Up: return Key.UpArrow;
                case K.Down: return Key.DownArrow;
                case K.Left: return Key.LeftArrow;
                case K.Right: return Key.RightArrow;
                case K.LShift: return Key.LeftShift;
                case K.LCtrl: return Key.LeftCtrl;
                case K.D1: return Key.Digit1;
                case K.D2: return Key.Digit2;
                case K.D3: return Key.Digit3;
                case K.D4: return Key.Digit4;
                case K.D5: return Key.Digit5;
                case K.D6: return Key.Digit6;
                case K.D0: return Key.Digit0;
                case K.R: return Key.R;
                case K.N: return Key.N;
                case K.I: return Key.I;
                case K.P: return Key.P;
                case K.Q: return Key.Q;
                case K.E: return Key.E;
                case K.H: return Key.H;
                case K.B: return Key.B;
                case K.X: return Key.X;
                case K.C: return Key.C;
                case K.M: return Key.M;
                case K.V: return Key.V;
                case K.T: return Key.T;
                case K.G: return Key.G;
                case K.Z: return Key.Z;
                case K.L: return Key.L;
                case K.K: return Key.K;
                case K.J: return Key.J;
                case K.Enter: return Key.Enter;
                case K.Backspace: return Key.Backspace;
                case K.Escape: return Key.Escape;
                case K.F1: return Key.F1;
                case K.F11: return Key.F11;
                case K.Tab: return Key.Tab;
                case K.Space: return Key.Space;
            }
            return Key.None;
        }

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
        static KeyCode Map(K k)
        {
            switch (k)
            {
                case K.W: return KeyCode.W;
                case K.A: return KeyCode.A;
                case K.S: return KeyCode.S;
                case K.D: return KeyCode.D;
                case K.Up: return KeyCode.UpArrow;
                case K.Down: return KeyCode.DownArrow;
                case K.Left: return KeyCode.LeftArrow;
                case K.Right: return KeyCode.RightArrow;
                case K.LShift: return KeyCode.LeftShift;
                case K.LCtrl: return KeyCode.LeftControl;
                case K.D1: return KeyCode.Alpha1;
                case K.D2: return KeyCode.Alpha2;
                case K.D3: return KeyCode.Alpha3;
                case K.D4: return KeyCode.Alpha4;
                case K.D5: return KeyCode.Alpha5;
                case K.D6: return KeyCode.Alpha6;
                case K.D0: return KeyCode.Alpha0;
                case K.R: return KeyCode.R;
                case K.N: return KeyCode.N;
                case K.I: return KeyCode.I;
                case K.P: return KeyCode.P;
                case K.Q: return KeyCode.Q;
                case K.E: return KeyCode.E;
                case K.H: return KeyCode.H;
                case K.B: return KeyCode.B;
                case K.X: return KeyCode.X;
                case K.C: return KeyCode.C;
                case K.M: return KeyCode.M;
                case K.V: return KeyCode.V;
                case K.T: return KeyCode.T;
                case K.G: return KeyCode.G;
                case K.Z: return KeyCode.Z;
                case K.L: return KeyCode.L;
                case K.K: return KeyCode.K;
                case K.J: return KeyCode.J;
                case K.Enter: return KeyCode.Return;
                case K.Backspace: return KeyCode.Backspace;
                case K.Escape: return KeyCode.Escape;
                case K.F1: return KeyCode.F1;
                case K.F11: return KeyCode.F11;
                case K.Tab: return KeyCode.Tab;
                case K.Space: return KeyCode.Space;
            }
            return KeyCode.None;
        }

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
