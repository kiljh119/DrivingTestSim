using UnityEngine;

namespace BusSim
{
    /// <summary>짧은 주소용 QR 코드(버전 3, 오류 정정 M, 최대 42바이트).</summary>
    public static class QrCode
    {
        const int N = 29, DataLen = 44, EcLen = 26;

        static int Mul(int a, int b)
        {
            int r = 0;
            for (int i = 7; i >= 0; i--) { r = (r << 1) ^ ((r >> 7) * 0x11D); r ^= ((b >> i) & 1) * a; }
            return r;
        }

        /// <summary>[행, 열] 이 true 면 검은 칸. 너무 길면 null.</summary>
        public static bool[,] Encode(string text)
        {
            var src = System.Text.Encoding.ASCII.GetBytes(text);
            if (src.Length > 42) return null;
            var bits = new System.Collections.Generic.List<bool>();
            System.Action<int, int> put = (v, n) => { for (int i = n - 1; i >= 0; i--) bits.Add(((v >> i) & 1) != 0); };
            put(4, 4); put(src.Length, 8); foreach (var b in src) put(b, 8);
            put(0, Mathf.Min(4, DataLen * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false);
            for (int pad = 0xEC; bits.Count < DataLen * 8; pad ^= 0xEC ^ 0x11) put(pad, 8);

            var cw = new int[DataLen + EcLen];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) cw[i >> 3] |= 1 << (7 - (i & 7));
            // 리드-솔로몬 오류 정정
            var gen = new int[EcLen]; gen[EcLen - 1] = 1; int root = 1;
            for (int i = 0; i < EcLen; i++)
            {
                for (int j = 0; j < EcLen; j++) { gen[j] = Mul(gen[j], root); if (j + 1 < EcLen) gen[j] ^= gen[j + 1]; }
                root = Mul(root, 2);
            }
            var rem = new int[EcLen];
            for (int k = 0; k < DataLen; k++)
            {
                int f = cw[k] ^ rem[0];
                System.Array.Copy(rem, 1, rem, 0, EcLen - 1); rem[EcLen - 1] = 0;
                for (int j = 0; j < EcLen; j++) rem[j] ^= Mul(gen[j], f);
            }
            System.Array.Copy(rem, 0, cw, DataLen, EcLen);

            var m = new bool[N, N]; var fix = new bool[N, N];
            System.Action<int, int, bool> set = (x, y, on) => { m[y, x] = on; fix[y, x] = true; };
            for (int i = 0; i < N; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
            foreach (var c in new[] { new Vector2Int(3, 3), new Vector2Int(N - 4, 3), new Vector2Int(3, N - 4) })
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
                {
                    int x = c.x + dx, y = c.y + dy, d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    if (x >= 0 && y >= 0 && x < N && y < N) set(x, y, d != 2 && d != 4);
                }
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) set(22 + dx, 22 + dy, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != 1);
            const int fmt = 0x5412; // 오류 정정 M, 마스크 0
            System.Func<int, bool> bit = i => ((fmt >> i) & 1) != 0;
            for (int i = 0; i < 6; i++) set(8, i, bit(i));
            set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8));
            for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i));
            for (int i = 0; i < 8; i++) set(N - 1 - i, 8, bit(i));
            for (int i = 8; i < 15; i++) set(8, N - 15 + i, bit(i));
            set(8, N - 8, true);

            int p = 0;
            for (int right = N - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int v = 0; v < N; v++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j, y = ((right + 1) & 2) == 0 ? N - 1 - v : v;
                        if (fix[y, x]) continue;
                        bool on = p < cw.Length * 8 && ((cw[p >> 3] >> (7 - (p & 7))) & 1) != 0; p++;
                        m[y, x] = on ^ ((x + y) % 2 == 0);
                    }
            }
            return m;
        }

        public static Texture2D Texture(string text)
        {
            var m = Encode(text); if (m == null) return null;
            const int q = 4; int n = N + q * 2;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                bool on = x >= q && y >= q && x < q + N && y < q + N && m[y - q, x - q];
                t.SetPixel(x, n - 1 - y, on ? Color.black : Color.white);
            }
            t.Apply(); return t;
        }
    }
}
