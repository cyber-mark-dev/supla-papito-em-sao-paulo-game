using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SuplaSP
{
    // Internal audio format: 22050 Hz, two interleaved floating point channels.
    public sealed class PcmClip
    {
        public const int Rate = 22050;
        public readonly float[] Samples;
        public int Frames { get { return Samples.Length / 2; } }
        public float Duration { get { return Frames / (float)Rate; } }
        public PcmClip(float[] samples)
        {
            if (samples == null || samples.Length == 0 || samples.Length % 2 != 0) throw new ArgumentException("PCM stereo invalido");
            Samples = samples;
        }
    }

    public static class PcmWav
    {
        public const int MaximumFileBytes = 8 * 1024 * 1024;
        // Retained only for source compatibility with old test harnesses. Runtime uses embedded synthesis.
        public static bool TryLoad(string path, out PcmClip clip, out string error)
        { clip = null; error = "Apenas audio original integrado."; return false; }
        public static bool TryDecode(byte[] bytes, out PcmClip clip, out string error)
        {
            clip = null; error = "";
            try
            {
                if (bytes == null || bytes.Length < 44 || bytes.Length > MaximumFileBytes) throw new InvalidDataException("Tamanho WAV invalido");
                if (Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE") throw new InvalidDataException("Cabecalho RIFF/WAVE ausente");
                uint declared = BitConverter.ToUInt32(bytes, 4);
                if (declared < 36 || declared > bytes.Length - 8) throw new InvalidDataException("RIFF truncado");
                int end = (int)declared + 8, offset = 12, format = 0, channels = 0, rate = 0, bits = 0, align = 0, dataOffset = -1, dataLength = 0;
                while (offset + 8 <= end)
                {
                    string tag = Encoding.ASCII.GetString(bytes, offset, 4);
                    uint chunkLength = BitConverter.ToUInt32(bytes, offset + 4);
                    if (chunkLength > end - offset - 8) throw new InvalidDataException("Chunk WAV truncado");
                    int length = (int)chunkLength, start = offset + 8;
                    if (tag == "fmt ")
                    {
                        if (length < 16) throw new InvalidDataException("Formato WAV incompleto");
                        format = BitConverter.ToUInt16(bytes, start); channels = BitConverter.ToUInt16(bytes, start + 2);
                        rate = BitConverter.ToInt32(bytes, start + 4); align = BitConverter.ToUInt16(bytes, start + 12); bits = BitConverter.ToUInt16(bytes, start + 14);
                        if (format != 1 || (channels != 1 && channels != 2) || (bits != 8 && bits != 16) || rate < 8000 || rate > 48000 || align != channels * bits / 8 || BitConverter.ToInt32(bytes, start + 8) != rate * align)
                            throw new InvalidDataException("Use PCM 8/16 bits, mono/estereo, 8 a 48 kHz");
                    }
                    if (tag == "data" && dataOffset < 0) { dataOffset = start; dataLength = length; }
                    offset = start + length + (length & 1);
                }
                if (format != 1 || align == 0 || dataOffset < 0 || dataLength == 0 || dataLength % align != 0) throw new InvalidDataException("Dados PCM ausentes ou desalinhados");
                int sourceFrames = dataLength / align;
                if (sourceFrames / (double)rate > 12) throw new InvalidDataException("Use clips com ate 12 segundos");
                int frames = Math.Max(1, (int)Math.Round(sourceFrames * (double)PcmClip.Rate / rate));
                float[] result = new float[frames * 2];
                for (int frame = 0; frame < frames; frame++)
                {
                    double source = frame * (double)rate / PcmClip.Rate;
                    int a = Math.Min(sourceFrames - 1, (int)source), b = Math.Min(sourceFrames - 1, a + 1); float fraction = (float)(source - a);
                    for (int channel = 0; channel < 2; channel++)
                    {
                        int c = channels == 1 ? 0 : channel;
                        float va = Sample(bytes, dataOffset + a * align + c * (bits / 8), bits);
                        float vb = Sample(bytes, dataOffset + b * align + c * (bits / 8), bits);
                        result[frame * 2 + channel] = va + (vb - va) * fraction;
                    }
                }
                clip = new PcmClip(result); return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }
        private static float Sample(byte[] data, int index, int bits)
        { return bits == 8 ? (data[index] - 128) / 128f : BitConverter.ToInt16(data, index) / 32768f; }
        public static byte[] Encode(PcmClip clip)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                int size = clip.Samples.Length * 2;
                writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + size); writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16); writer.Write((short)1); writer.Write((short)2); writer.Write(PcmClip.Rate); writer.Write(PcmClip.Rate * 4); writer.Write((short)4); writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(size);
                foreach (float sample in clip.Samples) writer.Write((short)(Math.Max(-1, Math.Min(1, sample)) * 32767));
                writer.Flush(); return stream.ToArray();
            }
        }
    }

    // Built entirely in memory. The optional constructor argument is retained for launcher compatibility.
    public sealed class AudioLibrary
    {
        public readonly Dictionary<string, PcmClip> Clips = new Dictionary<string, PcmClip>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, float> Gains = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Warnings = new List<string>();
        private static readonly string[] Known = { "shot", "hit", "dash", "pulse", "pickup", "quest", "stage", "victory", "death", "menu", "rhythm", "prompt", "boss", "bossphase", "secret", "act", "repair", "switch", "telegraph" };
        public AudioLibrary(string unusedRoot = null)
        { foreach (string cue in Known) { Clips.Add(cue, AudioSynth.Effect(cue)); Gains.Add(cue, 1); } }
        public static string Canonical(string cue)
        {
            if (String.IsNullOrEmpty(cue)) return "";
            cue = cue.ToLowerInvariant();
            if (cue == "hint" || cue == "interact") return "prompt";
            if (cue == "boss_phase") return "bossphase";
            return cue;
        }
    }

    public sealed class PcmMixer
    {
        private sealed class Channel { public PcmClip Clip; public int Position; public float Gain; }
        public const int MaximumChannels = 16;
        public const int MaximumVoices = MaximumChannels; // Compatibility name: these are audio channels, not speech.
        private readonly List<Channel> channels = new List<Channel>();
        private readonly object gate = new object();
        private PcmClip music;
        private int musicPosition;
        private float musicEnvelope;
        public int ActiveChannels { get { lock (gate) return channels.Count; } }
        public int ActiveVoices { get { return ActiveChannels; } }
        public void SetMusic(PcmClip clip) { lock (gate) { music = clip; musicPosition = 0; musicEnvelope = 0; } }
        public void Add(PcmClip clip, float gain)
        {
            if (clip == null) return;
            lock (gate)
            {
                if (channels.Count >= MaximumChannels) channels.RemoveAt(0);
                channels.Add(new Channel { Clip = clip, Gain = Single.IsNaN(gain) || Single.IsInfinity(gain) ? 1 : Math.Max(0, Math.Min(2, gain)) });
            }
        }
        public void Add(PcmClip clip, float gain, bool unusedLegacyCategory) { Add(clip, gain); }
        public void Render(short[] output, int frames, bool musicActive, float musicVolume, float sfxVolume, float unusedLegacyVolume)
        { Render(output, frames, musicActive, musicVolume, sfxVolume); }
        public void Render(short[] output, int frames, bool musicActive, float musicVolume, float sfxVolume)
        {
            if (output == null || frames < 0 || frames > output.Length / 2) throw new ArgumentException("Buffer PCM pequeno");
            lock (gate)
            {
                musicVolume = Volume(musicVolume); sfxVolume = Volume(sfxVolume);
                for (int frame = 0; frame < frames; frame++)
                {
                    float target = musicActive && music != null ? 1 : 0;
                    musicEnvelope += Math.Max(-.001f, Math.Min(.001f, target - musicEnvelope));
                    float left = 0, right = 0;
                    if (music != null)
                    {
                        float volume = musicVolume * musicEnvelope;
                        left = music.Samples[musicPosition * 2] * volume; right = music.Samples[musicPosition * 2 + 1] * volume;
                        if (musicActive || musicEnvelope > 0) musicPosition = (musicPosition + 1) % music.Frames;
                    }
                    for (int i = channels.Count - 1; i >= 0; i--)
                    {
                        Channel channel = channels[i]; float gain = channel.Gain * sfxVolume;
                        left += channel.Clip.Samples[channel.Position * 2] * gain; right += channel.Clip.Samples[channel.Position * 2 + 1] * gain;
                        channel.Position++; if (channel.Position >= channel.Clip.Frames) channels.RemoveAt(i);
                    }
                    output[frame * 2] = Limit(left); output[frame * 2 + 1] = Limit(right);
                }
            }
        }
        private static float Volume(float value) { return Single.IsNaN(value) || Single.IsInfinity(value) ? 0 : Math.Max(0, Math.Min(1, value)); }
        private static short Limit(float value) { if (Single.IsNaN(value) || Single.IsInfinity(value)) return 0; return (short)(Math.Max(-.999f, Math.Min(.999f, value / (1 + Math.Abs(value) * .55f))) * 32767); }
    }

    public static class AudioSynth
    {
        public static PcmClip Effect(string cue)
        {
            double a = 440, b = 660, seconds = .12; int texture = 0;
            switch (cue)
            {
                case "shot": a = 890; b = 290; seconds = .075; break;
                case "hit": a = 130; b = 58; seconds = .16; texture = 1; break;
                case "dash": a = 180; b = 760; seconds = .20; texture = 2; break;
                case "pulse": a = 520; b = 64; seconds = .48; texture = 2; break;
                case "pickup": a = 523.25; b = 1046.5; seconds = .24; break;
                case "quest": a = 392; b = 987.77; seconds = .43; texture = 3; break;
                case "stage": a = 196; b = 783.99; seconds = .70; texture = 3; break;
                case "victory": a = 329.63; b = 1318.51; seconds = 1.1; texture = 3; break;
                case "death": a = 246.94; b = 55; seconds = .72; texture = 2; break;
                case "menu": a = 659.25; b = 783.99; seconds = .07; break;
                case "rhythm": a = 180; b = 110; seconds = .07; texture = 1; break;
                case "prompt": a = 987.77; b = 1318.51; seconds = .09; break;
                case "boss": a = 82.4; b = 164.8; seconds = .95; texture = 2; break;
                case "bossphase": a = 110; b = 440; seconds = .45; texture = 2; break;
                case "secret": a = 440; b = 1661; seconds = .9; texture = 3; break;
                case "act": a = 293.66; b = 1174.66; seconds = .5; texture = 3; break;
                case "repair": a = 180; b = 720; seconds = .32; texture = 1; break;
                case "switch": a = 220; b = 880; seconds = .22; break;
                case "telegraph": a = 330; b = 440; seconds = .14; break;
            }
            int frames = (int)(seconds * PcmClip.Rate); float[] samples = new float[frames * 2]; Random noise = new Random(cue.Length * 107);
            double phase = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                double t = frame / (double)frames, hz = a + (b - a) * t;
                if (texture == 3) hz = a * Math.Pow(2, Math.Floor(t * 4) * 3 / 12.0);
                phase += hz * Math.PI * 2 / PcmClip.Rate;
                double wave = Math.Sin(phase);
                if (texture == 1) wave = wave * .35 + (noise.NextDouble() * 2 - 1) * .65;
                if (texture == 2) wave = Math.Tanh(wave * 3) * .7 + (noise.NextDouble() * 2 - 1) * .18;
                double envelope = Math.Min(1, frame / 70.0) * Math.Pow(1 - t, 1.4), value = wave * envelope * .28;
                samples[frame * 2] = (float)(value * .97); samples[frame * 2 + 1] = (float)value;
            }
            return new PcmClip(samples);
        }
        public static PcmClip Theme(int stage, bool boss)
        {
            stage = Math.Max(0, Math.Min(8, stage));
            double bpm = boss ? 174 : new double[] { 144, 152, 136, 158, 160, 148, 164, 168, 154 }[stage];
            double beat = 60 / bpm;
            int[][] progressions = {
                new int[] { 0, 0, 3, 5, 0, 0, 7, 5 }, // Paulista: anthemic open fifths.
                new int[] { 5, 5, 8, 10, 5, 5, 0, 3 }, // Galeria: bright ascending shop-floor riff.
                new int[] { 0, 0, 10, 10, 8, 8, 7, 7 }, // Metro: descending suspense.
                new int[] { 0, 1, 0, 3, 0, 1, 5, 3 }, // Workshop: chromatic machine accents.
                new int[] { 0, 3, 7, 5, 0, 3, 10, 7 }, // Augusta: nocturnal rapid changes.
                new int[] { 5, 5, 10, 10, 0, 0, 10, 7 }, // Bixiga: call-and-response rehearsal.
                new int[] { 0, 0, 8, 8, 3, 3, 10, 10 }, // Vale: wide load-in march.
                new int[] { 0, 3, 5, 7, 0, 3, 10, 7 }, // Festival: climbing final anthem.
                new int[] { 0, 3, 6, 5, 0, 3, 8, 7 } // Secret: minor/tritone club colors.
            };
            int[] roots = boss ? new int[] { 0, 0, 1, 1, 5, 5, 3, 1 } : progressions[stage];
            int[][] melodies = { new int[] { 12, 15, 19, 15, 12, 10, 7, 10 }, new int[] { 12, 12, 15, 17, 19, 17, 15, 10 }, new int[] { 12, 10, 7, 10, 15, 12, 10, 7 } };
            int[] melody = melodies[stage % melodies.Length];
            double transpose = Math.Pow(2, (stage % 3 - 1) * 2 / 12.0), baseHz = 82.4069 * transpose;
            int frames = (int)(16 * beat * PcmClip.Rate); float[] samples = new float[frames * 2]; Random noise = new Random(198 + stage);
            for (int frame = 0; frame < frames; frame++)
            {
                double time = frame / (double)PcmClip.Rate, beatTime = time / beat;
                int beatIndex = Math.Min(15, (int)beatTime), barNote = roots[(beatIndex / 2) % roots.Length];
                double local = time - beatIndex * beat, eighth = local % (beat * .5), sixteenth = local % (beat * .25);
                double root = baseHz * Math.Pow(2, barNote / 12.0);
                double guitarEnv = Math.Min(1, eighth * 650) * Math.Exp(-eighth * 15);
                double guitar = Math.Tanh(2.6 * (Math.Sin(time * root * 2 * Math.PI) + .5 * Math.Sin(time * root * 3 * Math.PI))) * guitarEnv;
                double guitarRight = Math.Tanh(2.4 * (Math.Sin((time + .003) * root * 2 * Math.PI) + .47 * Math.Sin((time + .003) * root * 3 * Math.PI))) * guitarEnv;
                double bass = Math.Sin(time * root * Math.PI) * Math.Exp(-local * 2.5) * .18;
                double kick = 0, snare = 0;
                if (beatIndex % 2 == 0 || (boss && beatIndex % 4 == 3)) kick = Math.Sin(2 * Math.PI * (43 * local + 4 * (1 - Math.Exp(-local * 40)))) * Math.Exp(-local * 32) * .22;
                if (beatIndex % 2 == 1) snare = ((noise.NextDouble() * 2 - 1) * .8 + Math.Sin(local * 190 * Math.PI * 2) * .2) * Math.Exp(-local * 27) * .2;
                double hat = (noise.NextDouble() * 2 - 1) * Math.Exp(-sixteenth * 140) * .045;
                int leadStep = (int)(beatTime * 2);
                double leadHz = root * Math.Pow(2, melody[leadStep % 8] / 12.0), lead = Math.Sin(time * leadHz * Math.PI * 2) * Math.Exp(-eighth * 11) * (stage == 2 ? .035 : .055);
                double mix = bass + kick + snare + hat;
                // A tiny loop-edge fade suppresses the discontinuity of the original finite riff.
                double edge = Math.Min(1, Math.Min(frame / 180.0, (frames - 1 - frame) / 180.0));
                samples[frame * 2] = (float)((mix + guitar * .19 + lead) * edge * .72);
                samples[frame * 2 + 1] = (float)((mix + guitarRight * .19 + lead * .8) * edge * .72);
            }
            return new PcmClip(samples);
        }
    }

    public sealed class AudioEngine : IDisposable
    {
        public volatile bool Enabled = true, Music = true;
        public volatile float MusicVolume = .45f, SfxVolume = .7f;
        public bool Available { get { return available; } }
        public string LastError { get { return lastError; } }
        private volatile bool available, running = true, active;
        private volatile int requestedScene;
        private string lastError = "";
        private readonly Queue<string> requests = new Queue<string>();
        private readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        private readonly object gate = new object();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Thread worker;
        private bool disposed;
        public AudioEngine(string assetsRoot = null)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) { running = false; lastError = "Audio WinMM disponivel somente no Windows; modo silencioso."; return; }
            worker = new Thread(AudioThread); worker.IsBackground = true; worker.Name = "SuplaSP PCM mixer"; worker.Start();
        }
        public void SetScene(int stage, bool boss) { requestedScene = Math.Max(0, Math.Min(8, stage)) * 2 + (boss ? 1 : 0); }
        public void Update(float dt, bool isActive) { active = isActive; }
        public void Play(string cue)
        {
            if (!running || disposed || !Enabled) return;
            cue = AudioLibrary.Canonical(cue); if (String.IsNullOrEmpty(cue) || cue.Length > 24) return;
            // Whitelist also bounds cooldown keys even if the caller emits unexpected identifiers.
            if (Array.IndexOf(Cues, cue) < 0) return;
            double now = clock.Elapsed.TotalSeconds;
            lock (gate)
            {
                double next;
                if (cooldowns.TryGetValue(cue, out next) && now < next) return;
                double interval = cue == "shot" ? .065 : cue == "prompt" ? 1.2 : cue == "hit" ? .12 : cue == "quest" ? .25 : .08;
                cooldowns[cue] = now + interval;
                if (requests.Count >= 32) requests.Dequeue(); requests.Enqueue(cue);
            }
        }
        private static readonly string[] Cues = { "shot", "hit", "dash", "pulse", "pickup", "quest", "stage", "victory", "death", "menu", "rhythm", "prompt", "boss", "bossphase", "secret", "act", "repair", "switch", "telegraph" };
        private void AudioThread()
        {
            WaveOutput output = null;
            try
            {
                output = new WaveOutput();
                if (!output.Open()) { lastError = "Nenhum dispositivo PCM disponivel; jogo segue sem audio."; return; }
                AudioLibrary library = new AudioLibrary();
                PcmMixer mixer = new PcmMixer();
                Dictionary<string, PcmClip> themes = new Dictionary<string, PcmClip>(); Queue<string> themeOrder = new Queue<string>();
                string currentScene = ""; available = true;
                while (running)
                {
                    int sceneRequest = requestedScene;
                    int sceneStage = sceneRequest / 2; bool sceneBoss = (sceneRequest & 1) != 0;
                    string scene = sceneStage + (sceneBoss ? ":boss" : ":route");
                    if (scene != currentScene)
                    {
                        PcmClip theme;
                        if (!themes.TryGetValue(scene, out theme))
                        {
                            theme = AudioSynth.Theme(sceneStage, sceneBoss);
                            if (themes.Count >= 3) themes.Remove(themeOrder.Dequeue());
                            themes.Add(scene, theme); themeOrder.Enqueue(scene);
                        }
                        mixer.SetMusic(theme); currentScene = scene;
                    }
                    lock (gate)
                    {
                        while (requests.Count > 0)
                        {
                            string cue = requests.Dequeue();
                            PcmClip clip; if (Enabled && library.Clips.TryGetValue(cue, out clip)) mixer.Add(clip, library.Gains[cue]);
                        }
                    }
                    output.Pump(mixer, active && Music, MusicVolume, Enabled ? SfxVolume : 0);
                    Thread.Sleep(2);
                }
            }
            catch (Exception ex) { lastError = "Audio indisponivel: " + ex.Message; }
            finally { available = false; running = false; if (output != null) output.Dispose(); lock (gate) requests.Clear(); }
        }
        public void Dispose()
        {
            if (disposed) return; disposed = true; running = false;
            // All native buffers belong to the worker. Never free buffers still owned by a driver.
            if (worker != null && worker != Thread.CurrentThread) worker.Join(350);
            lock (gate) requests.Clear();
        }
    }

    internal sealed class WaveOutput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat { public ushort Format, Channels; public uint SamplesPerSecond, BytesPerSecond; public ushort BlockAlign, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader { public IntPtr Data; public uint Length, Recorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }
        private sealed class Buffer { public IntPtr Data, Header; public bool Prepared, Queued; }
        [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr wave, uint device, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr wave, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr wave, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr wave);
        [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr wave, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr wave);
        private IntPtr handle;
        private readonly List<Buffer> buffers = new List<Buffer>();
        private const int Frames = 512;
        private readonly short[] scratch = new short[Frames * 2];
        private static readonly int HeaderSize = Marshal.SizeOf(typeof(WaveHeader));
        private static readonly int FlagsOffset = (int)Marshal.OffsetOf(typeof(WaveHeader), "Flags");
        public bool Open()
        {
            WaveFormat format = new WaveFormat { Format = 1, Channels = 2, SamplesPerSecond = PcmClip.Rate, BytesPerSecond = PcmClip.Rate * 4, BlockAlign = 4, Bits = 16 };
            if (waveOutOpen(out handle, UInt32.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0) { handle = IntPtr.Zero; return false; }
            for (int i = 0; i < 3; i++)
            {
                Buffer buffer = new Buffer(); buffers.Add(buffer);
                buffer.Data = Marshal.AllocHGlobal(Frames * 4); buffer.Header = Marshal.AllocHGlobal(HeaderSize);
                WaveHeader header = new WaveHeader { Data = buffer.Data, Length = Frames * 4 };
                Marshal.StructureToPtr(header, buffer.Header, false);
                if (waveOutPrepareHeader(handle, buffer.Header, (uint)HeaderSize) != 0) throw new InvalidOperationException("Falha ao preparar buffer PCM");
                buffer.Prepared = true;
            }
            return true;
        }
        public void Pump(PcmMixer mixer, bool music, float musicVolume, float sfxVolume)
        {
            foreach (Buffer buffer in buffers)
            {
                bool done = !buffer.Queued || (Marshal.ReadInt32(buffer.Header, FlagsOffset) & 1) != 0;
                if (!done) continue;
                mixer.Render(scratch, Frames, music, musicVolume, sfxVolume); Marshal.Copy(scratch, 0, buffer.Data, scratch.Length);
                if (waveOutWrite(handle, buffer.Header, (uint)HeaderSize) != 0) throw new InvalidOperationException("Falha ao enviar PCM ao dispositivo");
                buffer.Queued = true;
            }
        }
        public void Dispose()
        {
            if (handle != IntPtr.Zero) waveOutReset(handle);
            foreach (Buffer buffer in buffers)
            {
                bool safe = !buffer.Prepared || handle == IntPtr.Zero || waveOutUnprepareHeader(handle, buffer.Header, (uint)HeaderSize) == 0;
                // A defective driver may retain a header even after reset. Prefer a bounded leak over use-after-free.
                if (safe) { if (buffer.Header != IntPtr.Zero) Marshal.FreeHGlobal(buffer.Header); if (buffer.Data != IntPtr.Zero) Marshal.FreeHGlobal(buffer.Data); }
            }
            buffers.Clear(); if (handle != IntPtr.Zero) waveOutClose(handle); handle = IntPtr.Zero;
        }
    }
}
