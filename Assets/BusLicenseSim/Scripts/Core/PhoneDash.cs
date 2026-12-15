using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;

namespace BusSim
{
    /// <summary>
    /// 폰·아이패드 대시보드. 게임이 작은 웹 서버를 열어 같은 와이파이의 기기 브라우저에 계기판·핸들·페달·스위치를 띄운다(앱 설치 없음).
    /// 화면은 Resources/Dash/dash.html, 실시간 값은 WebSocket 으로 주고받는다. 사용자가 켤 때만 열리고, 접속 코드가 맞아야 조작할 수 있다.
    /// 네트워크 스레드는 값만 담아 두고, 게임 상태는 Poll/Publish(메인 스레드)에서만 만진다.
    /// </summary>
    public static class PhoneDash
    {
        class Client
        {
            public TcpClient Tcp; public NetworkStream Net;
            public float Gas = -1f, Brake = -1f, Clutch = -1f, Steer; public bool Steering; public long SteerAt, Seen;
            public string Out; public readonly AutoResetEvent Wake = new AutoResetEvent(false);
            public volatile bool Dead;
            public void Kill() { Dead = true; try { Tcp.Close(); } catch (Exception) { } Wake.Set(); }
        }

        const int MaxClients = 6, MaxConnections = 24, StaleMs = 1500;
        const string KeyChars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        /// <summary>자동 시험(-simtest): 이 컴퓨터 안에서만 접속되고 설정을 저장하지 않는다.</summary>
        public static readonly bool TestMode = Array.IndexOf(Environment.GetCommandLineArgs(), "-simtest") >= 0;

        public static bool Running { get { return listener != null; } }
        public static string Key { get; private set; }
        public static string Url { get; private set; }
        public static string Error { get; private set; }
        public static readonly List<string> OtherUrls = new List<string>();
        public static int Devices { get { lock (gate) return clients.Count; } }

        // 이번 프레임의 입력. 페달은 손을 대지 않았으면 -1
        public static float Gas = -1f, Brake = -1f, Clutch = -1f, SteerDeg;
        public static bool Steering;

        static readonly object gate = new object();
        static readonly List<Client> clients = new List<Client>();
        static readonly Queue<string> queue = new Queue<string>();
        static readonly List<string> now = new List<string>();
        static TcpListener listener;
        static int connections;
        static byte[] page;
        static int badKeys; static long lockedUntil;
        static float nextSend;

        static long Ms { get { return DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond; } }

        // ───────────── 켜고 끄기 ─────────────
        public static void AutoStart() { if (!TestMode && PlayerPrefs.GetInt("phone", 0) == 1) Start(); }

        public static void Start()
        {
            if (Running) return;
            Error = null;
            var html = Resources.Load<TextAsset>("Dash/dash");
            page = html != null ? html.bytes : Encoding.UTF8.GetBytes("dash.html missing");
            if (string.IsNullOrEmpty(Key)) Key = TestMode ? "" : PlayerPrefs.GetString("phoneKey", "");
            if (Key.Length != 6) Key = NewKey();
            for (int port = 8765; port < 8770 && listener == null; port++)
            {
                try
                {
                    var l = new TcpListener(TestMode ? IPAddress.Loopback : IPAddress.Any, port);
                    l.ExclusiveAddressUse = true;
                    l.Start();
                    listener = l;
                    Error = null;
                    MakeUrls(port);
                }
                catch (SocketException e) { Error = e.Message; }
            }
            if (listener == null) return;
            Save(1);
            var mine = listener;
            Spawn(() => AcceptLoop(mine));
        }

        public static void Stop(bool remember = true)
        {
            var l = listener; listener = null;
            if (l != null) { try { l.Stop(); } catch (Exception) { } }
            DropAll();
            if (remember) Save(0);
        }

        /// <summary>접속 코드를 새로 만들고 연결된 기기를 모두 끊는다.</summary>
        public static void ChangeKey()
        {
            lock (gate) Key = NewKey();
            DropAll();
            if (Running) { MakeUrls(((IPEndPoint)listener.LocalEndpoint).Port); Save(1); }
        }

        static void DropAll()
        {
            lock (gate) { foreach (var c in clients) c.Kill(); clients.Clear(); queue.Clear(); }
            now.Clear(); Gas = Brake = Clutch = -1f; Steering = false;
        }

        static void Save(int on)
        {
            if (TestMode) return;
            PlayerPrefs.SetInt("phone", on); PlayerPrefs.SetString("phoneKey", Key ?? ""); PlayerPrefs.Save();
        }

