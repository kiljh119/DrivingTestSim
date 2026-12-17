using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BusSim
{
    /// <summary>오디오 파일 없이 코드로 합성한 효과음(디젤 엔진, 깜빡이, 경고음, 감점음)과 시험장 안내 음성.</summary>
    public class Sfx : MonoBehaviour
    {
        AudioSource engine, alarm, oneShot, voice, skid;
        AudioClip beep, trill;
        readonly Queue<AudioClip> queue = new Queue<AudioClip>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        string lastKey;
        /// <summary>재생을 요청받은 음성 이름(점검용).</summary>
        public event System.Action<string> OnSay;
        AudioClip engineClip, gasEngineClip, tickOn, tickOff, ding, buzz, siren, starter, grind, stall, curbThud, crashClip, wiperClip;
        bool isGasoline;
        const int SR = 44100;

        public void Init()
        {
            // 엔진음은 1초에 정확히 맞아떨어지는 배음만으로 만든다. 무작위 잡음이나 각진 파형을 섞으면 이어폰에서 지직거리는 소리로 들린다.
            engineClip = Make("engine", 1.0f, t => EngineTone(t, 40, new[] { 0.50f, 0.30f, 0.17f, 0.09f, 0.05f, 0.03f }, 0.10f) * 0.6f);
            gasEngineClip = Make("gas_engine", 1.0f, t => EngineTone(t, 48, new[] { 0.42f, 0.33f, 0.08f, 0.08f, 0.02f }, 0.05f) * 0.45f);
            curbThud = Make("curb_thud", 0.28f, t =>
            {
                // 타이어가 연석 턱을 치고 올라가는 묵직한 저음 충격음
                float env = Mathf.Exp(-t * 18f);
                float body = Mathf.Sin(2 * Mathf.PI * (95f - t * 140f) * t) * 0.75f + (Random.value - 0.5f) * Mathf.Exp(-t * 35f) * 0.45f;
                return env * body * 0.9f;
            });
            crashClip = Make("crash", 0.55f, t =>
            {
                // 차체가 철제 기둥·가드레일·벽에 부딪히는 금속성 충격음
                float env = Mathf.Exp(-t * 8.5f);
                float metal = 0.45f * Mathf.Sin(2 * Mathf.PI * 165f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 430f * t)
                            + 0.55f * (Random.value - 0.5f) * Mathf.Exp(-t * 14f);
                return env * metal * 0.95f;
            });
            wiperClip = Make("wiper", 0.22f, t => (Random.value - 0.5f) * Mathf.Sin(Mathf.PI * t / 0.22f) * 0.14f);
            tickOn = Make("tick1", 0.03f, t => Mathf.Exp(-t * 200f) * Mathf.Sin(2 * Mathf.PI * 2200f * t));
            tickOff = Make("tick2", 0.03f, t => Mathf.Exp(-t * 200f) * Mathf.Sin(2 * Mathf.PI * 1600f * t));
            ding = Make("ding", 0.5f, t => Mathf.Exp(-t * 6f) * (Mathf.Sin(2 * Mathf.PI * 880f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1320f * t)) * 0.5f);
            buzz = Make("buzz", 0.5f, t => (t % 0.5f < 0.25f ? 1f : 0f) * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 700f * t)) * 0.15f);
            siren = Make("siren", 1.0f, t => Mathf.Sin(2 * Mathf.PI * (t < 0.5f ? 950f : 720f) * t) * 0.35f);
            starter = Make("starter", 0.9f, t => (Mathf.Sin(2 * Mathf.PI * 18f * t) > 0 ? 0.4f : -0.4f) * Mathf.Clamp01(1f - t) * (0.6f + 0.4f * Random.value));
            grind = Make("grind", 0.4f, t => (Random.value - 0.5f) * Mathf.Exp(-t * 4f) * 0.8f);
            stall = Make("stall", 0.6f, t => Mathf.Sin(2 * Mathf.PI * (40f - t * 50f) * t) * Mathf.Exp(-t * 4f) * 0.6f);

            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = engineClip; engine.loop = true; engine.volume = 0f;
            alarm = gameObject.AddComponent<AudioSource>();
            alarm.loop = true; alarm.volume = 0.5f;
            oneShot = gameObject.AddComponent<AudioSource>();
            voice = gameObject.AddComponent<AudioSource>();
            beep = Make("beep", 0.85f, t => Mathf.Sin(2 * Mathf.PI * 1000f * t) * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.8f - t) * 60f) * 0.35f); // 삐이-
            trill = Make("trill", 0.45f, t => Mathf.Sin(2 * Mathf.PI * (t % 0.1f < 0.05f ? 1500f : 2000f) * t) * Mathf.Clamp01((0.42f - t) * 40f) * 0.35f); // 삐리릭
            // 타이어가 밀리는 소리: 1초에 맞아떨어지는 높은 음 여러 개를 겹쳐 끽 소리를 낸다(잡음은 쓰지 않는다)
            skid = gameObject.AddComponent<AudioSource>(); skid.loop = true; skid.volume = 0f;
            skid.clip = Make("skid", 1f, t => { float w = 2f * Mathf.PI * t, v = 0f; foreach (int f in new[] { 690, 733, 781, 840, 903 }) v += Mathf.Sin(w * f + f + 0.9f * Mathf.Sin(w * (f % 13 + 5))); return v * 0.12f * (1f + 0.35f * Mathf.Sin(w * 23f)); });
            foreach (var c in Resources.LoadAll<AudioClip>("Voice")) clips[c.name] = c;
            LoadCustom();
        }

        /// <summary>기본음 f(Hz, 4의 배수)와 배음의 합. wobble = 실린더마다 조금 다른 세기(초당 f/4번).</summary>
        static float EngineTone(float t, int f, float[] harm, float wobble)
        {
            float v = 0f, w = 2 * Mathf.PI * f * t;
            for (int k = 0; k < harm.Length; k++) v += harm[k] * Mathf.Sin(w * (k + 1) + k * 0.7f);
            return v * (1f + wobble * Mathf.Sin(w / 4f));
        }

        static AudioClip Make(string name, float sec, System.Func<float, float> fn)
        {
            int n = Mathf.Max(1, (int)(SR * sec));
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn((float)i / SR), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        public void SetEngineType(bool gasoline)
        {
            isGasoline = gasoline;
            if (engine == null) return;
            AudioClip want = gasoline ? gasEngineClip : engineClip;
            if (engine.clip != want) { engine.Stop(); engine.volume = 0f; engine.clip = want; } // 재생은 UpdateEngine 이 한다
        }

        public void UpdateEngine(bool on, float rpm, float throttle)
        {
            if (engine == null) return; if (!on) Skid(0f, 0f);
            float baseVol = isGasoline ? (0.18f + 0.28f * throttle) : (0.25f + 0.35f * throttle);
            float targetVol = (on ? baseVol : 0f) * (voice.isPlaying ? 0.45f : 1f); // 안내가 나올 때는 엔진음을 낮춘다
            engine.volume = Mathf.MoveTowards(engine.volume, targetVol, Time.deltaTime * 2f);
            if (targetVol > 0f) { if (!engine.isPlaying) engine.Play(); }
            else if (engine.isPlaying && engine.volume <= 0.0001f) engine.Stop();
            float refRpm = isGasoline ? 800f : 650f;
            engine.pitch = Mathf.Clamp(rpm / refRpm, 0.3f, 4.2f);
        }

        /// <summary>타이어 미끄러지는 소리. a = 세기 0..1.</summary>
        public void Skid(float a, float v)
        {
            if (skid == null) return; skid.volume = Mathf.MoveTowards(skid.volume, a * 0.35f, Time.deltaTime * 3f); skid.pitch = Mathf.Lerp(0.85f, 1.1f, v / 28f);
            if (skid.volume > 0.001f) { if (!skid.isPlaying) skid.Play(); } else if (skid.isPlaying) skid.Stop();
        }

        public void SetAlarm(bool lowAir, bool sirenOn)
        {
            if (alarm == null) return;
            if (sirenOn && lastKey == "emergency" && (voice.isPlaying || queue.Count > 0)) sirenOn = lowAir = false; // "돌발" 음성이 끝난 뒤 사이렌
            AudioClip want = sirenOn ? siren : (lowAir ? buzz : null);
            if (want == null) { if (alarm.isPlaying) alarm.Stop(); return; }
            if (alarm.clip != want || !alarm.isPlaying) { alarm.clip = want; alarm.Play(); }
        }

        // ───────── 안내 음성 ─────────
        void Update()
        {
            if (voice != null && !voice.isPlaying && queue.Count > 0) { voice.clip = queue.Dequeue(); voice.Play(); }
        }

        /// <summary>안내 음성을 차례로 재생한다. now = 앞의 안내를 끊고 바로, withBeep = 신호음을 먼저.</summary>
        public void Say(string key, bool now = false, bool withBeep = false)
        {
            if (voice == null) return;
            if (OnSay != null) OnSay(key);
            if (now) StopVoice();
            while (queue.Count > 3) queue.Dequeue();
            lastKey = key;
            AudioClip c;
            if (withBeep) queue.Enqueue(beep);
            if (clips.TryGetValue(key, out c)) queue.Enqueue(c);
        }
        /// <summary>안내 음성의 길이(초). 없으면 0.</summary>
        public float Length(string key) { AudioClip c; return clips.TryGetValue(key, out c) && c != null ? c.length : 0f; }
        public void StopVoice() { queue.Clear(); voice.Stop(); lastKey = null; }
        public void Beep() { if (OnSay != null) OnSay("(beep)"); queue.Enqueue(beep); }
        public void Trill() { if (oneShot != null) oneShot.PlayOneShot(trill, 0.8f); }

        /// <summary>실행 파일 옆 Voice 폴더에 같은 이름의 wav(16비트 PCM)가 있으면 기본 음성 대신 쓴다.</summary>
        void LoadCustom()
        {
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Voice");
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.wav"))
            {
                try { var c = ReadWav(f); if (c != null) clips[c.name] = c; else Debug.LogWarning("16비트 PCM wav 가 아님: " + f); }
                catch (System.Exception e) { Debug.LogWarning("음성 파일을 읽지 못함: " + f + " " + e.Message); }
            }
        }

        static AudioClip ReadWav(string path)
        {
            var b = File.ReadAllBytes(path);
            int ch = 0, rate = 0, bits = 0, fmt = 0;
            for (int i = 12; i + 8 <= b.Length;)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, i, 4);
                int len = System.BitConverter.ToInt32(b, i + 4), at = i + 8;
                if (id == "fmt ") { fmt = System.BitConverter.ToInt16(b, at); ch = System.BitConverter.ToInt16(b, at + 2); rate = System.BitConverter.ToInt32(b, at + 4); bits = System.BitConverter.ToInt16(b, at + 14); }
                else if (id == "data")
                {
                    if ((fmt != 1 && fmt != -2) || bits != 16 || ch < 1) return null;
                    if (len < 0 || at + len > b.Length) len = b.Length - at;
                    var d = new float[len / 2 / ch * ch];
                    if (d.Length == 0) return null;
                    for (int k = 0; k < d.Length; k++) d[k] = System.BitConverter.ToInt16(b, at + k * 2) / 32768f;
                    var c = AudioClip.Create(Path.GetFileNameWithoutExtension(path), d.Length / ch, ch, rate, false);
                    c.SetData(d, 0);
                    return c;
                }
                if (len < 0) return null;
                i = at + len + (len & 1);
            }
            return null;
        }

        public void Tick(bool on) { if (oneShot != null) oneShot.PlayOneShot(on ? tickOn : tickOff, 0.6f); }
        public void Ding() { if (oneShot != null) oneShot.PlayOneShot(ding, 0.8f); }
        public void Starter() { if (oneShot != null) oneShot.PlayOneShot(starter, 0.8f); }
        public void Grind() { if (oneShot != null) oneShot.PlayOneShot(grind, 0.8f); }
        public void Stall() { if (oneShot != null) oneShot.PlayOneShot(stall, 0.8f); }
        public void CurbHit(float vol = 0.85f) { Haptics.Kick(0.95f * vol, 0.5f * vol, 0.28f); if (oneShot != null && curbThud != null) oneShot.PlayOneShot(curbThud, Mathf.Clamp01(vol)); }
        public void Crash(float vol = 0.9f) { Haptics.Kick(1f, 0.9f, 0.6f); if (oneShot != null && crashClip != null) oneShot.PlayOneShot(crashClip, Mathf.Clamp01(vol)); }
        public void WiperSwish() { if (oneShot != null && wiperClip != null) oneShot.PlayOneShot(wiperClip, 0.45f); }
    }
}