        static string NewKey()
        {
            var b = new byte[6]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            var s = ""; foreach (var x in b) s += KeyChars[x % KeyChars.Length];
            return s;
        }

        static void MakeUrls(int port)
        {
            OtherUrls.Clear(); Url = null;
            var ips = new List<string>();
            if (TestMode) ips.Add("127.0.0.1");
            else
            {
                try
                {
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        bool gw = false;
                        foreach (var g in n.GetIPProperties().GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) gw = true;
                        if (!gw) continue; // 공유기와 연결되지 않은 가상 어댑터는 뺀다
                        foreach (var a in n.GetIPProperties().UnicastAddresses)
                        {
                            if (a.Address.AddressFamily != AddressFamily.InterNetwork || !IsPrivate(a.Address)) continue;
                            string ip = a.Address.ToString();
                            if (ip.StartsWith("192.168.")) ips.Insert(0, ip); else ips.Add(ip);
                        }
                    }
                }
                catch (Exception) { }
                if (ips.Count == 0) // 어댑터 정보를 못 읽으면 바깥으로 나가는 길의 주소를 쓴다(실제로 보내는 것은 없음)
                {
                    try { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) { s.Connect("192.0.2.1", 9); ips.Add(((IPEndPoint)s.LocalEndPoint).Address.ToString()); } }
                    catch (Exception) { }
                }
            }
            foreach (var ip in ips)
            {
                if (Url == null) Url = "http://" + ip + ":" + port + "/?k=" + Key;
                else OtherUrls.Add("http://" + ip + ":" + port);
            }
        }

        static bool IsPrivate(IPAddress a)
        {
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
            if (IPAddress.IsLoopback(a)) return true;
            var b = a.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168));
        }

        // ───────────── 메인 스레드 ─────────────
        /// <summary>매 프레임 처음에 한 번: 기기에서 온 값을 이번 프레임 입력으로 옮긴다.</summary>
        public static void Poll()
        {
            now.Clear(); Gas = Brake = Clutch = -1f; Steering = false;
            if (!Running) return;
            lock (gate)
            {
                while (queue.Count > 0) now.Add(queue.Dequeue());
                long t = Ms, latest = 0;
                for (int i = clients.Count - 1; i >= 0; i--)
                {
                    var c = clients[i];
                    if (c.Dead) { clients.RemoveAt(i); continue; }
                    if (t - c.Seen > StaleMs) continue; // 신호가 끊긴 기기의 페달은 뗀 것으로 본다
                    Gas = Mathf.Max(Gas, c.Gas); Brake = Mathf.Max(Brake, c.Brake); Clutch = Mathf.Max(Clutch, c.Clutch);
                    if (c.Steering && c.SteerAt >= latest) { latest = c.SteerAt; Steering = true; SteerDeg = c.Steer; }
                }
            }
        }

        /// <summary>이번 프레임에 이 단추가 눌렸는지(한 번만 true).</summary>
        public static bool Take(string cmd) { return now.Count > 0 && now.Remove(cmd); }

        /// <summary>"task:3" 처럼 번호가 붙은 단추.</summary>
        public static bool Take(string prefix, out int n)
        {
            n = 0;
            for (int i = 0; i < now.Count; i++)
                if (now[i].StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(now[i].Substring(prefix.Length), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n)) { now.RemoveAt(i); return true; }
            return false;
        }

        /// <summary>초당 20번 계기판 값을 보낸다.</summary>
        public static void Publish(SimRoot r)
        {
            if (!Running || Time.unscaledTime < nextSend || Devices == 0) return;
            nextSend = Time.unscaledTime + 0.05f;
            string s = State(r);
            lock (gate) foreach (var c in clients) { c.Out = s; c.Wake.Set(); }
        }

        static readonly StringBuilder sb = new StringBuilder(2048);
        static void Num(string k, float v, string fmt = "0.##") { sb.Append('"').Append(k).Append("\":").Append(v.ToString(fmt, CultureInfo.InvariantCulture)).Append(','); }
        static void Flag(string k, bool v) { sb.Append('"').Append(k).Append("\":").Append(v ? '1' : '0').Append(','); }
        static void Text(string k, string v) { sb.Append('"').Append(k).Append("\":"); Str(v); sb.Append(','); }
        static void Str(string v)
        {
            sb.Append('"');
            foreach (char c in v ?? "")
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c >= ' ') sb.Append(c);
            sb.Append('"');
        }

        static string State(SimRoot r)
        {
            var b = r.Bus; var s = b.Spec; var x = r.Exam;
            bool menu = r.St == SimRoot.State.Menu;
            sb.Length = 0; sb.Append('{');
            Text("st", menu ? "menu" : r.St == SimRoot.State.Paused ? "pause" : r.St == SimRoot.State.Result ? "result" : "drive");
            Num("lic", (int)r.License); Text("name", LicenseSpec.TabName(r.License)); Flag("exam", r.ExamMode); Flag("wait", r.AwaitOrder && !menu);
            Num("v", b.SpeedKmh, "0.0"); Num("rpm", b.Rpm, "0"); Num("rmax", Mathf.Max(2800f, s.MaxRpm), "0"); Num("red", s.HasAirBrake ? 2300f : 3800f, "0");
            Text("gear", b.GearName); Num("g", b.Gear); Num("slot", b.AutoSlot); Flag("auto", s.AutoTransmission); Num("mg", s.MaxGear);
            Flag("hasair", s.HasAirBrake); Num("air", b.AirBar, "0.0"); Flag("low", b.LowAir); Flag("hasexh", s.HasExhaustBrake); Flag("exh", b.ExhaustBrake);
            Flag("L", b.LeftSignal); Flag("R", b.RightSignal); Flag("H", b.Hazard); Flag("bl", b.BlinkOn);
            Flag("eng", b.EngineOn); Flag("belt", b.Belt); Flag("park", b.ParkingBrake); Flag("head", b.Headlight); Flag("high", b.HighBeam); Flag("wip", b.Wiper);
            Num("steer", b.SteerWheelDeg, "0.#"); Num("lock", s.SteeringLock, "0");
            Num("cl", b.ClutchPedal); Num("br", b.BrakePedal); Num("th", b.Throttle); Num("b0", BusController.BiteLow); Num("b1", BusController.BiteHigh);
            Num("vl", Haptics.PhoneLow); Num("vh", Haptics.PhoneHigh);
            Num("score", x.Score); Num("time", x.TimeUsed, "0"); Num("lim", x.TimeLimit, "0");
            if (menu)
            {
                sb.Append("\"lics\":["); for (int i = 0; i < 5; i++) { if (i > 0) sb.Append(','); Str(LicenseSpec.TabName((LicenseKind)i)); }
                sb.Append("],\"tasks\":[");
                foreach (var t in r.Course.Tasks) { Str(t.Name); sb.Append(','); }
                Str(r.Course.Emergency.Name); sb.Append("],");
            }
            else
            {
                var em = r.Course.Emergency; var cur = x.Current;
                if (em.Active && (em.Busy || cur == null)) cur = em;
                Text("task", r.AwaitOrder ? "시험 준비" : cur != null ? cur.Name : "모든 과제 완료");
                Text("info", !r.AwaitOrder && cur != null && cur.Active ? cur.Status(x) : "");
            }
            if (r.St == SimRoot.State.Result) { Flag("pass", x.Passed); Text("why", x.FailReason); }
            Text("flash", x.FlashTimer > 0f && !menu ? x.FlashText : ""); Text("msg", r.BusMsgT > 0f ? r.BusMsg : "");
            sb.Length--; sb.Append('}');
            return sb.ToString();
        }

        // ───────────── 네트워크 스레드 ─────────────
        static void Spawn(Action a) { new Thread(() => { try { a(); } catch (Exception) { } }) { IsBackground = true, Name = "PhoneDash" }.Start(); }

        static void AcceptLoop(TcpListener l)
        {
            while (listener == l)
            {
                TcpClient t;
                try { t = l.AcceptTcpClient(); } catch (Exception) { if (listener != l) return; Thread.Sleep(50); continue; }
                bool ok = false;
                try { ok = IsPrivate(((IPEndPoint)t.Client.RemoteEndPoint).Address) && Interlocked.CompareExchange(ref connections, 0, 0) < MaxConnections; } catch (Exception) { }
                if (!ok) { t.Close(); continue; } // 집 안 기기만
                Interlocked.Increment(ref connections);
                Spawn(() => { try { using (t) Serve(t); } finally { Interlocked.Decrement(ref connections); } });
            }
        }

        static void Serve(TcpClient t)
        {
            t.NoDelay = true; t.ReceiveTimeout = 5000; t.SendTimeout = 3000;
            var net = t.GetStream();
            var head = new StringBuilder();
            while (head.Length < 8192)
            {
                int c = net.ReadByte(); if (c < 0) return;
                head.Append((char)c);
                if (c == '\n' && head.Length >= 4 && head.ToString(head.Length - 4, 4) == "\r\n\r\n") break;
            }
            var lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.None);
            var rq = lines[0].Split(' ');
            if (rq.Length < 3 || rq[0] != "GET") { Reply(net, "405 Method Not Allowed", "text/plain", new byte[0]); return; }
            int qm = rq[1].IndexOf('?');
            string path = qm < 0 ? rq[1] : rq[1].Substring(0, qm), key = "", wsKey = null;
            if (qm >= 0) foreach (var kv in rq[1].Substring(qm + 1).Split('&')) if (kv.StartsWith("k=", StringComparison.Ordinal)) key = kv.Substring(2);
            foreach (var h in lines) if (h.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) wsKey = h.Substring(18).Trim();

            if (path == "/") { Reply(net, "200 OK", "text/html; charset=utf-8", page); return; }
            if (path != "/check" && path != "/ws") { Reply(net, "404 Not Found", "text/plain", new byte[0]); return; }
            string verdict = CheckKey(key);
            if (path == "/check") { Reply(net, "200 OK", "text/plain", Encoding.ASCII.GetBytes(verdict)); return; }
            if (verdict != "ok" || wsKey == null) { Reply(net, "403 Forbidden", "text/plain", new byte[0]); return; }

            string acc; using (var sha = SHA1.Create()) acc = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var hs = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + acc + "\r\n\r\n");
            net.Write(hs, 0, hs.Length);
            var cl = new Client { Tcp = t, Net = net, Seen = Ms };
            lock (gate)
            {
                if (clients.Count >= MaxClients || !Running || key != Key) return;
                clients.Add(cl);
            }
            Spawn(() => Writer(cl));
            try { while (!cl.Dead && Read(cl)) { } } catch (Exception) { }
            cl.Kill();
        }

        // 코드를 마구 넣어 보는 것을 막는다: 10번 틀리면 1분 동안 모두 거절
        static string CheckKey(string k)
        {
            lock (gate)
            {
                if (Ms < lockedUntil) return "busy";
                if (k == Key) { badKeys = 0; return "ok"; }
                if (k.Length > 0 && ++badKeys >= 10) { badKeys = 0; lockedUntil = Ms + 60000; }
                return "bad";
            }
        }

        static void Reply(NetworkStream net, string status, string type, byte[] body)
        {
            var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length +
                "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n");
            net.Write(h, 0, h.Length); net.Write(body, 0, body.Length); net.Flush();
        }

        static void Writer(Client c)
        {
            try
            {
                while (!c.Dead)
                {
                    if (!c.Wake.WaitOne(2000)) continue;
                    string s; lock (gate) { s = c.Out; c.Out = null; }
                    if (s == null) continue;
                    var d = Encoding.UTF8.GetBytes(s);
                    int h = d.Length < 126 ? 2 : 4; var f = new byte[h + d.Length]; f[0] = 0x81;
                    if (h == 2) f[1] = (byte)d.Length; else { f[1] = 126; f[2] = (byte)(d.Length >> 8); f[3] = (byte)d.Length; }
                    Buffer.BlockCopy(d, 0, f, h, d.Length);
                    c.Net.Write(f, 0, f.Length);
                }
            }
            catch (Exception) { }
            c.Kill();
        }

        static void Fill(Stream s, byte[] b, int n) { int o = 0; while (o < n) { int k = s.Read(b, o, n - o); if (k <= 0) throw new EndOfStreamException(); o += k; } }

        static bool Read(Client c)
        {
            var h = new byte[4]; Fill(c.Net, h, 2);
            int op = h[0] & 15, len = h[1] & 127;
            if ((h[0] & 0x80) == 0 || (h[1] & 0x80) == 0 || len > 125) return false; // 짧은 명령만 받는다
            Fill(c.Net, h, 4); var d = new byte[len]; Fill(c.Net, d, len);
            for (int i = 0; i < len; i++) d[i] ^= h[i & 3];
            if (op == 8) return false;
            if (op != 1 || len < 1) return true;
            string m = Encoding.UTF8.GetString(d), a = m.Length > 2 ? m.Substring(2) : "";
            float v; bool num = float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);
            lock (gate)
            {
                c.Seen = Ms;
                switch (m[0])
                {
                    case 't': c.Gas = num ? Mathf.Clamp01(v) : -1f; break;
                    case 'b': c.Brake = num ? Mathf.Clamp01(v) : -1f; break;
                    case 'c': c.Clutch = num ? Mathf.Clamp01(v) : -1f; break;
                    case 's': c.Steering = num; if (num) { c.Steer = Mathf.Clamp(v, -2000f, 2000f); c.SteerAt = c.Seen; } break;
                    case 'x': c.Gas = c.Brake = c.Clutch = -1f; c.Steering = false; break;
                    case 'k': if (a.Length > 0 && queue.Count < 40) queue.Enqueue(a); break;
                }
            }
            return true;
        }
    }
}
