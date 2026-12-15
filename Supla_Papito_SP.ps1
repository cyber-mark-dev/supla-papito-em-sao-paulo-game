#requires -Version 5.0
[CmdletBinding()]
param([switch]$CompileOnly)
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'Este jogo requer Windows e Windows PowerShell 5.1.' }
if ($PSVersionTable.PSEdition -eq 'Core') { throw 'Abra este arquivo no Windows PowerShell 5.1 (powershell.exe), nao no PowerShell 7.' }
if (-not $CompileOnly -and [System.Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {
    throw 'Execute com powershell.exe -STA -File .\Supla_Papito_SP.ps1 ou pelo Windows PowerShell ISE.'
}
$source = @'
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Xml;
using System;

// MODULE: AudioExtra.cs
namespace SuplaSP_a2f76d8d7360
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


// MODULE: Catalog.cs
namespace SuplaSP_a2f76d8d7360
{
    public sealed class StageDefinition
    {
        public string Name="",Subtitle="",Intro="",Goal="",Reward="",Theme="";
        public string[] WaitReasons=new string[3];
        public Color Sky,Ground,Accent;
        public float Width=1440,Height=960,StartX=100,StartY=480,ExitX=1340,ExitY=480,MinSeconds=315,ActDuration=105;
        public int BossId=-1;
        public List<QuestDefinition> Quests=new List<QuestDefinition>();
        public List<ItemDefinition> Items=new List<ItemDefinition>();
        public List<NpcDefinition> Npcs=new List<NpcDefinition>();
        public List<ObstacleDefinition> Obstacles=new List<ObstacleDefinition>();
        public List<SceneDefinition> Scenes=new List<SceneDefinition>();
        public List<ZoneDefinition> Zones=new List<ZoneDefinition>();
    }
    public sealed class QuestDefinition
    {
        public string Id="",Name="",Description="",Reward="",Type="collect",Flag="",TargetId="";
        public int Act=1,Target=1;
        public bool Optional,Secret;
        public float Duration;
    }
    public sealed class ItemDefinition
    {
        public string Id="",Kind="case",Name="",QuestId="";
        public float X,Y;
        public int Act=1;
        public bool Secret;
    }
    public sealed class NpcDefinition
    {
        public string Id="",Name="",Role="interact",Text="",QuestId="";
        public float X,Y,GoalX,GoalY;
        public int Act=1;
    }
    public sealed class ObstacleDefinition
    {
        public string Kind="crate",Name="";
        public float X,Y,W,H;
        public bool Solid=true;
    }
    public sealed class SceneDefinition
    {
        public string Title="",Year="2001",Location="",Text="",Art="",Speaker="",Shot="wide";
        public int Act;
    }
    public sealed class ZoneDefinition
    {
        public string Name="",Kind="";
        public float X,Y,W,H;
    }
    public sealed class EnemyLore
    {
        public int Kind;
        public string Name="",Role="",Motivation="",Look="",Advice="";
        public Color Color;
    }
    public sealed class BossDefinition
    {
        public int Id;
        public string Name="",Role="",Motivation="",Look="",Advice="",Intro="";
        public Color Color;
    }

    // Campaign content, characters and original narrative for the tour.
    public static class Catalog
    {
        public static readonly EnemyLore[] Enemies = {
            new EnemyLore {Kind=0,Name="Roadie da Trava-Som",Role="Carregador da equipe rival",Motivation="Tenta pegar nossos cases e bloquear a passagem para a equipe de Valter ficar com o horario da banda.",Look="Colete vinho, luvas e cracha de papel. Anda rapido e empurra um carrinho de equipamento.",Advice="Quando vier correndo, use [ESPACO] para sair de lado. Toque depois que ele passar.",Color=Color.FromArgb(227,91,108)},
            new EnemyLore {Kind=1,Name="Seguranca da lista",Role="Bloqueia a passagem para Valter",Motivation="Recebeu uma lista alterada e impede a equipe de passar. Insiste no erro mesmo depois de ver os comprovantes.",Look="Jaqueta preta, bracadeira amarela e prancheta grande. Levanta a prancheta para proteger a frente.",Advice="Nao ataque so pela frente. Desvie da investida e toque pelo lado. [R] abre a guarda por alguns segundos.",Color=Color.FromArgb(226,188,78)},
            new EnemyLore {Kind=2,Name="Tecnico de chiado",Role="Atrasa o teste dos equipamentos",Motivation="Liga retornos fora de fase para a banda perder tempo procurando defeitos que ele mesmo criou.",Look="Macacao azul, fones grandes e um cabo no ombro. Para antes de testar o retorno.",Advice="A marca no chao mostra onde vem o golpe. Saia dela e use os moveis para cortar a linha de ataque.",Color=Color.FromArgb(76,191,204)}
        };
        public static readonly BossDefinition[] Bosses = {
            new BossDefinition {Id=0,Name="Rei do Chiado",Role="Sergio / tecnico da Trava-Som",Motivation="Reteve os componentes que a banda ja pagou e exige outra cobranca para libera-los. Valter prometeu um contrato maior para ele.",Look="Avental azul, protetor de ouvido e barba quadrada. Controla uma bancada cheia de retornos.",Advice="Saia das marcas, espere ele baixar a guarda e ataque. Nas etapas seguintes, as paredes de chiado e os ajudantes fecham os corredores.",Intro="Pode trazer a nota. Sem passar pelo meu teste, essas pecas nao saem!",Color=Color.FromArgb(72,205,205)},
            new BossDefinition {Id=1,Name="Dono da Lista",Role="Cesar / contratado da Trava-Som",Motivation="Guardou as credenciais e trocou uma folha da lista para atrasar Nina. Valter prometeu levar a equipe dele ao palco no lugar da banda.",Look="Blazer roxo, oculos escuros e uma prancheta enorme. Fecha a frente e corre em linha reta.",Advice="Desvie para o lado com [ESPACO]. Quando ele terminar a investida, aproxime-se pela lateral e ataque antes que levante a prancheta.",Intro="Essa folha aqui diz que voces nao entram. Quer discutir com a lista?",Color=Color.FromArgb(190,104,218)},
            new BossDefinition {Id=2,Name="Maestro do Silencio",Role="Valter / produtor da equipe rival",Motivation="Quer tomar o horario da banda no Concreto e Distorcao. Contratou a Trava-Som para atrasar a carga, mexer nas listas e esconder o mapa dos canais.",Look="Casaco branco, gravata vermelha e megafone. Usa a mesa de luz para marcar os ataques do palco.",Advice="Leia as marcas e guarde o dash para cruzar as ondas. Use [R] quando os ajudantes fecharem o caminho. O confronto muda tres vezes.",Intro="Voces demoraram. O horario agora vai para a minha equipe!",Color=Color.FromArgb(240,129,101)}
        };
        public static readonly StageDefinition[] Stages=BuildStages();
        private static StageDefinition[] BuildStages()
        {
            StageDefinition[] stages=new StageDefinition[] {Masp(),Galeria(),Metro(),Oficina(),Augusta(),Garagem(),Vale(),Festival(),Madame()};
            foreach(StageDefinition stage in stages)DecorateMidGround(stage);
            return stages;
        }
        // Two furniture bands frame the broad central route; props are real colliders.
        // Candidate rejection keeps every item, conversation and escort lane clear.
        private static void DecorateMidGround(StageDefinition s)
        {
            string[] kinds;
            if(s.Theme=="masp")kinds=new string[]{"canteiro","banco","banca","banco"};
            else if(s.Theme=="galeria")kinds=new string[]{"banca","banco","rack","banca"};
            else if(s.Theme=="metro")kinds=new string[]{"pillar","turnstile","banco","pillar"};
            else if(s.Theme=="workshop")kinds=new string[]{"rack","crate","banca","crate"};
            else if(s.Theme=="augusta")kinds=new string[]{"speaker","sofa","mixer","sofa"};
            else if(s.Theme=="garage")kinds=new string[]{"amp","sofa","rack","crate"};
            else if(s.Theme=="vale")kinds=new string[]{"crate","canteiro","banco","crate"};
            else if(s.Theme=="festival")kinds=new string[]{"monitor","tower","monitor","crate"};
            else kinds=new string[]{"sofa","pillar","bar","banco"};
            float[] columns={190,430,700,940,1200,80,320,560,820,1080,1310};
            float upper=s.Theme=="metro"?330:350,lower=s.Theme=="metro"?650:600;
            int count=0;
            for(int pass=0;pass<3&&count<8;pass++)
            for(int c=0;c<columns.Length&&count<8;c++)
            for(int band=0;band<2&&count<8;band++)
            {
                string kind=kinds[count%kinds.Length];float w=64,h=36;
                if(kind=="canteiro"){w=76;h=42;}else if(kind=="banco"){w=72;h=24;}
                else if(kind=="banca"){w=70;h=42;}else if(kind=="rack"){w=58;h=46;}
                else if(kind=="speaker"){w=32;h=48;}else if(kind=="sofa"){w=78;h=38;}
                else if(kind=="mixer"){w=66;h=36;}else if(kind=="pillar"){w=36;h=48;}
                else if(kind=="turnstile"){w=74;h=24;}else if(kind=="monitor"){w=52;h=34;}
                else if(kind=="tower"){w=36;h=55;}else if(kind=="bar"){w=76;h=38;}
                else if(kind=="crate"){w=52;h=38;}else if(kind=="amp"){w=48;h=40;}
                float x=columns[c],y=(band==0?upper:lower)+(pass==1?55:pass==2?-55:0);
                if(!SceneryClear(s,x,y,w,h))continue;
                Block(s,x,y,w,h,kind,"Entorno / "+s.Theme+" / "+(count+1));count++;
            }
        }
        private static bool NearProp(float px,float py,float x,float y,float w,float h,float clearance)
        {return px>x-clearance&&px<x+w+clearance&&py>y-clearance&&py<y+h+clearance;}
        private static bool SceneryClear(StageDefinition s,float x,float y,float w,float h)
        {
            if(x<35||y<35||x+w>s.Width-35||y+h>s.Height-35)return false;
            // A common load-in corridor stays visibly open on all nine maps.
            if(y<535&&y+h>425)return false;
            if(NearProp(s.StartX,s.StartY,x,y,w,h,60)||NearProp(s.ExitX,s.ExitY,x,y,w,h,60))return false;
            if(s.BossId>=0&&NearProp(s.Width*.73f,s.Height*.52f,x,y,w,h,95))return false;
            foreach(ObstacleDefinition old in s.Obstacles)
                if(x+w+18>old.X&&x-18<old.X+old.W&&y+h+18>old.Y&&y-18<old.Y+old.H)return false;
            foreach(ItemDefinition item in s.Items)if(NearProp(item.X,item.Y,x,y,w,h,42))return false;
            foreach(NpcDefinition npc in s.Npcs)
            {
                if(NearProp(npc.X,npc.Y,x,y,w,h,55)||NearProp(npc.GoalX,npc.GoalY,x,y,w,h,55))return false;
                if(npc.Role=="escort")
                {
                    float left=Math.Min(npc.X,npc.GoalX)-45,right=Math.Max(npc.X,npc.GoalX)+45;
                    float top=Math.Min(npc.Y,npc.GoalY)-45,bottom=Math.Max(npc.Y,npc.GoalY)+45;
                    if(x+w>left&&x<right&&y+h>top&&y<bottom)return false;
                }
            }
            return true;
        }
        private static StageDefinition Stage(string name,string subtitle,string theme,Color ground,Color accent,string intro,string goal)
        {
            StageDefinition s=new StageDefinition {Name=name,Subtitle=subtitle,Theme=theme,Intro=intro,Goal=goal,Reward="Proxima parada liberada no mapa.",Ground=ground,Sky=Color.FromArgb(20,25,40),Accent=accent};
            Zone(s,"Entrada",theme,24,24,432,912);Zone(s,"Area central",theme,456,24,528,912);Zone(s,"Saida",theme,984,24,432,912);return s;
        }
        private static void Zone(StageDefinition s,string name,string kind,float x,float y,float w,float h)
        {s.Zones.Add(new ZoneDefinition {Name=name,Kind=kind,X=x,Y=y,W=w,H=h});}
        private static void Scene(StageDefinition s,int act,string title,string speaker,string shot,string text,string place)
        {s.Scenes.Add(new SceneDefinition {Act=act,Title=title,Year="2001",Location=place,Speaker=speaker,Shot=shot,Text=text,Art=s.Theme});}
        private static void Q(StageDefinition s,string id,int act,string name,string description,string type,int target,bool optional,string flag,float duration)
        {s.Quests.Add(new QuestDefinition {Id=id,Act=act,Name=name,Description=description,Type=type,Target=target,Optional=optional,Secret=flag.Length>0,Flag=flag,Duration=duration,Reward=optional?"+220 pontos e +20 fas":"+150 pontos e +12 fas"});}
        private static void Item(StageDefinition s,string id,int act,string kind,string name,string quest,float x,float y,bool secret)
        {s.Items.Add(new ItemDefinition {Id=id,Act=act,Kind=kind,Name=name,QuestId=quest,X=x,Y=y,Secret=secret});}
        private static void Person(StageDefinition s,string id,int act,string name,string text,string quest,float x,float y)
        {s.Npcs.Add(new NpcDefinition {Id=id,Act=act,Role="normal",Name=name,Text=text,QuestId=quest,X=x,Y=y,GoalX=x,GoalY=y});}
        private static void Hold(StageDefinition s,string id,int act,string name,string point,float x,float y)
        {
            Q(s,id,act,name,"Fique perto do alvo marcado e afaste os rivais por 90s. A contagem para se voce sair ou um rival chegar perto.","defend",90,false,"",90);
            s.Quests[s.Quests.Count-1].TargetId=id+".point";
            s.Npcs.Add(new NpcDefinition {Id=id+".point",Act=act,Role="defend",Name=point,Text="Fique por perto e afaste quem chegar. A barra precisa completar 90 segundos.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Escort(StageDefinition s,string id,int act,string name,string actor,string text,float x,float y,float gx,float gy)
        {
            Q(s,id,act,name,"Aperte [F] para chamar "+actor+" e acompanhe ate o destino. Se voce se afastar, a pessoa espera.","escort",1,false,"",0);
            s.Npcs.Add(new NpcDefinition {Id=id+".npc",Act=act,Role="escort",Name=actor,Text=text,QuestId=id,X=x,Y=y,GoalX=gx,GoalY=gy});
        }
        private static void Delivery(StageDefinition s,string id,int act,string name,int target,string actor,float x,float y,bool optional,string flag)
        {
            Q(s,id,act,name,"Pegue uma caixa com [F] e leve para "+actor+". [F] entrega; [G] apoia no chao para lutar. Leve uma por vez ("+target+" no total).","delivery",target,optional,flag,0);
            s.Npcs.Add(new NpcDefinition {Id=id+".receiver",Act=act,Role="delivery",Name=actor,Text="Traga uma caixa de cada vez. Chegou perto de mim? Aperte [F] para entregar.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Repair(StageDefinition s,string id,int act,string name,string[] points,float[,] positions)
        {
            Q(s,id,act,name,"Aproxime-se de cada alvo e segure [F] ou [E] por 2,5s para consertar. Sao "+points.Length+" reparos; solte para pausar.","repair",points.Length,false,"",0);
            for(int i=0;i<points.Length;i++)s.Npcs.Add(new NpcDefinition {Id=id+".fix."+(i+1),Act=act,Role="repair",Name=points[i],Text="Segure [F] ou [E] por 2,5 segundos para terminar o conserto.",QuestId=id,X=positions[i,0],Y=positions[i,1],GoalX=positions[i,0],GoalY=positions[i,1]});
        }
        private static void Circuit(StageDefinition s,string id,int act,string name,string[] points,float[,] positions,bool optional)
        {
            Q(s,id,act,name,"Passe pelos "+points.Length+" marcadores na ordem numerada. Basta se aproximar: nao precisa apertar [F]. O proximo numero aparece no mapa.","circuit",points.Length,optional,"",0);
            for(int i=0;i<points.Length;i++)Item(s,id+"."+(i+1),act,"checkpoint",(i+1)+" / "+points[i],id,positions[i,0],positions[i,1],false);
        }
        private static void Sequence(StageDefinition s,string id,int act,string name,float[,] positions)
        {
            Q(s,id,act,name,"Aperte [F] nos paineis nesta ordem: SOL, RAIO, LUA. Se errar, comece novamente pelo SOL.","sequence",3,false,"",0);
            Item(s,id+".sol",act,"switch0","SOL",id,positions[0,0],positions[0,1],false);
            Item(s,id+".raio",act,"switch2","RAIO",id,positions[1,0],positions[1,1],false);
            Item(s,id+".lua",act,"switch1","LUA",id,positions[2,0],positions[2,1],false);
        }
        private static void Rhythm(StageDefinition s,string id,int act,string name,string actor,float x,float y,bool optional)
        {
            Q(s,id,act,name,"Fale com "+actor+" usando [F]. Depois, aperte [F] ou ESPACO no centro da barra: acerte 8 das 12 batidas.","rhythm",8,optional,"",0);
            s.Npcs.Add(new NpcDefinition {Id=id+".player",Act=act,Role="rhythm",Name=actor,Text="Vou marcar doze batidas. Acerte oito. Se errar, a gente tenta de novo.",QuestId=id,X=x,Y=y,GoalX=x,GoalY=y});
        }
        private static void Block(StageDefinition s,float x,float y,float w,float h,string kind,string name)
        {s.Obstacles.Add(new ObstacleDefinition {X=x,Y=y,W=w,H=h,Kind=kind,Name=name});}
        private static void Hazard(StageDefinition s,float x,float y,float w,float h,string kind,string name)
        {s.Obstacles.Add(new ObstacleDefinition {X=x,Y=y,W=w,H=h,Kind=kind,Name=name,Solid=false});}
        private static void Basics(StageDefinition s,int stage)
        {
            Item(s,"water.a",1,"heal","Agua de coco","",90,180,false);Item(s,"water.b",2,"heal","Garrafa de agua","",1310,790,false);Item(s,"water.c",3,"heal","Agua da equipe","",720,870,false);
            Item(s,"repair.1a",1,"repair","Kit de reparo","",360,540,false);Item(s,"repair.1b",1,"repair","Fita e conectores","",520,620,false);
            Item(s,"repair.2a",2,"repair","Kit da equipe","",840,540,false);Item(s,"repair.2b",2,"repair","Conectores extras","",920,380,false);
            Item(s,"repair.3a",3,"repair","Kit do palco","",1180,600,false);Item(s,"repair.3b",3,"repair","Cabos de reserva","",1240,400,false);
            Q(s,"local.zine",1,"Fanzine escondido","Encontre o fanzine desta fase e aperte [F] para pegar.","collect",1,true,"",0);s.Quests[s.Quests.Count-1].Secret=true;
            Item(s,"local.zine.item",1,"zine","Fanzine #"+(stage+1),"local.zine",1320,110,true);
        }
        private static StageDefinition Masp()
        {
            StageDefinition s=Stage("01 / VAO LIVRE DO MASP","A van quebrou. O show nao pode esperar.","masp",Color.FromArgb(172,165,133),Color.FromArgb(235,203,81),"A van quebrou perto do MASP e os cases ficaram espalhados. Leve tudo a Dito enquanto a equipe organiza a saida para o Concreto e Distorcao.","Leve os cases a Dito, arrume o carrinho e acompanhe a carga ate a van.");
            s.Zones[0].Name="Praca e bancas";s.Zones[0].Kind="plaza";s.Zones[1].Name="Sob o vao livre";s.Zones[1].Kind="museum";s.Zones[2].Name="Jardim e ponto da van";s.Zones[2].Kind="garden";
            Block(s,240,250,200,80,"canteiro","Jardim baixo");Block(s,240,650,200,80,"canteiro","Canteiro da praca");
            Block(s,800,260,150,90,"canteiro","Arvores do passeio");Block(s,1040,650,180,70,"canteiro","Jardim da van");
            Block(s,600,130,120,90,"banca","Jornais e cartazes");Block(s,620,720,160,40,"banco","Banco do encontro");
            Delivery(s,"masp.cases",1,"Levar os quatro cases",4,"Dito da van",170,450,false,"");
            Item(s,"case.mic",1,"cargo","Case do microfone","masp.cases",220,170,false);Item(s,"case.guitar",1,"cargo","Case da guitarra","masp.cases",1040,180,false);Item(s,"case.pedal",1,"cargo","Case da pedaleira","masp.cases",1180,780,false);Item(s,"case.cables",1,"cargo","Case dos cabos","masp.cases",600,650,false);
            Hold(s,"masp.encontro",1,"Cuidar dos cases entregues","a mesa dos cases",380,480);
            Q(s,"masp.vinyl",1,"Os discos do Ze","Ache os tres discos marcados na praca e aperte [F] para pegar. Ze guarda um convite para quem ajudar.","collect",3,true,"masp.vinyl",0);
            Person(s,"ze",1,"Ze do vinil","A van me deu um susto e os discos cairam. Sao tres. Me ajuda? Depois te mostro um lugar bom para tocar.","",160,820);
            Item(s,"vinyl.a",1,"vinyl","Disco vermelho","masp.vinyl",150,780,true);Item(s,"vinyl.b",1,"vinyl","Disco azul","masp.vinyl",860,150,true);Item(s,"vinyl.c",1,"vinyl","Disco amarelo","masp.vinyl",1300,840,true);
            Q(s,"masp.equipe",2,"Combinar a proxima parada","Fale com Lia, Rafa e Luis usando [F]. Cada um precisa confirmar sua parte antes da saida.","interact",3,false,"",0);
            Person(s,"panfleteira",2,"Lia dos cartazes","Os panfletos estao na Galeria do Rock. Eu seguro a distribuicao enquanto voces buscam.","masp.equipe",640,380);
            Person(s,"fotografo",2,"Rafa da foto","Ja avisei o pessoal do centro. Vou acompanhar voces e registrar o show.","masp.equipe",840,630);
            Person(s,"motorista",2,"Luis do transporte","Dito consertou a mangueira e a van ja anda. Falta destravar a roda do carrinho e apertar a trava dos cases.","masp.equipe",1180,420);
            Repair(s,"masp.divulgacao",2,"Arrumar o carrinho da carga",new string[]{"Roda do carrinho","Trava dos cases"},new float[,]{{720,350},{900,600}});
            Rhythm(s,"masp.refrain",2,"Tocar com Nando", "Nando da lata",480,800,true);
            Escort(s,"masp.van",3,"Acompanhar Beto ate a van","Beto dos cases","Vou empurrar esse carrinho ate a van. Fica por perto para nao deixarem a carga para tras.",1040,480,1310,480);
            Delivery(s,"masp.partida",3,"Entregar o que falta na van",2,"Cris da carga",1220,520,false,"");
            Item(s,"masp.last.a",3,"cargo","Caixa de ferramentas","masp.partida",850,350,false);Item(s,"masp.last.b",3,"cargo","Caixa de suportes","masp.partida",1020,780,false);
            Basics(s,0);Story(s,0);return s;
        }
        private static StageDefinition Galeria()
        {
            StageDefinition s=Stage("02 / GALERIA DO ROCK","Os cartazes estao prontos. Falta levar.","galeria",Color.FromArgb(127,120,111),Color.FromArgb(238,184,89),"A banda passa na Galeria para buscar cartazes, camisetas e credenciais. Enquanto as lojas terminam os pedidos, a Trava-Som tenta atrapalhar as entregas.","Entregue os impressos, fale com os lojistas e confira a rota de saida.");
            s.Zones[0].Name="Lojas de vinil";s.Zones[0].Kind="recordshop";s.Zones[1].Name="Corredor das galerias";s.Zones[1].Kind="arcade";s.Zones[2].Name="Oficinas e terraco";s.Zones[2].Kind="rooftop";
            Block(s,220,160,170,90,"banca","Loja de discos");Block(s,220,700,170,90,"banca","Estamparia");Block(s,560,150,230,90,"banca","Balcao de fanzines");Block(s,560,700,230,90,"rack","Arquivo de capas");Block(s,960,160,200,90,"banca","Loja de instrumentos");Block(s,960,700,200,90,"banca","Oficina de camisetas");Block(s,470,350,48,190,"pillar","Pilar do corredor");Block(s,870,430,48,190,"pillar","Pilar da galeria");
            Delivery(s,"galeria.papeis",1,"Levar os pedidos a Mara",3,"Mara da embalagem",580,480,false,"");
            Item(s,"paper.a",1,"cargo","Caixa de panfletos","galeria.papeis",140,300,false);Item(s,"paper.b",1,"cargo","Caixa de camisetas","galeria.papeis",730,300,false);Item(s,"paper.c",1,"cargo","Caixa de credenciais","galeria.papeis",1240,280,false);
            Hold(s,"galeria.impressao",1,"Proteger a impressao","a mesa da impressora",420,480);
            Q(s,"galeria.zine",1,"As quatro edicoes do fanzine","Procure quatro fanzines e pegue com [F]. O editor agradece com um convite para uma noite no Madame.","collect",4,true,"galeria.zine",0);
            Item(s,"zine.a",1,"zine","Edicao de bandas","galeria.zine",140,840,true);Item(s,"zine.b",1,"zine","Edicao de fotografia","galeria.zine",380,350,true);Item(s,"zine.c",1,"zine","Edicao de cartazes","galeria.zine",830,110,true);Item(s,"zine.d",1,"zine","Edicao de poesia","galeria.zine",1260,820,true);
            Q(s,"galeria.contatos",2,"Confirmar as encomendas","Fale com Vera e Tonho usando [F] para confirmar o endereco do deposito e da oficina.","interact",2,false,"",0);
            Person(s,"lojista.a",2,"Vera dos discos","O amplificador esta no deposito da Republica. Nina precisa falar com a manutencao antes de retirar.","galeria.contatos",650,390);
            Person(s,"lojista.b",2,"Tonho das estampas","A oficina ficou de trocar os conectores. Levem a nota: o sujeito do balcao vive cobrando de novo.","galeria.contatos",1120,610);
            Q(s,"galeria.corredor",2,"Abrir caminho para as lojas","Afaste seis integrantes da Trava-Som. Use clique esquerdo para tocar e [R] para romper a guarda.","kill",6,false,"",0);
            Circuit(s,"galeria.rota",3,"Conferir o caminho da carga",new string[]{"Loja de camisetas","Corredor dos fundos","Porta de carga"},new float[,]{{1090,370},{1240,600},{1300,760}},false);
            Escort(s,"galeria.entrega",3,"Acompanhar Joana ate a saida","Joana da entrega","Os panfletos estao nesse carrinho. Vamos pela porta de carga, sem cortar as lojas.",980,480,1320,480);
            Repair(s,"galeria.carga",3,"Arrumar os carrinhos",new string[]{"Roda do carrinho vermelho","Trava do carrinho azul"},new float[,]{{1080,560},{1260,360}});
            Basics(s,1);Story(s,1);return s;
        }
        private static StageDefinition Metro()
        {
            StageDefinition s=Stage("03 / ESTACAO REPUBLICA","O amplificador da apresentacao precisa seguir viagem.","metro",Color.FromArgb(139,169,156),Color.FromArgb(76,185,181),"O amplificador usado numa apresentacao cultural ficou no deposito da estacao. Nina vai busca-lo junto com o painel e os cabos da equipe.","Conserte o equipamento de audio, acompanhe Nina e entregue o amplificador ao carregador.");
            s.Zones.Clear();Zone(s,"Saguao de acesso","concourse",24,24,1392,288);Zone(s,"Passarela de manutencao","service",24,312,1392,336);Zone(s,"Plataforma e deposito","platform",24,648,1392,288);
            Block(s,200,360,160,120,"rack","Armario de ferramentas");Block(s,1050,380,160,120,"rack","Quadro de manutencao");Block(s,500,150,70,180,"pillar","Pilar do saguao");Block(s,800,650,70,180,"pillar","Pilar da plataforma");Block(s,260,170,130,30,"turnstile","Catracas");Block(s,1100,700,140,30,"turnstile","Portao do deposito");
            Hazard(s,480,450,510,34,"track","Passarela em manutencao");
            Sequence(s,"metro.energia",1,"Ligar o painel de audio",new float[,]{{160,250},{1260,260},{720,180}});
            Repair(s,"metro.teste",1,"Consertar os cabos da apresentacao",new string[]{"Conector do painel de audio","Cabo da fonte"},new float[,]{{580,550},{720,350}});
            Circuit(s,"metro.memoria",1,"Aprender o caminho do deposito",new string[]{"Mapa no saguao","Plataforma","Portao do deposito"},new float[,]{{120,100},{720,850},{1320,180}},true);
            Escort(s,"metro.nina",2,"Acompanhar Nina ao deposito","Nina","Se eu parar, e porque voce ficou longe. Vem pelo corredor de baixo: a passarela do meio esta em manutencao.",150,570,1130,570);
            Q(s,"metro.retirada",2,"Pegar a autorizacao","Fale com Mara e Gil usando [F]. Os dois precisam conferir o nome da banda para liberar a carga.","interact",2,false,"",0);
            Person(s,"metro.handoff.a",2,"Mara da manutencao","Nina esta na lista. Vou assinar a retirada do amplificador.","metro.retirada",1180,630);
            Person(s,"metro.handoff.b",2,"Gil do deposito","A fonte vai junto. Diga ao carregador para conferir os dois volumes.","metro.retirada",1250,210);
            Delivery(s,"metro.amp",3,"Entregar amplificador e fonte",2,"Otavio da carga",1220,620,false,"");
            Item(s,"metro.amp.item",3,"cargo","Case do amplificador","metro.amp",320,780,false);Item(s,"metro.fonte",3,"cargo","Caixa da fonte","metro.amp",950,760,false);
            Q(s,"metro.confirmacao",3,"Conferir a retirada","Fale com Sonia [F] depois de buscar os volumes para confirmar o destino da carga.","interact",1,false,"",0);
            Person(s,"metro.porter",3,"Sonia do deposito","O carregador leva tudo ate a rua. Voces seguem para Santa Ifigenia para buscar os conectores.","metro.confirmacao",1300,540);
            Hold(s,"metro.embarque",3,"Proteger a area de retirada","a carga da manutencao",1180,800);
            Basics(s,2);Story(s,2);return s;
        }
        private static StageDefinition Oficina()
        {
            StageDefinition s=Stage("04 / SANTA IFIGENIA","Peca paga nao se cobra duas vezes.","workshop",Color.FromArgb(100,116,113),Color.FromArgb(76,205,211),"A banda pagou pelo conserto dos cabos, mas o tecnico contratado pela Trava-Som reteve as pecas. Nina vai provar o pagamento e recuperar o material.","Leve as pecas ao balcao, teste os canais e recupere a nota com o Rei do Chiado.");s.BossId=0;
            s.Zones[0].Name="Balcao das pecas";s.Zones[0].Kind="market";s.Zones[1].Name="Oficina de reparos";s.Zones[1].Kind="workshop";s.Zones[2].Name="Bancada do Chiado";s.Zones[2].Kind="store";
            Block(s,200,180,210,90,"banca","Pecas e conectores");Block(s,200,690,210,90,"rack","Instrumentos aguardando reparo");Block(s,600,140,220,100,"rack","Estoque de componentes");Block(s,600,720,220,100,"banca","Bancada de solda");Block(s,1040,250,160,80,"monitor","Retornos de teste");Block(s,1040,640,160,80,"monitor","Caixas de teste");
            Hazard(s,700,450,140,35,"short","Cabo desencapado");
            Delivery(s,"oficina.pecas",1,"Levar as pecas a Nina",3,"Nina da bancada",460,560,false,"");
            Item(s,"oficina.fuse",1,"cargo","Caixa de fusiveis","oficina.pecas",160,120,false);Item(s,"oficina.plug",1,"cargo","Caixa de conectores","oficina.pecas",850,280,false);Item(s,"oficina.cord",1,"cargo","Caixa de cabos","oficina.pecas",900,800,false);
            Repair(s,"oficina.bancada",1,"Arrumar a bancada de teste",new string[]{"Tomada de teste","Cabo do multimetro"},new float[,]{{460,480},{540,340}});
            Q(s,"oficina.rapida",1,"Ajudar os outros musicos","Pegue os tres pedidos com [F] antes de acabar o prazo de 95s do ato.","timed",3,true,"",95);
            Item(s,"repair.a",1,"case","Pedal reparado","oficina.rapida",180,460,false);Item(s,"repair.b",1,"case","Cabo do violao","oficina.rapida",700,600,false);Item(s,"repair.c",1,"case","Fonte pequena","oficina.rapida",1240,800,false);
            Sequence(s,"oficina.teste",2,"Testar os tres canais",new float[,]{{480,240},{900,660},{780,420}});
            Hold(s,"oficina.patch",2,"Proteger a mesa de teste","a mesa da Nina",820,550);
            Q(s,"oficina.boss",3,"Vencer o Rei do Chiado","Desvie das marcas no chao e ataque quando ele baixar a guarda. O confronto tem tres etapas.","boss",1,false,"",0);
            Q(s,"oficina.nota",3,"Pegar a nota de retirada","Pegue a nota no balcao de carga com [F]. Ela comprova que o equipamento foi liberado.","collect",1,false,"",0);
            Item(s,"oficina.invoice",3,"map","Nota de retirada","oficina.nota",1270,770,false);
            Basics(s,3);Story(s,3);return s;
        }
        private static StageDefinition Augusta()
        {
            StageDefinition s=Stage("05 / HANGAR 110 - BOM RETIRO","Uma lista trocada na porta.","augusta",Color.FromArgb(59,55,51),Color.FromArgb(242,98,73),"A equipe vai ao Hangar 110 para conferir o equipamento emprestado. Cesar, contratado da Trava-Som, alterou a lista e tenta impedir Nina de entrar.","Conserte a mesa, acompanhe Nina aos bastidores e recupere as credenciais com Cesar.");s.BossId=1;
            s.Zones[0].Name="Saguao e bilheteria";s.Zones[0].Kind="foyer";s.Zones[1].Name="Pista do Hangar";s.Zones[1].Kind="dancefloor";s.Zones[2].Name="Bastidores do Hangar";s.Zones[2].Kind="backstage";
            Block(s,200,140,170,85,"bar","Balcao do clube");Block(s,220,700,180,70,"sofa","Sofa da entrada");Block(s,510,200,50,95,"speaker","Caixa da pista");Block(s,850,680,50,95,"speaker","Caixa lateral");Block(s,1010,160,190,65,"mixer","Mesa de som");Block(s,1100,700,120,70,"rack","Estoque dos bastidores");
            Hazard(s,600,300,18,320,"cable","Cabo da pista");Hazard(s,950,270,18,340,"cable","Cabo dos bastidores");
            Sequence(s,"augusta.patch",1,"Conferir a ordem dos canais",new float[,]{{180,300},{1260,250},{740,220}});
            Repair(s,"augusta.passagem",1,"Consertar a mesa de som",new string[]{"Conector da mesa","Retorno do palco"},new float[,]{{440,480},{780,650}});
            Escort(s,"augusta.nina",2,"Acompanhar Nina aos bastidores","Nina","Eu levo os papeis e voce fica de olho nos cases. Aqueles cabos marcados estao em curto; vamos com calma.",170,480,1190,480);
            Hold(s,"augusta.credenciais",2,"Proteger a conferencia","a mesa das credenciais",1120,570);
            Q(s,"augusta.invite",2,"Pegar o convite com Lia","Converse com Lia na entrada usando [F]. Ela explica como abrir a porta roxa e chegar ao Madame Sata.","interact",1,true,"augusta.invite",0);
            Person(s,"lia.roxa",2,"Lia do correio","Ze falou dos discos, e o editor falou dos fanzines. Se voce ajudou os dois, este convite completa a lista da porta roxa.","augusta.invite",320,820);
            Item(s,"augusta.purple",1,"purple-door","Porta roxa","",1380,180,true);
            Q(s,"augusta.boss",3,"Recuperar a lista com Cesar","Cesar protege a frente com a prancheta. Desvie da investida e ataque pelo lado quando ele parar.","boss",1,false,"",0);
            Delivery(s,"augusta.pulseiras",3,"Entregar as credenciais da equipe",2,"Paula da conferência",1240,520,false,"");
            Item(s,"wrist.a",3,"cargo","Caixa de credenciais da tecnica","augusta.pulseiras",1260,360,false);Item(s,"wrist.b",3,"cargo","Caixa de credenciais da banda","augusta.pulseiras",1260,840,false);
            Basics(s,4);Story(s,4);return s;
        }
        private static StageDefinition Garagem()
        {
            StageDefinition s=Stage("06 / BIXIGA - GARAGEM 013","Um ultimo ensaio antes do Concreto e Distorcao.","garage",Color.FromArgb(127,85,59),Color.FromArgb(239,168,90),"Com o equipamento liberado, a banda se encontra na garagem de um amigo. Bia quer ouvir o baixo; Duda quer acertar a entrada. Ainda da tempo de ensaiar.","Converse com a banda, conserte os equipamentos e termine o ensaio no ritmo certo.");
            s.Zones[0].Name="Patio da garagem";s.Zones[0].Kind="courtyard";s.Zones[1].Name="Sala do ensaio";s.Zones[1].Kind="rehearsal";s.Zones[2].Name="Oficina e carga";s.Zones[2].Kind="garage";
            Block(s,230,220,160,70,"sofa","Sofa dos amigos");Block(s,230,690,140,70,"rack","Pecas antigas");Block(s,650,180,160,80,"amp","Amplificador do ensaio");Block(s,640,690,180,80,"mixer","Mesa da banda");Block(s,1050,220,180,70,"rack","Instrumentos");Block(s,1070,690,130,80,"crate","Cases de transporte");
            Hazard(s,520,450,220,18,"cable","Extensao do ensaio");
            Q(s,"garage.banda",1,"Combinar o ensaio","Fale com Bia e Duda usando [F]. As duas precisam confirmar o teste antes da banda sair.","interact",2,false,"",0);
            Person(s,"bia",1,"Bia do baixo","No Hangar o retorno estava baixo. Primeiro a gente se escuta, depois aumenta o volume.","garage.banda",400,350);
            Person(s,"duda",1,"Duda da bateria","Minha entrada vem depois de quatro tempos. No ensaio ninguem precisa adivinhar.","garage.banda",1040,620);
            Repair(s,"garage.montagem",1,"Consertar o equipamento do ensaio",new string[]{"Cabo do amplificador","Fonte da pedaleira"},new float[,]{{720,370},{970,390}});
            Circuit(s,"garage.kit",2,"Conferir o kit de estrada",new string[]{"Palhetas","Baquetas extras","Fita e etiquetas","Bateria de pedal"},new float[,]{{130,820},{420,120},{930,820},{1270,340}},false);
            Sequence(s,"garage.retorno",2,"Testar os retornos na ordem",new float[,]{{850,280},{1100,460},{780,760}});
            Delivery(s,"garage.memoria",2,"Guardar as caixas de fotos e fitas",2,"Malu do arquivo",250,820,true,"");
            Item(s,"garage.photo",2,"cargo","Caixa de fotos do primeiro ensaio","garage.memoria",460,840,true);Item(s,"garage.tape.old",2,"cargo","Caixa de fitas demo","garage.memoria",1280,840,true);
            Q(s,"garage.saida",3,"Conferir a saida da garagem","Fale com Nina, Dito e Lia usando [F]. Confirme os cabos, o transporte e as credenciais.","interact",3,false,"",0);
            Person(s,"garage.nina",3,"Nina","Cabos testados e conectores firmes. Se faltar alguma coisa no palco, nao foi por falta de aviso.","garage.saida",1010,380);
            Person(s,"garage.dito",3,"Dito","Ja fiz a conta: entra tudo na van e ainda sobra banco para quem vai tocar.","garage.saida",1300,550);
            Person(s,"garage.lia",3,"Lia","As credenciais estao comigo. Agora vamos chegar antes do publico.","garage.saida",1150,840);
            Rhythm(s,"garage.bis",3,"Acertar o final da musica","Nando",500,820,false);
            Basics(s,5);Story(s,5);return s;
        }
        private static StageDefinition Vale()
        {
            StageDefinition s=Stage("07 / VALE DO ANHANGABAU","Chegou a hora de montar o festival.","vale",Color.FromArgb(100,129,112),Color.FromArgb(214,205,107),"A estrutura do Concreto e Distorcao esta pronta para receber as bandas. Leve a carga ao ponto certo e ajude a abrir o caminho da montagem.","Entregue os cases, acompanhe Dito e libere os equipamentos da entrada.");
            s.Zones[0].Name="Jardins do vale";s.Zones[0].Kind="garden";s.Zones[1].Name="Patio de montagem";s.Zones[1].Kind="loading";s.Zones[2].Name="Acesso ao palco";s.Zones[2].Kind="stageyard";
            Block(s,230,180,200,80,"canteiro","Jardim do vale");Block(s,230,710,180,70,"canteiro","Bancos e sombra");Block(s,620,160,160,85,"crate","Carga do festival");Block(s,650,720,170,75,"crate","Caixas identificadas");Block(s,1030,250,160,60,"tower","Torre de montagem");Block(s,1030,650,160,60,"monitor","Retornos em espera");
            Delivery(s,"vale.carga",1,"Entregar os cases na montagem",4,"Beto da montagem",510,480,false,"");
            Item(s,"vale.case.a",1,"cargo","Cases da bateria","vale.carga",160,300,false);Item(s,"vale.case.b",1,"cargo","Cases das guitarras","vale.carga",530,620,false);Item(s,"vale.case.c",1,"cargo","Case do baixo","vale.carga",920,180,false);Item(s,"vale.case.d",1,"cargo","Caixa da tecnica","vale.carga",1240,780,false);
            Hold(s,"vale.recebimento",1,"Proteger a carga na entrada","a carga recebida",420,480);
            Escort(s,"vale.equipe",2,"Acompanhar Dito pela montagem","Dito","O carrinho vai pelo meio. Se voce cortar caminho, eu paro aqui para nao perder a equipe.",160,480,1200,480);
            Repair(s,"vale.rampa",2,"Destravar os cases da rampa",new string[]{"Roda do case grande","Trava do case pequeno"},new float[,]{{580,350},{1200,620}});
            Q(s,"vale.ajuda",2,"Buscar o que a outra banda perdeu","Pegue os tres objetos com [F] antes do prazo de 100s deste ato. Eles pertencem a banda que toca depois.","timed",3,true,"",100);
            Item(s,"vale.help.a",2,"case","Cabo da outra banda","vale.ajuda",380,850,false);Item(s,"vale.help.b",2,"case","Suporte de microfone","vale.ajuda",830,320,false);Item(s,"vale.help.c",2,"case","Caixa de palhetas","vale.ajuda",1320,840,false);
            Q(s,"vale.check",3,"Confirmar luz, som e acesso","Fale com Rafa, Nina e Lia usando [F]. Cada um confirma uma parte da entrada da banda.","interact",3,false,"",0);
            Person(s,"vale.luz",3,"Rafa da luz","Os cabos de luz passam pela lateral. No palco, olhe as marcas antes de atravessar.","vale.check",980,370);
            Person(s,"vale.som",3,"Nina","Sumiu o mapa dos canais de som. Vi o Valter com a folha perto da mesa. Ele contratou a Trava-Som.","vale.check",1260,440);
            Person(s,"vale.stage",3,"Lia do palco","Eu resolvo o acesso. Voces recuperam os papeis e entram juntos, combinado?","vale.check",1280,810);
            Repair(s,"vale.pronto",3,"Arrumar o acesso ao palco",new string[]{"Conector da entrada","Cabo do retorno lateral"},new float[,]{{1180,500},{950,720}});
            Basics(s,6);Story(s,6);return s;
        }
        private static StageDefinition Festival()
        {
            StageDefinition s=Stage("08 / CONCRETO E DISTORCAO","O publico chegou. A banda tambem.","festival",Color.FromArgb(39,35,57),Color.FromArgb(245,183,92),"O publico espera em frente ao palco. Nina precisa testar os canais, mas Valter tomou a mesa e escondeu o mapa dos canais. Ninguem vai embora sem ouvir a banda.","Conserte o som, teste os retornos, enfrente Valter e toque o bis.");s.BossId=2;s.Reward="Concreto e Distorcao concluido. Voce pode repetir os capitulos.";
            s.Zones[0].Name="Bastidores do festival";s.Zones[0].Kind="backstage";s.Zones[1].Name="Palco principal";s.Zones[1].Kind="deck";s.Zones[2].Name="Frente de palco";s.Zones[2].Kind="audience";
            Block(s,230,210,70,110,"rack","Racks dos bastidores");Block(s,230,650,70,110,"rack","Cases da banda");Block(s,580,210,70,75,"monitor","Monitor de voz");Block(s,580,660,70,75,"monitor","Monitor do baixo");Block(s,1120,180,55,110,"tower","Torre da luz");Block(s,1120,690,55,110,"tower","Torre lateral");
            Sequence(s,"festival.power",1,"Ligar os circuitos do palco",new float[,]{{160,180},{1280,780},{760,150}});
            Repair(s,"festival.pa",1,"Consertar o som principal",new string[]{"Conector da caixa principal","Cabo da mesa"},new float[,]{{450,480},{820,340}});
            Circuit(s,"festival.patch",2,"Testar os quatro retornos",new string[]{"Voz","Baixo","Guitarra","Bateria"},new float[,]{{380,300},{430,800},{850,250},{1240,830}},false);
            Hold(s,"festival.monitor",2,"Proteger os retornos","a mesa de retornos",860,480);
            Circuit(s,"festival.publico",2,"Ouvir o som da plateia",new string[]{"Lateral esquerda","Centro da plateia","Lateral direita"},new float[,]{{720,870},{1320,650},{1320,300}},true);
            Q(s,"festival.boss",3,"Tirar Valter da mesa","Desvie dos ataques marcados e venca as tres etapas do Maestro do Silencio. Use [R] para abrir espaco.","boss",1,false,"",0);
            Q(s,"festival.bis",3,"Tocar o bis do Papito","Depois do chefe, aperte [F] ou ESPACO quando a marca passar no centro. Acerte 8 das 12 batidas.","rhythm",8,false,"",0);
            Basics(s,7);Story(s,7);return s;
        }
        private static StageDefinition Madame()
        {
            StageDefinition s=Stage("EXTRA / MADAME SATA","O show acabou, mas a noite continua.","madame",Color.FromArgb(47,31,55),Color.FromArgb(177,109,211),"O convite de Lia leva a banda ao Madame Sata depois do festival. Jo reservou o salao para um show pequeno. Ela so precisa de ajuda para terminar a montagem.","Conserte a mesa, leve os cartazes a Jo e toque com a banda no salao.");s.Reward="Show secreto concluido. Madame Sata continua no mapa.";
            s.Zones[0].Name="Saguao do casarao";s.Zones[0].Kind="foyer";s.Zones[1].Name="Salao do Madame";s.Zones[1].Kind="salon";s.Zones[2].Name="Porao e palco secreto";s.Zones[2].Kind="cellar";
            Block(s,220,200,150,90,"sofa","Sofa da entrada");Block(s,220,690,160,80,"banca","Arquivo de cartazes");Block(s,590,150,80,180,"pillar","Coluna do salao");Block(s,800,650,80,180,"pillar","Coluna do casarao");Block(s,1040,180,180,70,"bar","Balcao do salao");Block(s,1080,700,80,90,"speaker","Caixa do palco secreto");
            Circuit(s,"madame.portas",1,"Encontrar o caminho do salao",new string[]{"Foyer","Escada","Porta do salao"},new float[,]{{150,130},{740,380},{1270,820}},false);
            Repair(s,"madame.acolhida",1,"Consertar a mesa do salao",new string[]{"Tomada da mesa","Cabo do microfone"},new float[,]{{440,480},{660,560}});
            Delivery(s,"madame.arquivo",2,"Levar os cartazes para Jo",4,"Jo da montagem",980,570,false,"");
            Item(s,"madame.z.a",2,"cargo","Cartaz do show de domingo","madame.arquivo",140,820,false);Item(s,"madame.z.b",2,"cargo","Cartaz da noite de bandas","madame.arquivo",480,180,false);Item(s,"madame.z.c",2,"cargo","Cartaz do porao","madame.arquivo",940,850,false);Item(s,"madame.z.d",2,"cargo","Cartaz do show secreto","madame.arquivo",1300,300,false);
            Sequence(s,"madame.restauro",2,"Ligar a luz do salao",new float[,]{{900,350},{1180,640},{700,800}});
            Q(s,"madame.amigos",2,"Conversar antes do show","Fale com Lia e Rui usando [F]. Eles ficaram esperando a banda depois do festival.","interact",2,true,"",0);
            Person(s,"madame.foto",2,"Lia da foto","A foto do festival ficou boa. Depois do show eu tiro outra com todo mundo junto.","madame.amigos",480,800);
            Person(s,"madame.poeta",2,"Rui do caderno","Eu vim pelo baixo e fiquei pela bateria. Pode tocar alto, mas deixa a conversa para depois da musica.","madame.amigos",1260,620);
            Q(s,"madame.palco",3,"Confirmar o show pequeno","Fale com Jo, Nina e Bia usando [F]. Confirme a luz, o som e a entrada da banda.","interact",3,false,"",0);
            Person(s,"madame.luz",3,"Jo da luz","Luz pronta. Nao vai ter fila de entrada nem disputa de horario: e so entrar e tocar.","madame.palco",1000,360);
            Person(s,"madame.som",3,"Nina","Microfone testado. Dessa vez os cabos ficaram onde a gente deixou.","madame.palco",1240,480);
            Person(s,"madame.banda",3,"Bia","A gente carregou case o dia inteiro. Agora eu quero tocar mais uma.","madame.palco",1180,830);
            Rhythm(s,"madame.bis",3,"Tocar no salao do Madame","Duda",740,860,false);
            Basics(s,8);Story(s,8);return s;
        }
        private static void Story(StageDefinition s,int chapter)
        {
            if(chapter==0)
            {
                s.WaitReasons=new string[]{"Dito ainda esta prendendo os cases na van.","Lia ainda esta conferindo os contatos da equipe.","Cris ainda esta fechando a carga da van."};
                Scene(s,0,"SAO PAULO, 2001","Narrador","wide","Fim da tarde. O Concreto e Distorcao abre hoje no centro. A banda cruza a Paulista quando a van de Dito para de vez.","Avenida Paulista");
                Scene(s,0,"O MOTOR PAROU","Dito","travel","Os cases estao inteiros, mas alguns cairam na calcada. Traga um por vez. Se apertar, apoie no chao com [G] e abra caminho.","MASP / van");
                Scene(s,0,"VAMOS BUSCAR","Supla","detail","Nina, confere os cabos. Eu junto os cases. A gente nao vai cancelar o show por causa dessa van!","MASP / cases na praca");
                Scene(s,2,"PROXIMA PARADA","Lia","duo","Os panfletos estao na Galeria do Rock. Fala com o Rafa e com o Luis antes de sair: cada um precisa saber para onde vai.","MASP / mesa de cartazes");
                Scene(s,2,"ANTES DE LEVAR","Luis","detail","A van voltou a funcionar. Arruma a roda do carrinho e a trava dos cases para ninguem derrubar a carga no caminho.","MASP / carrinho de carga");
                Scene(s,3,"EU LEVO O CARRINHO","Beto","medium","Os cases grandes vao comigo. Fica perto ate a van. Nao quero deixar uma guitarra sozinha no meio da praca.","MASP / ponto de carga");
                Scene(s,3,"SO FALTAM DUAS CAIXAS","Cris","close","Ferramentas e suportes ficaram para tras. Me entrega as duas caixas e eu termino de fechar a carga.","MASP / lateral da van");
                Scene(s,4,"CARGA FECHADA","Dito","travel","Pronto. Eu levo os instrumentos. Voces passam na Galeria e pegam o material que a Lia encomendou.","Paulista / saida da van");
                Scene(s,4,"A GENTE SE ENCONTRA LA","Supla","band","Case salvo, banda inteira. Agora vamos buscar esses cartazes antes que o pessoal ache que nao vai ter show!","Paulista / caminho para o centro");
            }
            else if(chapter==1)
            {
                s.WaitReasons=new string[]{"A impressao das credenciais ainda esta terminando.","Tonho ainda esta conferindo as notas das encomendas.","Mara ainda esta prendendo as caixas no carrinho."};
                Scene(s,0,"A GALERIA AINDA ESTA ABERTA","Narrador","wide","Na Galeria do Rock, os pedidos da banda estao divididos entre tres lojas. Mara espera no corredor para embalar tudo junto.","Centro / Galeria do Rock");
                Scene(s,0,"UMA CAIXA DE CADA VEZ","Mara","medium","Panfletos, camisetas e credenciais. Me traz as tres caixas com cuidado. Nao adianta chegar com a guitarra e esquecer o nome na porta.","Galeria / mesa de embalagem");
                Scene(s,0,"QUEM ESTA ATRAPALHANDO?","Lia","duo","Aqueles sujeitos vieram com a Trava-Som. Estao passando na frente dos pedidos para atrasar a nossa entrega.","Galeria / corredor de lojas");
                Scene(s,2,"A NOTA ESTA COMIGO","Tonho","detail","Guardei a nota dos conectores. Na oficina, confiram o que foi pago antes de aceitar outra cobranca.","Galeria / estamparia");
                Scene(s,2,"ABRE O CORREDOR","Supla","medium","As lojas precisam trabalhar. Vamos tirar essa turma do caminho, sem quebrar a mercadoria dos outros.","Galeria / corredor central");
                Scene(s,3,"CONFERIR A SAIDA","Joana","travel","O carrinho passa pela porta dos fundos. Marca o caminho, conserta as duas rodas e vem comigo ate a carga.","Galeria / carrinhos de entrega");
                Scene(s,3,"UM ASSUNTO A MAIS","Vera","close","O amplificador esta no deposito da Republica. Nina conhece a pessoa que vai liberar a retirada.","Galeria / balcao de discos");
                Scene(s,4,"OS PEDIDOS ESTAO CERTOS","Mara","detail","Tres caixas, tudo embalado. As credenciais ficam com a Lia. O resto pode seguir na van.","Galeria / porta de carga");
                Scene(s,4,"AGORA E COM A NINA","Supla","travel","Valeu, pessoal! Vamos buscar esse amplificador e terminar o que falta. Hoje a cidade vai ouvir a banda inteira.","Centro / caminho para a Republica");
            }
            else if(chapter==2)
            {
                s.WaitReasons=new string[]{"Nina ainda esta testando o painel de audio.","Gil ainda esta conferindo a autorizacao da retirada.","O carregador ainda esta prendendo o amplificador no carrinho."};
                Scene(s,0,"O AMPLIFICADOR ESTA NO DEPOSITO","Nina","wide","O amplificador foi usado numa apresentacao cultural aqui na estacao. A equipe guardou tudo no deposito. Vou conferir os papeis para levar os dois volumes.","Estacao Republica / saguao");
                Scene(s,0,"OS CABOS DA APRESENTACAO","Mara","detail","O painel foi guardado com o amplificador. Sao os cabos da apresentacao da equipe. Confiram os conectores antes de ligar os canais.","Republica / equipamento de audio");
                Scene(s,0,"PELO CORREDOR DE BAIXO","Nina","travel","A faixa do meio esta em manutencao. Vamos pelo corredor inferior. Se voce ficar longe, eu espero.","Republica / acesso ao deposito");
                Scene(s,2,"NOME CONFERIDO","Mara","close","Nina, sua autorizacao esta certa. Gil ainda precisa conferir a retirada. Encontra com ele no outro lado do saguao.","Republica / posto da manutencao");
                Scene(s,2,"NAO ESQUECA A FONTE","Gil","detail","O amplificador e uma caixa; a fonte e outra. Sem a fonte, nem o melhor guitarrista faz esse equipamento ligar.","Republica / guiche do deposito");
                Scene(s,3,"DOIS VOLUMES PARA OTAVIO","Sonia","medium","Otavio recebe tudo no ponto de carga. Levem uma caixa por vez. Depois eu confiro a saida no papel.","Republica / plataforma de servico");
                Scene(s,3,"CUIDADO NA RETIRADA","Otavio","duo","Deixa os volumes comigo e mantem a area livre. Ninguem quer um amplificador tombando no caminho.","Republica / carga do deposito");
                Scene(s,4,"A RETIRADA FOI REGISTRADA","Sonia","detail","Equipamento e fonte liberados. A van espera na rua. A proxima parada e a oficina dos conectores.","Republica / saida de servico");
                Scene(s,4,"AGORA TEM AMPLIFICADOR","Supla","band","Microfone, guitarra e amplificador. Ja temos quase tudo. Falta buscar o conserto que a gente pagou.","Centro / trajeto para Santa Ifigenia");
            }
            else if(chapter==3)
            {
                s.WaitReasons=new string[]{"Nina ainda esta conferindo os componentes recebidos.","A mesa ainda esta terminando o teste de ruido.","Nina ainda esta conferindo a nota para liberar a carga."};
                Scene(s,0,"CONSERTO PAGO","Nina","wide","A nota da Galeria mostra que os conectores ja foram pagos. Sergio, o tecnico da Trava-Som, quer cobrar tudo outra vez.","Santa Ifigenia / oficina");
                Scene(s,0,"A CAIXA ESTA ALI","Supla","detail","Os componentes estao na bancada. Eu levo as caixas. Voce confere e separa o que e da banda.","Oficina / estoque de pecas");
                Scene(s,0,"O REI DO CHIADO","Sergio","boss","Sem passar pelo meu teste, nada sai. Pode trazer o papel que quiser: hoje quem manda nos retornos sou eu.","Oficina / bancada do tecnico");
                Scene(s,2,"TESTE DE VERDADE","Nina","duo","A bancada voltou a funcionar. Agora liga os tres canais na ordem. Eu preciso ouvir o teste sem essa turma cercando a mesa.","Oficina / mesa da Nina");
                Scene(s,2,"NAO CHEGA MAIS PERTO","Sergio","close","Querem levar as pecas e me deixar sem contrato? Entao vamos ver quem aguenta ficar na frente dessas caixas.","Oficina / retornos de teste");
                Scene(s,3,"OLHA A MARCA NO CHAO","Nina","detail","Ele carrega o retorno antes de disparar. Sai da marca, espera a abertura e toca. Nao tenta atravessar o golpe.","Oficina / corredor dos amplificadores");
                Scene(s,3,"A NOTA VAI JUNTO","Supla","boss","A gente veio buscar o que pagou. Depois dessa, a nota vai ficar bem em cima do case para ninguem esquecer.","Oficina / bancada principal");
                Scene(s,4,"EQUIPAMENTO LIBERADO","Nina","detail","As pecas estao certas e a nota esta assinada. Sergio nao tem mais o que reter. Vamos conferir o material no Hangar.","Santa Ifigenia / balcao de carga");
                Scene(s,4,"SEM MAIS COBRANCA","Supla","travel","Guarda essa nota, Nina. Se aparecer outro Rei do Chiado, voce mostra o papel e eu mostro a guitarra.","Santa Ifigenia / saida da oficina");
            }
            else if(chapter==4)
            {
                s.WaitReasons=new string[]{"O tecnico ainda esta conferindo os canais da mesa.","Paula ainda esta corrigindo os nomes na lista.","A equipe ainda esta recolhendo o equipamento emprestado."};
                Scene(s,0,"BOM RETIRO, ANTES DO SHOW","Narrador","wide","A banda chega ao Hangar 110 para conferir o equipamento emprestado. Na entrada, a lista nao bate com os comprovantes de Nina.","Bom Retiro / Hangar 110");
                Scene(s,0,"ESSE PAPEL FOI TROCADO","Nina","detail","Tenho a confirmacao e os nomes da equipe. Cesar veio com a Trava-Som e colocou outra folha em cima da lista certa.","Hangar 110 / conferencia de acesso");
                Scene(s,0,"PRIMEIRO, A MESA","Supla","medium","Vamos deixar o som pronto e resolver os nomes. Quem esta esperando para trabalhar nao tem culpa dessa confusao.","Hangar 110 / mesa de som");
                Scene(s,2,"VEM COMIGO","Nina","travel","Levo os comprovantes aos bastidores. Fica perto e cuidado com os cabos sinalizados. A equipe precisa entrar junta.","Hangar 110 / corredor central");
                Scene(s,2,"UM CONVITE DEPOIS DO SHOW","Lia","close","Ze comentou dos discos e o editor dos fanzines. Se voce ajudou os dois, meu convite completa o acesso da porta roxa.","Hangar 110 / entrada");
                Scene(s,3,"CESAR NAO LARGA A LISTA","Paula","duo","Os nomes ja foram conferidos. Falta Cesar devolver a folha e as caixas de credenciais. Ele esta nos bastidores.","Hangar 110 / mesa das credenciais");
                Scene(s,3,"OLHA O TAMANHO DA PRANCHETA","Supla","boss","Ele fecha a frente inteira. Vou sair da investida e entrar pelo lado. Ninguem vai ficar para fora por causa desse papel.","Hangar 110 / bastidores");
                Scene(s,4,"A EQUIPE TODA ENTROU","Paula","detail","Credenciais conferidas. A lista original voltou para a mesa. O equipamento da banda esta liberado.","Hangar 110 / acesso de carga");
                Scene(s,4,"ULTIMO ENSAIO","Nina","band","Vamos para a garagem no Bixiga. Depois de tanto carregar e consertar, ainda precisamos tocar juntos antes do festival.","Bom Retiro / van da banda");
            }
            else if(chapter==5)
            {
                s.WaitReasons=new string[]{"Bia e Duda ainda estao afinando os instrumentos.","Nina ainda esta testando os retornos.","Dito ainda esta prendendo os cases da viagem."};
                Scene(s,0,"UMA GARAGEM EMPRESTADA","Narrador","wide","No Bixiga, a garagem de um amigo vira sala de ensaio. Tem sofa, cabo pelo chao e pouco tempo para acertar a ultima musica.","Bixiga / Garagem 013");
                Scene(s,0,"QUERO OUVIR O BAIXO","Bia","close","No teste anterior eu ouvi todo mundo, menos eu. Antes de aumentar o volume, vamos acertar esse retorno.","Garagem / amplificador do baixo");
                Scene(s,0,"QUATRO TEMPOS","Duda","band","Eu conto quatro. Ninguem entra no terceiro porque se empolgou. Hoje o final vai sair junto.","Garagem / bateria");
                Scene(s,2,"COISA PEQUENA FAZ FALTA","Nina","detail","Confere palhetas, baquetas, fita e bateria de pedal nessa ordem. Depois liga os retornos. Prefiro descobrir o defeito aqui.","Garagem / kit de estrada");
                Scene(s,2,"FOTOS E FITAS GUARDADAS","Malu","close","Achei uma caixa de fotos do primeiro ensaio. As fitas demo estao em outra. Se der tempo, traz as duas para eu guardar.","Garagem / armario de discos");
                Scene(s,3,"CADA UM CONFERE UMA COISA","Lia","duo","Eu fico com as credenciais. Nina confere os cabos, Dito confere a van e voce fecha a musica com Nando.","Garagem / saida para a rua");
                Scene(s,3,"VAMOS TOCAR ESSE FINAL","Nando","band","Sao doze batidas. Acerta oito e a banda entra junto. Se sair torto, a gente ensaia outra vez.","Garagem / ensaio final");
                Scene(s,4,"AGORA SIM","Duda","band","Todo mundo entrou no mesmo tempo. Nao mexe mais no arranjo dentro da van, Papito.","Garagem / banda reunida");
                Scene(s,4,"PROXIMA PARADA: MONTAGEM","Dito","travel","Case preso e banco livre. Vamos para o vale antes que o resto da equipe comece a procurar a banda.","Bixiga / embarque da van");
            }
            else if(chapter==6)
            {
                s.WaitReasons=new string[]{"Beto ainda esta conferindo as etiquetas dos cases.","A montagem ainda esta liberando o corredor de carga.","Rafa ainda esta terminando o teste de luz."};
                Scene(s,0,"CHEGOU A MONTAGEM","Narrador","wide","O vale recebe os equipamentos do Concreto e Distorcao. As bandas dividem o acesso ao palco, e qualquer case parado atrasa todo mundo.","Vale do Anhangabau");
                Scene(s,0,"CADA CASE NO SEU LUGAR","Beto","detail","Os cases da banda tem etiqueta. Traga os quatro lotes para eu conferir. O que ficar no meio da rampa nao sobe.","Anhangabau / recebimento");
                Scene(s,0,"EU VOU PELO MEIO","Dito","travel","O carrinho passa por esse corredor. Preciso de alguem perto para avisar quando a turma da Trava-Som tentar atravessar.","Anhangabau / corredor de carga");
                Scene(s,2,"DUAS RODAS PRESAS","Nina","detail","Tem dois cases travados na rampa. Aperta as rodas e confere as travas. Nao adianta empurrar com tudo e derrubar a carga.","Anhangabau / rampa da montagem");
                Scene(s,2,"A BANDA SEGUINTE TAMBEM PRECISA","Lia","medium","O pessoal que toca depois perdeu tres objetos na correria. Se der tempo, pega para eles. O show nao termina na nossa musica.","Anhangabau / espera dos musicos");
                Scene(s,3,"UM PAPEL SUMIU","Nina","close","O mapa dos canais desapareceu da pasta. Vi Valter com a folha perto da mesa. Ele e quem chamou a Trava-Som.","Anhangabau / acesso ao palco");
                Scene(s,3,"VOCE CUIDA DO CAMINHO","Rafa","duo","Eu termino o teste de luz. Fala com a equipe, conserta os dois cabos da entrada e leva a banda ate o palco.","Anhangabau / torre lateral");
                Scene(s,4,"ENTRADA LIBERADA","Lia","medium","Acesso pronto, equipe completa e carga conferida. Falta recuperar a folha com Valter. O publico ja esta la.","Anhangabau / porta do palco");
                Scene(s,4,"CHEGA DE CARREGAR","Supla","crowd","A gente atravessou a cidade para tocar. Vamos entrar juntos e resolver o ultimo problema com o som ligado.","Concreto e Distorcao / frente de palco");
            }
            else if(chapter==7)
            {
                s.WaitReasons=new string[]{"Nina ainda esta verificando a energia da mesa.","A equipe ainda esta terminando a passagem de som.","A ultima musica ainda esta terminando. Fique no palco."};
                Scene(s,0,"CONCRETO E DISTORCAO","Narrador","crowd","O publico chegou. A bateria esta montada, os instrumentos estao afinados e a banda espera o sinal de entrada.","Concreto e Distorcao / palco principal");
                Scene(s,0,"CADE A FOLHA?","Nina","detail","Sem o mapa dos canais eu preciso conferir cada canal outra vez. Conserta a mesa e passa pelos retornos na ordem que eu marquei.","Festival / mesa de som");
                Scene(s,0,"O MAESTRO DO SILENCIO","Valter","boss","Esse horario pode render mais com a minha equipe. Voces perderam o papel, perderam o prazo. Agora saiam da frente.","Festival / comando do palco");
                Scene(s,2,"A BANDA JA ESTA PRONTA","Bia","band","O baixo esta chegando. Duda me escuta e eu escuto a guitarra. Nao deixa ninguem mexer nessa mesa agora.","Festival / retornos do palco");
                Scene(s,2,"O PUBLICO VAI OUVIR","Supla","crowd","Da para tocar em garagem, praca ou palco grande. Mas hoje essa turma veio ate aqui. Vamos fazer valer a espera.","Festival / microfone central");
                Scene(s,3,"OLHO NAS MARCAS","Nina","detail","Valter esta misturando os golpes dos outros dois. Le o chao, sai da area marcada e responde quando ele abrir espaco.","Festival / passagem lateral");
                Scene(s,3,"AGORA E COM A BANDA","Supla","boss","Pode largar essa mesa, Valter. A equipe resolveu cada problema que voce deixou. O proximo barulho vai ser o nosso.","Festival / confronto final");
                Scene(s,4,"C'MON KIDS!","Supla","band","Esse bis e para quem carregou caixa, fez cartaz, consertou cabo e veio ouvir. A banda agradece. C'MON KIDS!","Concreto e Distorcao / bis");
                Scene(s,4,"DEPOIS DA ULTIMA MUSICA","Lia","crowd","Se voce ajudou Ze e o editor, passa na porta roxa. O convite que eu te dei leva a um show menor, depois da meia-noite.","Festival / saida dos musicos");
            }
            else
            {
                s.WaitReasons=new string[]{"Jo ainda esta preparando o salao.","A equipe ainda esta pendurando os cartazes.","A banda esta terminando a ultima musica do salao."};
                Scene(s,0,"DEPOIS DA MEIA-NOITE","Narrador","wide","O convite de Lia leva a banda ao Madame Sata. O show do festival acabou, mas no casarao ainda tem gente esperando outra musica.","Bixiga / Madame Sata");
                Scene(s,0,"O SALAO E LOGO ALI","Jo","travel","Segue as placas pela entrada e pela escada. A mesa esta com um mau contato. Se voces ajudarem na montagem, eu abro o salao.","Madame / entrada");
                Scene(s,0,"HOJE CABE MAIS UMA","Supla","duo","A gente tocou para um monte de gente e ainda tem vontade. Vamos arrumar isso e chamar a banda.","Madame / entrada do salao");
                Scene(s,2,"CARTAZ NA PAREDE","Jo","detail","Os quatro cartazes ficaram separados pelo casarao. Traz um por vez para eu pendurar. Depois acende os tres paineis de luz.","Madame / mesa de montagem");
                Scene(s,2,"A FOTO VAI FICAR BOA","Lia","close","Ze estava falando dos discos ate agora. O editor trouxe os fanzines. Os dois vieram ver o show de quem ajudou no caminho.","Madame / salao");
                Scene(s,3,"SEM CORRERIA AGORA","Nina","medium","Mesa testada. Luz pronta. A gente confirma com Jo e Bia e deixa Duda puxar a entrada.","Madame / palco do salao");
                Scene(s,3,"CONTA QUATRO PARA MIM","Bia","band","Eu disse que queria tocar mais uma. Agora ninguem precisa correr para guardar o case. Bora fazer esse final direito.","Madame / banda reunida");
                Scene(s,4,"UMA ULTIMA NOITE","Supla","crowd","Obrigado pelo convite, pelo salao e pela paciencia. Essa vai para quem ficou ate o fim. Papito nao esquece!","Madame / fim do show secreto");
                Scene(s,4,"AMANHA TEM MAIS CASE","Dito","travel","Muito bonito. Agora me ajuda a guardar os instrumentos? A van ainda nao aprendeu a carregar nada sozinha.","Madame / saida da banda");
            }
        }
    }
}


// MODULE: Host.cs
namespace SuplaSP_a2f76d8d7360
{
    // Native window owns input and clocks; simulation remains independent.
    public sealed class GameWindow : Form
    {
        private readonly SaveStore store;
        public readonly GameModel Model;
        private readonly GameRenderer renderer;
        private readonly AudioEngine audio;
        private readonly System.Windows.Forms.Timer timer;
        private readonly Stopwatch clock=new Stopwatch();
        private readonly HashSet<Keys> held=new HashSet<Keys>();
        private readonly InputState input=new InputState();
        private readonly Bitmap frame=new Bitmap(640,400);
        private readonly Graphics canvas;
        private double previous;
        private float accumulator,uiTime;
        private bool firing;
        private Point mouseClient=new Point(320,220);
        private GameState settingsReturn=GameState.Title,bestiaryReturn=GameState.Title,lastState=GameState.Title;
        private string saveWarning="";
        private float warningTime;
        private bool fullscreen;
        private Rectangle previousBounds;
        private FormWindowState previousWindowState;
        public GameWindow() : this(null,AppDomain.CurrentDomain.BaseDirectory) { }
        public GameWindow(string saveDirectory) : this(saveDirectory,AppDomain.CurrentDomain.BaseDirectory) { }
        public GameWindow(string saveDirectory,string gameRoot)
        {
            Text="SUPLA: PAPITO EM SAO PAULO | C'MON KIDS! | V4.2";
            StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;BackColor=Color.Black;
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;MinimizeBox=true;
            MinimumSize=SizeFromClientSize(new Size(640,400));
            Rectangle screen=Screen.PrimaryScreen.WorkingArea;
            float scale=Math.Max(1,Math.Min(2,Math.Min((screen.Width-32)/640f,(screen.Height-64)/400f)));
            ClientSize=new Size((int)(640*scale),(int)(400*scale));
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            store=new SaveStore(saveDirectory);SaveData data=store.Load();
            Model=new GameModel(data);Model.Persist=Persist;
            renderer=new GameRenderer();
            string root=String.IsNullOrEmpty(gameRoot)?AppDomain.CurrentDomain.BaseDirectory:gameRoot;
            audio=new AudioEngine(root);canvas=Graphics.FromImage(frame);
            if(store.LastError.Length>0){saveWarning=store.LastError;warningTime=15;}
            timer=new System.Windows.Forms.Timer();timer.Interval=8;timer.Tick+=Tick;
            KeyDown+=Down;KeyUp+=Up;MouseMove+=MouseMotion;MouseDown+=MousePress;MouseUp+=MouseRelease;MouseWheel+=Wheel;
            Deactivate+=WindowDeactivated;FormClosing+=ClosingGame;Resize+=WindowResized;
            clock.Start();previous=clock.Elapsed.TotalSeconds;timer.Start();
        }
        private void Persist(SaveData data)
        {if(!store.Save(data)){saveWarning=store.LastError;warningTime=15;}}
        private bool Pressed(Keys k){return held.Contains(k);}
        private void ClearInput(){held.Clear();firing=false;input.Firing=false;input.InteractHeld=false;input.MoveX=input.MoveY=0;}
        private void RefreshAim()
        {
            Rectangle v=Viewport();
            float sx=(mouseClient.X-v.X)*640f/v.Width,sy=(mouseClient.Y-v.Y)*400f/v.Height;
            PointF point=renderer.ScreenToWorld(sx,sy);
            input.AimX=point.X;input.AimY=point.Y;
        }
        private void Tick(object sender,EventArgs args)
        {
            double now=clock.Elapsed.TotalSeconds;float elapsed=(float)Math.Min(.1,Math.Max(0,now-previous));previous=now;
            uiTime+=elapsed;warningTime=Math.Max(0,warningTime-elapsed);
            if(WindowState==FormWindowState.Minimized){ClearInput();if(Model.State==GameState.Playing)Model.TogglePause();}
            if(Model.State!=lastState){ClearInput();lastState=Model.State;accumulator=0;}
            RefreshAim(); // A stationary pointer follows camera movement too.
            input.MoveX=(Pressed(Keys.D)||Pressed(Keys.Right)?1:0)-(Pressed(Keys.A)||Pressed(Keys.Left)?1:0);
            input.MoveY=(Pressed(Keys.S)||Pressed(Keys.Down)?1:0)-(Pressed(Keys.W)||Pressed(Keys.Up)?1:0);
            input.Firing=firing&&Model.State==GameState.Playing;
            input.InteractHeld=(Pressed(Keys.F)||Pressed(Keys.E))&&Model.State==GameState.Playing;
            accumulator+=elapsed;const float step=1f/60f;int updates=0;
            while(accumulator>=step&&updates<6){Model.Update(step,input);accumulator-=step;updates++;}
            if(updates==6&&accumulator>=step)accumulator=0;
            audio.Enabled=Model.Save.Sound;audio.Music=Model.Save.Music&&!Model.RhythmMode;
            audio.MusicVolume=Model.Save.MusicVolume;audio.SfxVolume=Model.Save.SfxVolume;
            bool boss=false;foreach(Enemy e in Model.Enemies)if(e.Kind>=3){boss=true;break;}
            audio.SetScene(Model.Stage,boss);
            foreach(string cue in Model.Sounds)audio.Play(cue);Model.Sounds.Clear();
            bool audible=WindowState!=FormWindowState.Minimized&&Model.State!=GameState.Pause&&Model.State!=GameState.Journal&&Model.State!=GameState.Bestiary;
            audio.Update(elapsed,audible);
            if(WindowState!=FormWindowState.Minimized)Invalidate();
        }
        // Fit keeps the complete canvas visible at any client size, including maximize.
        public Rectangle Viewport()
        {
            double scale=Math.Min(Math.Max(1,ClientSize.Width)/640.0,Math.Max(1,ClientSize.Height)/400.0);
            int w=Math.Max(1,(int)Math.Floor(640*scale)),h=Math.Max(1,(int)Math.Floor(400*scale));
            return new Rectangle((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            if(renderer==null)return;
            renderer.Render(canvas,Model,uiTime);
            e.Graphics.Clear(Color.Black);Rectangle v=Viewport();
            e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
            int sx=0,sy=0;
            if(Model.Save.Shake&&!Model.Save.ReducedMotion&&Model.State==GameState.Playing&&Model.Shake>0)
            {sx=(int)(Math.Sin(uiTime*131)*Math.Min(3,Model.Shake*.3f));sy=(int)(Math.Cos(uiTime*103)*Math.Min(3,Model.Shake*.3f));}
            e.Graphics.DrawImage(frame,new Rectangle(v.X+sx,v.Y+sy,v.Width,v.Height),0,0,640,400,GraphicsUnit.Pixel);
            if(warningTime>0&&saveWarning.Length>0)
            {
                using(SolidBrush b=new SolidBrush(Color.FromArgb(240,25,20,20)))e.Graphics.FillRectangle(b,4,Math.Max(0,ClientSize.Height-54),Math.Max(1,ClientSize.Width-8),50);
                e.Graphics.DrawString("Aviso de progresso: "+saveWarning,SystemFonts.MessageBoxFont,Brushes.Orange,new RectangleF(10,Math.Max(0,ClientSize.Height-50),Math.Max(1,ClientSize.Width-20),44));
            }
        }
        private void Down(object sender,KeyEventArgs e)
        {
            e.SuppressKeyPress=true;
            if(e.Alt&&e.KeyCode==Keys.F4){Close();return;}
            if(held.Contains(e.KeyCode))return;held.Add(e.KeyCode);
            GameState s=Model.State;
            if(e.KeyCode==Keys.M){Model.Save.Sound=!Model.Save.Sound;Persist(Model.Save);return;}
            if(e.KeyCode==Keys.F11||(e.Alt&&e.KeyCode==Keys.Enter)){ToggleFullscreen();return;}
            if(s==GameState.Cutscene)
            {if(e.KeyCode==Keys.Enter)Model.AdvanceCutscene(false);else if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Escape)Model.AdvanceCutscene(true);return;}
            if(e.KeyCode==Keys.Escape)
            {
                if(s==GameState.Playing||s==GameState.Pause)Model.TogglePause();
                else if(s==GameState.Journal)Model.ToggleJournal();
                else if(s==GameState.Bestiary)Model.State=bestiaryReturn;
                else if(s==GameState.Settings){Model.State=settingsReturn;Persist(Model.Save);}
                else if(s==GameState.Title)Close();
                else if(s==GameState.Results||s==GameState.Defeat||s==GameState.Victory){renderer.SelectedStage=Model.Stage;Model.State=GameState.Select;}
                else Model.Menu();ClearInput();return;
            }
            if(s==GameState.Playing)
            {
                if(e.KeyCode==Keys.P)Model.TogglePause();
                else if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q)Model.ToggleJournal();
                else if(e.KeyCode==Keys.B)OpenBestiary();
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.E){if(Model.RhythmMode)Model.RhythmTap();else Model.Interact();}
                else if(e.KeyCode==Keys.Space){if(Model.RhythmMode)Model.RhythmTap();else Model.Dash(input.MoveX,input.MoveY);}
                else if(e.KeyCode==Keys.G)Model.DropCargo();
                else if(e.KeyCode==Keys.R)Model.Pulse();return;
            }
            if(s==GameState.Pause)
            {
                if(e.KeyCode==Keys.P||e.KeyCode==Keys.Enter)Model.TogglePause();
                else if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q)Model.ToggleJournal();
                else if(e.KeyCode==Keys.B)OpenBestiary();
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.Back){renderer.SelectedStage=Model.Stage;Model.State=GameState.Select;}return;
            }
            if(s==GameState.Journal)
            {
                if(e.KeyCode==Keys.J||e.KeyCode==Keys.Q||e.KeyCode==Keys.Enter)Model.ToggleJournal();
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.PageDown)renderer.JournalScroll++;
                else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.PageUp)renderer.JournalScroll=Math.Max(0,renderer.JournalScroll-1);return;
            }
            if(s==GameState.Bestiary)
            {
                if(e.KeyCode==Keys.B||e.KeyCode==Keys.Enter)Model.State=bestiaryReturn;
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Right)renderer.JournalScroll=(renderer.JournalScroll+1)%6;
                else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Left)renderer.JournalScroll=(renderer.JournalScroll+5)%6;return;
            }
            if(s==GameState.Title)
            {
                if(e.KeyCode==Keys.Enter){renderer.SelectedStage=Math.Max(0,Model.Save.Unlocked-1);Model.State=GameState.Select;}
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.C)Model.State=GameState.Credits;
                else if(e.KeyCode==Keys.B)OpenBestiary();else SelectNumber(e.KeyCode);
            }
            else if(s==GameState.Select)
            {
                if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Left)SelectStep(-1);
                else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Right)SelectStep(1);
                else if(e.KeyCode==Keys.Enter){ClearInput();Model.StartStage(renderer.SelectedStage);}
                else if(e.KeyCode==Keys.F||e.KeyCode==Keys.O)OpenSettings();
                else if(e.KeyCode==Keys.B)OpenBestiary();else SelectNumber(e.KeyCode);
            }
            else if(s==GameState.Results){if(e.KeyCode==Keys.Enter){ClearInput();Model.NextStage();}else if(e.KeyCode==Keys.R||e.KeyCode==Keys.T)Model.Retry();}
            else if(s==GameState.Defeat){if(e.KeyCode==Keys.R||e.KeyCode==Keys.T||e.KeyCode==Keys.Enter){ClearInput();Model.Retry();}}
            else if(s==GameState.Victory){if(e.KeyCode==Keys.Enter)Model.State=GameState.Select;}
            else if(s==GameState.Credits){if(e.KeyCode==Keys.Enter)Model.Menu();}
            else if(s==GameState.Settings)ChangeSetting(e.KeyCode);
        }
        private void SelectStep(int direction)
        {
            int n=renderer.SelectedStage;
            for(int i=0;i<9;i++){n=(n+direction+9)%9;if(n<Math.Min(8,Model.Save.Unlocked)||(n==8&&Model.Save.SecretUnlocked)){renderer.SelectedStage=n;break;}}
            Model.Cue("menu");
        }
        private void SelectNumber(Keys k)
        {
            int n=(int)k-(int)Keys.D1;
            if(n>=0&&n<9&&(n<Math.Min(8,Model.Save.Unlocked)||(n==8&&Model.Save.SecretUnlocked))){renderer.SelectedStage=n;Model.State=GameState.Select;}
        }
        private void OpenSettings(){settingsReturn=Model.State;Model.State=GameState.Settings;renderer.SettingIndex=0;ClearInput();}
        private void OpenBestiary(){bestiaryReturn=Model.State;Model.State=GameState.Bestiary;renderer.JournalScroll=0;ClearInput();}
        private void ChangeSetting(Keys k)
        {
            if(k==Keys.Up)renderer.SettingIndex=(renderer.SettingIndex+3)%4;
            else if(k==Keys.Down)renderer.SettingIndex=(renderer.SettingIndex+1)%4;
            else if(k==Keys.Left||k==Keys.Right||k==Keys.Enter||k==Keys.Space)
            {
                int i=renderer.SettingIndex;float step=k==Keys.Left?-.1f:.1f;
                if(i==0)Model.Save.Difficulty=(Model.Save.Difficulty+(k==Keys.Left?2:1))%3;
                bool toggle=k==Keys.Enter||k==Keys.Space;
                if(i==1){if(toggle)Model.Save.Music=!Model.Save.Music;else Model.Save.MusicVolume=Volume(Model.Save.MusicVolume+step);}
                if(i==2){if(toggle)Model.Save.Sound=!Model.Save.Sound;else Model.Save.SfxVolume=Volume(Model.Save.SfxVolume+step);}
                if(i==3){Model.Save.ReducedMotion=!Model.Save.ReducedMotion;Model.Save.Shake=!Model.Save.ReducedMotion;}
                Model.Cue("menu");Persist(Model.Save);
            }
        }
        private static float Volume(float value){return Math.Max(0,Math.Min(1,value));}
        private void Up(object sender,KeyEventArgs e){held.Remove(e.KeyCode);e.SuppressKeyPress=true;}
        private void MouseMotion(object sender,MouseEventArgs e){mouseClient=e.Location;RefreshAim();}
        private void MousePress(object sender,MouseEventArgs e)
        {
            MouseMotion(sender,e);Rectangle v=Viewport();float y=(e.Y-v.Y)*400f/v.Height;
            if(e.Button==MouseButtons.Left&&v.Contains(e.Location)&&y>=48&&y<360&&Model.State==GameState.Playing&&!Model.RhythmMode)firing=true;
        }
        private void MouseRelease(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)firing=false;}
        private void Wheel(object sender,MouseEventArgs e)
        {if(Model.State==GameState.Journal)renderer.JournalScroll=Math.Max(0,renderer.JournalScroll+(e.Delta<0?1:-1));}
        private void WindowDeactivated(object sender,EventArgs e){ClearInput();if(Model.State==GameState.Playing)Model.TogglePause();}
        private void WindowResized(object sender,EventArgs e)
        {if(timer==null)return;if(WindowState==FormWindowState.Minimized){WindowDeactivated(sender,e);timer.Interval=100;}else timer.Interval=8;}
        private void ClosingGame(object sender,FormClosingEventArgs e){timer.Stop();Persist(Model.Save);}
        private void ToggleFullscreen()
        {
            ClearInput();fullscreen=!fullscreen;
            if(fullscreen)
            {
                previousWindowState=WindowState;previousBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;
            }
            else {FormBorderStyle=FormBorderStyle.Sizable;WindowState=FormWindowState.Normal;Bounds=previousBounds;WindowState=previousWindowState;}
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){if(timer!=null)timer.Dispose();if(audio!=null)audio.Dispose();if(renderer!=null)renderer.Dispose();if(canvas!=null)canvas.Dispose();frame.Dispose();}
            base.Dispose(disposing);
        }
    }
    public static class Launcher
    {
        public static void Run(){Run(AppDomain.CurrentDomain.BaseDirectory);}
        public static void Run(string root){using(GameWindow game=new GameWindow(null,root))game.ShowDialog();}
    }
}


// MODULE: Model.cs
namespace SuplaSP_a2f76d8d7360
{
    public enum GameState { Title,Select,Playing,Pause,Journal,Results,Defeat,Victory,Credits,Settings,Cutscene,Bestiary }
    public sealed class InputState { public float MoveX,MoveY,AimX=300,AimY=150;public bool Firing,InteractHeld; }
    public sealed class Enemy
    {
        public float X,Y,HP,MaxHP,Radius,Speed,Angle,Cooldown,Slow,Phase;
        public int Kind,BossId=-1,BossPhase=1,AttackPattern;
        public string Id="",Name="",AttackName="";
        public float Telegraph,TelegraphTime,TelegraphX,TelegraphY,TelegraphRadius,PhaseTime;
        public bool Charging,Invulnerable,Guarding;public float VulnerableTime,GuardBrokenTime;
        public float ChargeVX,ChargeVY,ChargeTime;
    }
    public sealed class Bullet { public float X,Y,VX,VY,Life,Damage;public bool Hostile; }
    public sealed class WorldItem { public float X,Y;public string Id="",Kind="",Name="",QuestId="";public int Act=1;public bool Secret,Collected,Active; }
    public sealed class Npc { public float X,Y,HP=100,GoalX,GoalY;public string Id="",Name="",Role="",Text="",QuestId="";public int Act=1;public bool Active,Done,Following; }
    public sealed class Particle { public float X,Y,VX,VY,Life,MaxLife,Size;public Color Color; }
    public sealed class Obstacle { public float X,Y,W,H;public string Kind="";public bool Solid=true; }
    public sealed class Quest
    {
        public string Id="",Name="",Description="",Reward="",Type="",Flag="",TargetId="";
        public int Current,Target=1,Act=1;public bool Optional,Secret,Done,Active,Required;
        public float Duration,Elapsed;
    }

    // World-space simulation. Catalog holds campaign content; WinForms owns only input and presentation.
    public sealed class GameModel
    {
        public static StageDefinition[] Stages { get { return Catalog.Stages; } }
        public const float InteractionRadius=65f;
        public const float RepairDuration=2.5f;
        public WorldItem CarriedItem;
        public bool Carrying { get { return CarriedItem!=null; } }
        public string CarriedQuestId { get { return CarriedItem==null?"":CarriedItem.QuestId; } }
        public Npc DeliveryTarget { get { foreach(Npc n in Npcs)if(n.Active&&n.Role=="delivery"&&n.QuestId==CarriedQuestId&&Carrying)return n;return null; } }
        public float RepairProgress;public string RepairTargetId="";
        public bool DefensePaused;public string DefensePauseReason="";
        public int ScenePage { get { return State!=GameState.Cutscene||currentScenes.Count==0?0:Math.Min(currentScenes.Count,sceneCursor+1); } }
        public int SceneCount { get { return currentScenes.Count; } }
        public SaveData Save;public Action<SaveData> Persist;
        public GameState State=GameState.Title,JournalReturn=GameState.Playing,BestiaryReturn=GameState.Title;
        public int Stage,Act=1,Score,Fans,Combo,Kills,Collected,Recruited,SwitchProgress,Stars,Attempt,TotalShots;
        public float X,Y,HP,MaxHP,Time,ActElapsed,DashCooldown,PulseCooldown,Invulnerable,Shake,PulseEffect,MessageTime;
        public float ObjectiveHP=100,EscortProgress,BeatPhase,RhythmTime,AimX=300,AimY=150;
        public int RhythmHits,RhythmMisses,RhythmBeat=-1;public bool RhythmMode,EscortStarted,BossDefeated,OptionalDone,StageEnded;
        public float WorldWidth=1440,WorldHeight=960,ExitX=1340,ExitY=480,HazardClock,DamageTaken,DefendTime;
        public int SwitchA,SwitchB,SwitchC;
        public string Message="",Dialogue="",Status="",ResultText="",InteractionPrompt="",CutsceneText="",StageTitle="";
        public float PromptTime,PromptShake,FocusX,FocusY;public int SceneFrame;
        public List<Enemy> Enemies=new List<Enemy>();public List<Bullet> Bullets=new List<Bullet>();
        public List<WorldItem> Items=new List<WorldItem>();public List<Npc> Npcs=new List<Npc>();
        public List<Particle> Particles=new List<Particle>();public List<Obstacle> Obstacles=new List<Obstacle>();
        public List<Quest> Quests=new List<Quest>();public List<string> Sounds=new List<string>();public List<string> History=new List<string>();
        private readonly Random rng;
        private float spawnClock,fireClock,dashTime,dashX,dashY,comboClock,aimAngle,promptCooldown,repairClock;
        private bool rhythmTapped,beatCue,secretThisRun;private string rhythmQuest="",lastPrompt="";
        private GameState sceneReturn=GameState.Playing;private int sceneCursor;private List<int> currentScenes=new List<int>();
        private Dictionary<string,int> switchSteps=new Dictionary<string,int>();
        private HashSet<int> spawnedBosses=new HashSet<int>();
        private Dictionary<string,float> repairAmounts=new Dictionary<string,float>();
        public GameModel(SaveData save):this(save,Environment.TickCount){}
        public GameModel(SaveData save,int seed){Save=save??new SaveData();rng=new Random(seed);}
        public void Cue(string cue){if(Sounds.Count<40)Sounds.Add(cue);}
        public void Say(string text){Message=text;MessageTime=5;}
        public void StartStage(int index)
        {
            if(index<0||index>=Stages.Length||(index==8?!Save.SecretUnlocked:index>=Save.Unlocked))return;
            Stage=index;StageDefinition d=Stages[index];StageTitle=d.Name;WorldWidth=d.Width;WorldHeight=d.Height;ExitX=d.ExitX;ExitY=d.ExitY;
            X=d.StartX;Y=d.StartY;HP=MaxHP=Save.Difficulty==0?150:110;Act=1;Time=ActElapsed=0;
            Score=Fans=Combo=Kills=Collected=Recruited=SwitchProgress=Stars=TotalShots=0;ObjectiveHP=100;EscortProgress=0;
            DashCooldown=PulseCooldown=Invulnerable=Shake=PulseEffect=DamageTaken=DefendTime=HazardClock=0;
            fireClock=dashTime=comboClock=0;spawnClock=1;repairClock=12;dashX=dashY=0;Attempt++;
            RhythmMode=EscortStarted=BossDefeated=OptionalDone=StageEnded=secretThisRun=false;
            RhythmHits=RhythmMisses=0;RhythmBeat=-1;RhythmTime=BeatPhase=0;rhythmQuest="";rhythmTapped=beatCue=false;
            SwitchA=SwitchB=SwitchC=0;Message=Dialogue=Status=ResultText=InteractionPrompt="";PromptTime=PromptShake=promptCooldown=0;lastPrompt="";
            Enemies.Clear();Bullets.Clear();Items.Clear();Npcs.Clear();Particles.Clear();Obstacles.Clear();Quests.Clear();History.Clear();Sounds.Clear();
            switchSteps.Clear();spawnedBosses.Clear();repairAmounts.Clear();readyAnnounced=false;
            CarriedItem=null;RepairProgress=0;RepairTargetId="";DefensePaused=false;DefensePauseReason="";
            foreach(QuestDefinition q in d.Quests)Quests.Add(new Quest {Id=q.Id,Name=q.Name,Description=q.Description,Reward=q.Reward,Type=q.Type,Flag=q.Flag??"",TargetId=q.TargetId??"",Act=q.Act,Target=Math.Max(1,q.Target),Optional=q.Optional,Secret=q.Secret,Required=!q.Optional,Duration=q.Duration});
            foreach(ItemDefinition i in d.Items)Items.Add(new WorldItem{Id=i.Id,Kind=i.Kind,Name=i.Name,QuestId=i.QuestId??"",X=i.X,Y=i.Y,Act=i.Act,Secret=i.Secret});
            foreach(NpcDefinition n in d.Npcs)Npcs.Add(new Npc{Id=n.Id,Name=n.Name,Role=n.Role,Text=n.Text,QuestId=n.QuestId??"",X=n.X,Y=n.Y,GoalX=n.GoalX,GoalY=n.GoalY,Act=n.Act});
            foreach(ObstacleDefinition o in d.Obstacles)Obstacles.Add(new Obstacle{X=o.X,Y=o.Y,W=o.W,H=o.H,Kind=o.Kind,Solid=o.Solid});
            ActivateAct();Cue("stage");StartCutscene(0);
        }
        private void ActivateAct()
        {
            foreach(Quest q in Quests)q.Active=!q.Done&&(q.Act==Act||q.Optional&&q.Act<=Act);
            foreach(WorldItem i in Items)i.Active=!i.Collected&&(i.Act<=Act||i.Kind=="purple-door");
            foreach(Npc n in Npcs)n.Active=n.Act<=Act;
            if(Act==3&&Stages[Stage].BossId>=0&&!spawnedBosses.Contains(Stages[Stage].BossId))
            {
                int id=Stages[Stage].BossId;AddEnemy(WorldWidth*.73f,WorldHeight*.52f,3,id);spawnedBosses.Add(id);Cue("boss");Say("A Trava-Som mandou seu chefe. Observe as marcas no chão e saia da área antes do golpe!");
            }
            FocusOnObjective();UpdateStatus();
        }
        private void StartCutscene(int act)
        {
            sceneReturn=act==4?(Stage==7||Stage==8?GameState.Victory:GameState.Results):GameState.Playing;currentScenes.Clear();
            for(int i=0;i<Stages[Stage].Scenes.Count;i++)if(Stages[Stage].Scenes[i].Act==act)currentScenes.Add(i);
            sceneCursor=0;
            if(currentScenes.Count==0){FinishCutscene();return;}
            State=GameState.Cutscene;SetSceneText();
        }
        private void SetSceneText()
        {
            SceneFrame=currentScenes[sceneCursor];SceneDefinition s=Stages[Stage].Scenes[SceneFrame];
            CutsceneText=s.Title+" | "+s.Year+" | "+s.Location+"\n"+s.Text;
        }
        public void AdvanceCutscene(bool skip)
        {
            if(State!=GameState.Cutscene)return;
            if(skip||++sceneCursor>=currentScenes.Count){FinishCutscene();return;}SetSceneText();
        }
        private void FinishCutscene(){if(sceneReturn==GameState.Playing)BeginStageGameplay();else State=sceneReturn;}
        public void BeginStageGameplay(){State=GameState.Playing;Say(Act==1?Stages[Stage].Intro:"ATO "+Act+": "+CurrentObjective());UpdatePrompt();}
        public void Update(float dt,InputState input)
        {
            if(State!=GameState.Playing||dt<=0)return;if(input==null)input=new InputState();dt=Math.Min(dt,.05f);
            Time+=dt;ActElapsed+=dt;HazardClock+=dt;fireClock-=dt;comboClock-=dt;repairClock-=dt;promptCooldown-=dt;
            if(comboClock<=0)Combo=0;MessageTime=Math.Max(0,MessageTime-dt);PromptTime=Math.Max(0,PromptTime-dt);PromptShake=Math.Max(0,PromptShake-dt);
            DashCooldown=Math.Max(0,DashCooldown-dt);PulseCooldown=Math.Max(0,PulseCooldown-dt);Invulnerable=Math.Max(0,Invulnerable-dt);
            Shake=Math.Max(0,Shake-20*dt);PulseEffect=Math.Max(0,PulseEffect-dt);UpdateParticles(dt);
            AimX=input.AimX;AimY=input.AimY;aimAngle=(float)Math.Atan2(AimY-Y,AimX-X);
            if(RhythmMode){UpdateRhythm(dt);UpdateQuests(dt);UpdatePrompt();UpdateStatus();return;}
            float mx=input.MoveX,my=input.MoveY,len=Length(mx,my);if(len>1){mx/=len;my/=len;}
            if(dashTime>0){dashTime-=dt;MovePlayer(dashX*dt,dashY*dt);Burst(X,Y,Color.Cyan,1,20);}
            else {float moveSpeed=Carrying?127.5f:170;MovePlayer(mx*moveSpeed*dt,my*moveSpeed*dt);}
            if(input.Firing&&fireClock<=0&&!Carrying){Fire();fireClock=.135f;}
            UpdateSpawning(dt);UpdateBullets(dt);if(HP<=0){Defeat("A energia acabou. Tente este capítulo novamente.");return;}if(RhythmMode){UpdateQuests(dt);return;}
            UpdateEnemies(dt);UpdateEscorts(dt);UpdateHazards();
            if(State!=GameState.Playing)return;
            if(HP<=0){Defeat("A energia acabou. Tente este capítulo novamente.");return;}
            if(ObjectiveHP<=0){Defeat("O equipamento foi danificado. Na próxima tentativa, use os reparos e afaste os sabotadores.");return;}
            UpdateRepair(dt,input.InteractHeld);UpdateQuests(dt);UpdatePrompt();UpdateStatus();
            if(HP<=0)Defeat("A energia acabou. Tente este capítulo novamente; seus desbloqueios continuam salvos.");
            if(ObjectiveHP<=0)Defeat("O equipamento foi danificado. Use os reparos e afaste os sabotadores na próxima tentativa.");
        }
        public bool CanOccupy(float x,float y,float radius)
        {
            if(x<radius+8||x>WorldWidth-radius-8||y<radius+8||y>WorldHeight-radius-8)return false;
            foreach(Obstacle o in Obstacles)if(o.Solid&&x+radius>o.X&&x-radius<o.X+o.W&&y+radius>o.Y&&y-radius<o.Y+o.H)return false;
            return true;
        }
        private void MovePlayer(float dx,float dy)
        {
            // Split long dash steps to prevent tunneling through narrow props.
            int steps=Math.Max(1,(int)Math.Ceiling(Math.Max(Math.Abs(dx),Math.Abs(dy))/7));dx/=steps;dy/=steps;
            for(int i=0;i<steps;i++){if(CanOccupy(X+dx,Y,9))X+=dx;if(CanOccupy(X,Y+dy,9))Y+=dy;}
        }
        public void Dash(){Dash((float)Math.Cos(aimAngle),(float)Math.Sin(aimAngle));}
        public void Dash(float mx,float my)
        {
            if(State!=GameState.Playing)return;if(RhythmMode){RhythmTap();return;}if(Carrying){Say("Com o equipamento nos braços, vá com cuidado. Use [G] para apoiar o volume antes de correr ou tocar.");return;}if(DashCooldown>0)return;
            float len=Length(mx,my);if(len<.01f){mx=(float)Math.Cos(aimAngle);my=(float)Math.Sin(aimAngle);len=1;}
            dashX=mx/len*530;dashY=my/len*530;dashTime=.20f;DashCooldown=1.65f;Invulnerable=Math.Max(Invulnerable,.34f);Cue("dash");
        }
        public void Pulse()
        {
            if(State!=GameState.Playing||RhythmMode)return;if(Carrying){Say("Apoie o equipamento com [G] para tocar.");return;}if(PulseCooldown>0)return;
            PulseCooldown=5.5f;PulseEffect=.45f;Shake=3;Cue("pulse");Burst(X,Y,Color.Gold,34,180);
            for(int i=Enemies.Count-1;i>=0;i--)
            {
                Enemy e=Enemies[i];if(Distance(X,Y,e.X,e.Y)>145)continue;
                ApplyDamage(e,e.Kind==3?75:90);e.Slow=2.5f;e.GuardBrokenTime=2.2f;
                if(e.HP<=0){Kill(i);if(RhythmMode)break;}
            }
            for(int i=Bullets.Count-1;i>=0;i--)if(Bullets[i].Hostile&&Distance(X,Y,Bullets[i].X,Bullets[i].Y)<160)Bullets.RemoveAt(i);
        }
        private void Fire()
        {
            if(Carrying)return;
            float nx=(float)Math.Cos(aimAngle),ny=(float)Math.Sin(aimAngle);
            if(Bullets.Count<220)Bullets.Add(new Bullet{X=X+nx*15,Y=Y+ny*15,VX=nx*430,VY=ny*430,Damage=Save.Difficulty==0?34:27,Life=2.5f});
            TotalShots++;Cue("shot");
        }
        private Quest FindQuest(string id){foreach(Quest q in Quests)if(q.Id==id)return q;return null;}
        private bool QuestAllows(string id){Quest q=FindQuest(id);return q==null||q.Active&&!q.Done;}
        private void FindInteraction(out WorldItem item,out Npc npc)
        {
            item=null;npc=null;float nearest=InteractionRadius;
            foreach(WorldItem i in Items)
            {
                if(!i.Active||i.Collected||!QuestAllows(i.QuestId))continue;
                float distance=Distance(X,Y,i.X,i.Y);
                if(distance<nearest){nearest=distance;item=i;npc=null;}
            }
            foreach(Npc n in Npcs)
            {
                if(!n.Active)continue;float distance=Distance(X,Y,n.X,n.Y);
                if(distance<nearest){nearest=distance;npc=n;item=null;}
            }
        }
        public void Interact()
        {
            if(State!=GameState.Playing)return;if(RhythmMode){RhythmTap();return;}
            if(ReadyToExit()&&Distance(X,Y,ExitX,ExitY)<InteractionRadius){CompleteStage();return;}
            WorldItem item;Npc npc;FindInteraction(out item,out npc);
            if(item!=null){UseItem(item);UpdatePrompt();return;}
            if(npc!=null){Talk(npc);UpdatePrompt();return;}
            if(Carrying){DropCargo();UpdatePrompt();return;}
            if(Distance(X,Y,ExitX,ExitY)<InteractionRadius)Say("Antes de partir: "+CurrentObjective());
            else Say("Siga os marcadores do mapa. Use [F] para conversar, pegar itens e acionar painéis; [J] abre as missões.");
        }
        private void UseItem(WorldItem i)
        {
            if(i.Kind=="purple-door")
            {
                if(Save.QuestFlags.Contains("masp.vinyl")&&Save.QuestFlags.Contains("galeria.zine")&&Save.QuestFlags.Contains("augusta.invite"))
                {
                    if(!Save.SecretUnlocked){Save.SecretUnlocked=true;SaveProgress();Cue("secret");Say("A porta roxa se abriu! Madame Satã está disponível na seleção de capítulos.");History.Add("Madame Satã: capítulo secreto desbloqueado.");}
                    else Say("Madame Satã já está na seleção de capítulos. A noite não acaba aqui!");
                }
                else Say("Para abrir a porta roxa, reúna três lembranças: o vinil do MASP, o fanzine da Galeria e o convite do Hangar.");return;
            }
            Quest q=FindQuest(i.QuestId);
            if(i.Kind=="checkpoint"||q!=null&&q.Type=="circuit")
            {
                if(Distance(X,Y,i.X,i.Y)<38)VisitCheckpoint(i,q);
                else Say("Passe pelo ponto indicado na rota. A aproximação confirma sua passagem.");return;
            }
            if(i.Kind=="cargo"||q!=null&&q.Type=="delivery")
            {
                if(Carrying){Say("Você já está levando "+CarriedItem.Name+". Entregue esse volume ou use [G] para apoiá-lo antes de pegar outro.");return;}
                if(q==null||!q.Active||q.Done)return;
                CarriedItem=i;i.Collected=true;i.Active=false;dashTime=0;Cue("pickup");
                Npc destination=DeliveryTarget;
                Say("Levando "+i.Name+". "+(destination==null?"Procure o responsável pela entrega.":"Entregue para "+destination.Name+" usando [F].")+" [G] apoia o volume no chão.");FocusOnObjective();return;
            }
            if(i.Kind.StartsWith("switch"))
            {
                int id;int.TryParse(i.Kind.Substring(6),out id);int step=switchSteps.ContainsKey(i.QuestId)?switchSteps[i.QuestId]:0;int[] order={0,2,1};
                if(step>=3){Say("A sequência já está completa.");return;}
                if(id==order[step]){step++;switchSteps[i.QuestId]=step;SwitchProgress=step;if(id==0)SwitchA=1;if(id==1)SwitchB=1;if(id==2)SwitchC=1;SetProgress(q,step);Cue("switch");Say("Painel "+i.Name+" ligado. "+step+"/3");}
                else{switchSteps[i.QuestId]=0;SwitchProgress=SwitchA=SwitchB=SwitchC=0;if(q!=null)q.Current=0;Cue("hit");AddEnemy(X+130,Y,1,-1);Say("Deu curto! Comece de novo: SOL, depois RAIO e, por último, LUA.");}return;
            }
            if(i.Kind=="rhythm"){BeginRhythm(i.QuestId);return;}
            i.Collected=true;i.Active=false;Cue("pickup");Burst(i.X,i.Y,Color.Gold,15,100);
            if(i.Kind=="heal"){HP=Math.Min(MaxHP,HP+38);Say("Uma água e uma pausa rápida: +38 de energia.");return;}
            if(i.Kind=="repair"){ObjectiveHP=Math.Min(100,ObjectiveHP+30);foreach(Npc n in Npcs)if(n.Role=="escort")n.HP=Math.Min(100,n.HP+25);Cue("repair");Say("Cabos e fita resolveram: o equipamento recuperou 30 de integridade.");return;}
            Collected++;Score+=70;Fans+=2;if(i.Secret){secretThisRun=true;Save.Secrets[Stage]=true;}
            if(q!=null&&q.Active)SetProgress(q,q.Current+1);
            Say("Você pegou: "+i.Name+(q==null?".":" ("+q.Current+"/"+q.Target+")."));
        }
        private void Talk(Npc n)
        {
            Dialogue=n.Name+": "+n.Text;Say(Dialogue);Quest q=FindQuest(n.QuestId);
            if(q!=null&&(!q.Active||q.Done))return;
            if(n.Role=="delivery")
            {
                if(!Carrying){Say(n.Name+": traga um dos volumes marcados no mapa. Recebo um de cada vez.");return;}
                if(CarriedQuestId!=n.QuestId){Say(n.Name+": esse volume está destinado a outra pessoa. Confira o marcador no mapa.");return;}
                string delivered=CarriedItem.Name;CarriedItem=null;Collected++;Score+=70;Fans+=2;
                SetProgress(q,q.Current+1);Cue("pickup");Say("Entrega confirmada: "+delivered+" com "+n.Name+". "+q.Current+"/"+q.Target+" entregas.");FocusOnObjective();return;
            }
            if(n.Role=="repair")
            {
                if(Carrying){Say("Apoie o equipamento com [G] antes de fazer o reparo.");return;}
                Say(n.Done?n.Name+": este reparo já está pronto.":"Segure [F] ou [E] ao lado de "+n.Name+" para concluir o reparo. Você pode fazer uma pausa e continuar depois.");return;
            }
            if(n.Role=="escort")
            {
                n.Following=true;EscortStarted=true;Cue("quest");Say(n.Name+" está a caminho. Acompanhe de perto e mantenha o trajeto livre.");return;
            }
            if(n.Role=="rhythm"){BeginRhythm(n.QuestId);return;}
            if(n.Role=="defend"){FocusX=n.X;FocusY=n.Y;Say(n.Name+": fique por perto, afaste os sabotadores e procure as caixas de reparo quando precisar.");return;}
            if(q!=null&&q.Type=="interact"&&!n.Done){n.Done=true;Recruited++;SetProgress(q,q.Current+1);Cue("quest");}
        }
        private void SetProgress(Quest q,int value)
        {
            if(q==null||q.Done)return;q.Current=Math.Min(q.Target,value);
            if(q.Current<q.Target)return;q.Done=true;q.Active=false;Score+=q.Optional?220:150;Fans+=q.Optional?20:12;Cue("quest");
            History.Add(q.Name+" — "+q.Reward);Say("MISSÃO CONCLUÍDA: "+q.Name+" | "+q.Reward);PromptTime=2;PromptShake=.7f;
            if(q.Optional)OptionalDone=true;if(q.Secret)secretThisRun=true;
            if(!String.IsNullOrEmpty(q.Flag)&&!Save.QuestFlags.Contains(q.Flag)){Save.QuestFlags.Add(q.Flag);SaveProgress();}
            FocusOnObjective();
        }
        public void DropCargo()
        {
            if(State!=GameState.Playing||RhythmMode||!Carrying)return;WorldItem item=CarriedItem;CarriedItem=null;
            item.X=X;item.Y=Y;item.Collected=false;item.Active=true;
            Say("Volume apoiado: "+item.Name+". Use [F] para pegar novamente.");FocusOnObjective();
        }
        private void UpdateRepair(float dt,bool held)
        {
            RepairTargetId="";RepairProgress=0;if(RhythmMode||Carrying)return;
            WorldItem item;Npc npc;FindInteraction(out item,out npc);
            if(npc==null||npc.Role!="repair"||npc.Done)return;Quest q=FindQuest(npc.QuestId);
            if(q==null||!q.Active||q.Done||q.Type!="repair")return;
            RepairTargetId=npc.Id;
            float amount=repairAmounts.ContainsKey(npc.Id)?repairAmounts[npc.Id]:0;RepairProgress=amount;
            if(!held)return;
            amount=Math.Min(RepairDuration,amount+dt);repairAmounts[npc.Id]=amount;RepairProgress=amount;
            if(amount+0.0001f<RepairDuration)return;
            npc.Done=true;SetProgress(q,q.Current+1);Cue("repair");
            Say(npc.Name+": reparo concluído. "+q.Current+"/"+q.Target+" pontos prontos.");
        }
        private void VisitCheckpoint(WorldItem item,Quest q)
        {
            if(q==null||!q.Active||q.Done||q.Type!="circuit")return;
            int dot=item.Id.LastIndexOf('.'),number;
            if(dot<0||!Int32.TryParse(item.Id.Substring(dot+1),out number)||number!=q.Current+1)return;
            item.Collected=true;item.Active=false;SetProgress(q,q.Current+1);Cue("quest");
            Say(q.Done?"Percurso conferido. Todos os pontos foram visitados.":"Ponto "+number+" confirmado. Siga para o ponto "+(number+1)+".");FocusOnObjective();
        }
        private Npc DefenseTarget(Quest q)
        {
            foreach(Npc npc in Npcs)if(npc.Active&&npc.Role=="defend"&&(npc.QuestId==q.Id||!String.IsNullOrEmpty(q.TargetId)&&npc.Id==q.TargetId))return npc;
            return null;
        }
        private void UpdateQuests(float dt)
        {
            if(State!=GameState.Playing)return;DefensePaused=false;DefensePauseReason="";
            foreach(Quest q in Quests)
            {
                if(!q.Active||q.Done)continue;
                if(q.Type=="defend")
                {
                    Npc point=DefenseTarget(q);string paused="";
                    if(RhythmMode)paused="A proteção continua depois do refrão.";
                    else if(point==null)paused="Localize o ponto que precisa de proteção.";
                    else if(Distance(X,Y,point.X,point.Y)>220)paused="Volte para o ponto marcado: "+point.Name+".";
                    else foreach(Enemy enemy in Enemies)if(Distance(enemy.X,enemy.Y,point.X,point.Y)<=90){paused="Afaste os rivais do ponto marcado para continuar.";break;}
                    if(paused!=""){DefensePaused=true;DefensePauseReason=paused;continue;}
                    q.Elapsed+=dt;float duration=q.Duration>0?q.Duration:q.Target;
                    SetProgress(q,(int)Math.Min(q.Target,q.Elapsed/duration*q.Target));DefendTime=q.Elapsed;continue;
                }
                if(RhythmMode&&q.Type=="survive")continue;q.Elapsed+=dt;
                if(q.Type=="survive")
                {float duration=q.Duration>0?q.Duration:q.Target;SetProgress(q,(int)Math.Min(q.Target,q.Elapsed/duration*q.Target));DefendTime=q.Elapsed;}
                if(q.Type=="explore"||q.Type=="circuit")
                {
                    foreach(WorldItem item in Items)
                    {
                        if(!item.Active||item.Collected||item.QuestId!=q.Id||Distance(X,Y,item.X,item.Y)>=38)continue;
                        if(q.Type=="circuit")VisitCheckpoint(item,q);
                        else {item.Collected=true;item.Active=false;SetProgress(q,q.Current+1);Cue("quest");}
                    }
                }
                if(q.Type=="timed"&&q.Duration>0&&q.Elapsed>q.Duration){q.Active=false;History.Add("Prazo encerrado: "+q.Name);}
            }
            bool mandatory=true;foreach(Quest q in Quests)if(!q.Optional&&q.Act==Act&&!q.Done)mandatory=false;
            float gate=Stages[Stage].MinSeconds/3f*Act;
            if(mandatory&&Time+0.001f>=gate&&Act<3)
            {
                Act++;ActElapsed=0;ObjectiveHP=Math.Max(ObjectiveHP,75);Enemies.RemoveAll(delegate(Enemy e){return e.Kind!=3;});Bullets.Clear();
                ActivateAct();Cue("act");PromptTime=3;PromptShake=.9f;StartCutscene(Act);return;
            }
            if(mandatory&&Act==3&&Time>=Stages[Stage].MinSeconds&&Stage==7&&!RhythmMode&&AllRequiredDone())
                SayOnceReady();
        }
        private bool readyAnnounced;
        private void SayOnceReady(){if(readyAnnounced)return;readyAnnounced=true;Say("O festival está pronto! Vá até a saída indicada no mapa para encerrar o show.");}
        private bool AllRequiredDone(){foreach(Quest q in Quests)if(!q.Optional&&!q.Done)return false;return true;}
        public bool ReadyToExit(){return Act==3&&Time+0.001f>=Stages[Stage].MinSeconds&&AllRequiredDone()&&!RhythmMode;}
        private void UpdateSpawning(float dt)
        {
            spawnClock-=dt;if(spawnClock>0||Enemies.Count>=22||RhythmMode)return;
            spawnClock=(Save.Difficulty==0?3.8f:Save.Difficulty==2?2.2f:3.0f)/(Act==3?1.25f:1);
            float angle=Random(0,6.283185f),distance=Random(320,430);float x=Clamp(X+(float)Math.Cos(angle)*distance,28,WorldWidth-28),y=Clamp(Y+(float)Math.Sin(angle)*distance,28,WorldHeight-28);
            for(int i=0;i<12&&!CanOccupy(x,y,12);i++){angle+=.55f;x=Clamp(X+(float)Math.Cos(angle)*distance,28,WorldWidth-28);y=Clamp(Y+(float)Math.Sin(angle)*distance,28,WorldHeight-28);}
            if(CanOccupy(x,y,12))AddEnemy(x,y,Act==1?rng.Next(2):rng.Next(3),-1);
            if(repairClock<=0)
            {
                repairClock=22;
                Items.RemoveAll(delegate(WorldItem item){return item.Collected&&(item.Id.StartsWith("drop")||item.Id.StartsWith("supply"));});
                if(DynamicItemCount()<120&&Items.Count<180)Items.Add(new WorldItem{Id="supply"+Time,Kind=ObjectiveHP<65?"repair":"heal",Name="Suprimento da equipe",X=Clamp(X+Random(-100,100),25,WorldWidth-25),Y=Clamp(Y+Random(-100,100),25,WorldHeight-25),Act=Act,Active=true});
                if(Items.Count>180)Items.RemoveAll(delegate(WorldItem item){return item.Collected&&item.Id.StartsWith("drop");});
            }
        }
        private void AddEnemy(float x,float y,int kind,int bossId)
        {
            if(Enemies.Count>=26)return;float scale=Save.Difficulty==0?.78f:Save.Difficulty==2?1.2f:1;
            float hp=kind==3?(bossId==2?3600:bossId==1?2800:2400):kind==1?110:kind==2?75:58;
            Enemy e=new Enemy{X=Clamp(x,25,WorldWidth-25),Y=Clamp(y,25,WorldHeight-25),Kind=kind,BossId=bossId,Radius=kind==3?25:kind==1?15:11,HP=hp*scale,MaxHP=hp*scale,Speed=(kind==3?40:kind==1?43:kind==2?48:68)*scale,Cooldown=kind==3?2:1,Phase=Random(0,6),Id=kind==3?"boss"+bossId:"trava"+kind,Name=kind==3?(bossId==0?"Rei do Chiado":bossId==1?"Dono da Lista":"Maestro do Silêncio"):kind==0?"Roadie da Trava-Som":kind==1?"Segurança da lista":"Técnico de chiado"};
            if(!CanOccupy(e.X,e.Y,e.Radius)){e.X=X+120;e.Y=Y;for(int i=0;i<20&&!CanOccupy(e.X,e.Y,e.Radius);i++){e.X=Clamp(X+Random(-220,220),30,WorldWidth-30);e.Y=Clamp(Y+Random(-220,220),30,WorldHeight-30);}}
            Enemies.Add(e);
        }
        private void UpdateEnemies(float dt)
        {
            for(int i=Enemies.Count-1;i>=0;i--)
            {
                Enemy e=Enemies[i];e.Cooldown-=dt;e.Slow=Math.Max(0,e.Slow-dt);e.PhaseTime+=dt;e.GuardBrokenTime=Math.Max(0,e.GuardBrokenTime-dt);e.Guarding=e.Kind==1&&e.GuardBrokenTime<=0;
                if(e.Kind==3){UpdateBoss(e,dt);continue;}
                float tx=X,ty=Y;Npc objective=null;
                foreach(Npc n in Npcs)if(n.Active&&!n.Done&&(n.Role=="defend"||n.Following)&&QuestAllows(n.QuestId)&&i%3==0){objective=n;tx=n.X;ty=n.Y;break;}
                float distance=Distance(tx,ty,e.X,e.Y);e.Angle=(float)Math.Atan2(ty-e.Y,tx-e.X);
                if(e.Kind==1&&e.ChargeTime>0)
                {
                    e.ChargeTime-=dt;MoveEnemy(e,e.ChargeVX*dt,e.ChargeVY*dt);
                    if(Distance(X,Y,e.X,e.Y)<e.Radius+14)DamagePlayer(10);
                    if(e.ChargeTime<=0){e.Charging=false;e.GuardBrokenTime=1.5f;}continue;
                }
                if(e.Telegraph>0)
                {
                    e.Telegraph=Math.Max(0,e.Telegraph-dt);e.TelegraphTime=e.Telegraph;
                    if(e.Telegraph<=0)
                    {
                        float attackAngle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);
                        if(e.Kind==1){e.ChargeVX=(float)Math.Cos(attackAngle)*290;e.ChargeVY=(float)Math.Sin(attackAngle)*290;e.ChargeTime=.38f;e.Charging=true;}
                        else EnemyShot(e,attackAngle,185,7);
                    }
                    continue;
                }
                if(e.Kind==1&&distance<180&&distance>55&&e.Cooldown<=0)
                {e.Telegraph=e.TelegraphTime=.65f;e.TelegraphX=tx;e.TelegraphY=ty;e.TelegraphRadius=32;e.AttackName="INVESTIDA DA PRANCHETA";e.Cooldown=4;continue;}
                if(e.Kind==2&&distance<320&&e.Cooldown<=0)
                {e.Telegraph=e.TelegraphTime=.7f;e.TelegraphX=tx;e.TelegraphY=ty;e.TelegraphRadius=30;e.AttackName="TESTE DE CHIADO";e.Cooldown=2.8f;continue;}
                if(distance>(e.Kind==2?190:e.Radius+15))MoveEnemy(e,(float)Math.Cos(e.Angle)*e.Speed*(e.Slow>0?.4f:1)*dt,(float)Math.Sin(e.Angle)*e.Speed*(e.Slow>0?.4f:1)*dt);
                if(distance<e.Radius+24&&e.Cooldown<=0)
                {
                    e.Cooldown=1.3f;
                    if(objective!=null){if(objective.Role=="defend")ObjectiveHP-=2;else{objective.HP-=2.5f;ObjectiveHP=Math.Min(ObjectiveHP,objective.HP);}Burst(tx,ty,Color.Orange,6,40);}
                    else DamagePlayer(e.Kind==1?9:6);
                }
            }
        }
        private void MoveEnemy(Enemy e,float dx,float dy)
        {
            if(CanOccupy(e.X+dx,e.Y,e.Radius*.7f))e.X+=dx;else
            {float sign=e.Y<Y?1:-1;if(CanOccupy(e.X,e.Y+sign*Math.Abs(dx),e.Radius*.7f))e.Y+=sign*Math.Abs(dx);}
            if(CanOccupy(e.X,e.Y+dy,e.Radius*.7f))e.Y+=dy;else
            {float sign=e.X<X?1:-1;if(CanOccupy(e.X+sign*Math.Abs(dy),e.Y,e.Radius*.7f))e.X+=sign*Math.Abs(dy);}
        }
        private void UpdateBoss(Enemy e,float dt)
        {
            int phase=e.HP>e.MaxHP*.67f?1:e.HP>e.MaxHP*.34f?2:3;
            if(phase>e.BossPhase){e.BossPhase=phase;e.Cooldown=.6f;e.Invulnerable=true;e.PhaseTime=0;Cue("bossphase");Say(e.Name+" — FASE "+phase+"! "+(phase==2?"Agora ele combina ataques. Observe as marcas e aproveite as aberturas.":"Última fase: desvie dos golpes e responda nas aberturas!"));}
            e.VulnerableTime=Math.Max(0,e.VulnerableTime-dt);
            e.Invulnerable=e.PhaseTime<.8f||(e.BossId!=2&&e.VulnerableTime<=0);e.Guarding=e.Invulnerable;
            e.Angle=(float)Math.Atan2(Y-e.Y,X-e.X);
            if(e.ChargeTime>0){e.ChargeTime-=dt;if(e.ChargeTime<=0)e.Charging=false;MoveEnemy(e,e.ChargeVX*dt,e.ChargeVY*dt);if(Distance(X,Y,e.X,e.Y)<e.Radius+14)DamagePlayer(18);return;}
            if(e.Telegraph>0)
            {
                e.Telegraph=Math.Max(0,e.Telegraph-dt);e.TelegraphTime=e.Telegraph;
                if(e.Telegraph<=0)ExecuteBossAttack(e);return;
            }
            float distance=Distance(X,Y,e.X,e.Y);if(distance>220)MoveEnemy(e,(float)Math.Cos(e.Angle)*e.Speed*dt,(float)Math.Sin(e.Angle)*e.Speed*dt);
            if(distance<45)DamagePlayer(11);
            if(e.Cooldown>0)return;
            if(e.BossId==1&&e.BossPhase==1)e.AttackPattern=e.AttackPattern==2?0:2;
            else e.AttackPattern=(e.AttackPattern+1)%(e.BossPhase==1?2:3);
            e.Telegraph=e.TelegraphTime=e.BossPhase==3?.75f:e.BossId==1?.95f:1.15f;
            e.TelegraphX=X;e.TelegraphY=Y;e.TelegraphRadius=e.AttackPattern==0?72:e.AttackPattern==1?105:135;
            e.AttackName=e.AttackPattern==0?"ATENÇÃO AO CHÃO":e.AttackPattern==1?"ONDA DE CHIADO":e.BossId==0?"PAREDE DE CHIADO":"ABRAM CAMINHO";Cue("prompt");
        }
        private void ExecuteBossAttack(Enemy e)
        {
            e.Cooldown=3.2f-e.BossPhase*.55f;
            e.VulnerableTime=e.BossId==1?(e.AttackPattern==2?2.4f:.65f):1.45f;
            if(e.AttackPattern==0)
            {
                if(Distance(X,Y,e.TelegraphX,e.TelegraphY)<e.TelegraphRadius)DamagePlayer(18);
                Burst(e.TelegraphX,e.TelegraphY,Color.FromArgb(255,100,140),30,150);
                if(e.BossPhase>=2)for(int n=0;n<e.BossPhase*4;n++)EnemyShot(e,n*6.283185f/(e.BossPhase*4),175+e.BossPhase*25,8);
            }
            else if(e.AttackPattern==1)
            {
                float fanAngle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);
                int count=5+e.BossPhase*2;for(int n=0;n<count;n++)EnemyShot(e,fanAngle+(n-(count-1)*.5f)*.14f,170+e.BossPhase*25,8);
                if(e.BossId==0&&e.BossPhase>=2&&Enemies.Count<18){AddEnemy(e.X-60,e.Y,2,-1);AddEnemy(e.X+60,e.Y,0,-1);}
            }
            else if(e.BossId==0)
            {
                // Four crossed channels create moving gaps instead of another charge.
                for(int n=0;n<4;n++)for(int offset=-1;offset<=1;offset++)EnemyShot(e,n*1.570796f+offset*.12f,245,9);
                if(Enemies.Count<18)AddEnemy(e.X+80,e.Y,2,-1);
            }
            else
            {
                float angle=(float)Math.Atan2(e.TelegraphY-e.Y,e.TelegraphX-e.X);e.ChargeVX=(float)Math.Cos(angle)*390;e.ChargeVY=(float)Math.Sin(angle)*390;e.ChargeTime=.8f;e.Charging=true;
                if(e.BossId==2){for(int n=0;n<16;n++)EnemyShot(e,n*.392699f,240,9);if(Enemies.Count<18){AddEnemy(e.X-80,e.Y,2,-1);AddEnemy(e.X+80,e.Y,0,-1);}}
            }
            Cue("boss");
        }
        private void EnemyShot(Enemy e,float angle,float speed,float damage)
        {if(Bullets.Count<220)Bullets.Add(new Bullet{X=e.X,Y=e.Y,VX=(float)Math.Cos(angle)*speed,VY=(float)Math.Sin(angle)*speed,Life=6,Damage=damage,Hostile=true});}
        private void UpdateBullets(float dt)
        {
            for(int i=Bullets.Count-1;i>=0;i--)
            {
                Bullet b=Bullets[i];b.X+=b.VX*dt;b.Y+=b.VY*dt;b.Life-=dt;bool remove=b.Life<=0||!CanOccupy(b.X,b.Y,1);
                if(!remove&&b.Hostile&&Distance(b.X,b.Y,X,Y)<13){DamagePlayer(b.Damage);remove=true;}
                if(!remove&&!b.Hostile)
                    for(int j=Enemies.Count-1;j>=0;j--)
                    {
                        Enemy e=Enemies[j];if(Distance(e.X,e.Y,b.X,b.Y)>e.Radius+4)continue;
                        float incoming=b.Damage;
                        if(e.Kind==1&&e.GuardBrokenTime<=0&&b.VX*(float)Math.Cos(e.Angle)+b.VY*(float)Math.Sin(e.Angle)<0)incoming*=.2f;
                        ApplyDamage(e,incoming);e.Slow=Math.Max(e.Slow,.45f);Burst(b.X,b.Y,Color.Gold,4,55);remove=true;
                        if(e.HP<=0){Kill(j);if(RhythmMode)return;}break;
                    }
                if(remove&&i<Bullets.Count)Bullets.RemoveAt(i);
            }
        }
        private void ApplyDamage(Enemy e,float damage)
        {
            if(e.Invulnerable)return;
            // A huge hit cannot bypass an entire boss phase; each new attack set gets a turn.
            float floor=e.Kind==3&&e.BossPhase<3?e.MaxHP*(e.BossPhase==1?.665f:.335f):0;
            e.HP=Math.Max(floor,e.HP-damage);
        }
        private void Kill(int index)
        {
            Enemy e=Enemies[index];Enemies.RemoveAt(index);Kills++;Combo++;comboClock=3.5f;int mult=1+Math.Min(4,Combo/5);Score+=(e.Kind==3?1200:e.Kind==1?90:50)*mult;Fans+=e.Kind==3?80:2;
            Burst(e.X,e.Y,e.Kind==3?Color.Violet:Color.Gold,e.Kind==3?48:13,160);Cue("pickup");
            foreach(Quest q in Quests)if(q.Active&&!q.Done&&q.Type=="kill"&&(String.IsNullOrEmpty(q.TargetId)||q.TargetId==e.Id))SetProgress(q,q.Current+1);
            if(Kills%6==0&&DynamicItemCount()<120&&Items.Count<170)Items.Add(new WorldItem{Id="drop"+Kills,Kind=Kills%12==0?"repair":"heal",Name="Suprimento recuperado",X=e.X,Y=e.Y,Act=Act,Active=true});
            if(e.Kind!=3)return;BossDefeated=true;Cue("quest");History.Add("Chefe vencido: "+e.Name);
            foreach(Quest q in Quests)if(q.Active&&q.Type=="boss")SetProgress(q,q.Current+1);
            Say(e.Name+" recuou. O caminho está livre!");
            foreach(Quest q in Quests)if(q.Active&&q.Type=="rhythm"&&!q.Optional){BeginRhythm(q.Id);break;}
        }
        private void DamagePlayer(float damage)
        {
            if(Invulnerable>0||State!=GameState.Playing)return;if(Save.Difficulty==0)damage*=.65f;
            HP-=damage;DamageTaken+=damage;Invulnerable=.65f;Shake=2.5f;Cue("hit");Burst(X,Y,Color.OrangeRed,9,70);
        }
        private void UpdateEscorts(float dt)
        {
            foreach(Npc n in Npcs)
            {
                if(!n.Active||!n.Following||n.Done)continue;Quest q=FindQuest(n.QuestId);if(q==null||!q.Active)continue;
                if(Distance(X,Y,n.X,n.Y)<240)
                {
                    float dx=n.GoalX-n.X,dy=n.GoalY-n.Y,len=Length(dx,dy),step=57*dt;
                    if(len<25){n.Done=true;n.Following=false;SetProgress(q,q.Target);Score+=150;Say(n.Name+" chegou em segurança!");continue;}
                    float mx=dx/len*step,my=dy/len*step;
                    if(CanOccupy(n.X+mx,n.Y,10))n.X+=mx;else if(CanOccupy(n.X,n.Y+(dy>=0?step:-step),10))n.Y+=dy>=0?step:-step;
                    if(CanOccupy(n.X,n.Y+my,10))n.Y+=my;else if(CanOccupy(n.X+(dx>=0?step:-step),n.Y,10))n.X+=dx>=0?step:-step;
                }
                if(n.HP<=0)Defeat(n.Name+" ficou sem energia. Na próxima tentativa, acompanhe de perto e use os reparos.");
                EscortProgress=q.Current;
            }
        }
        private void UpdateHazards()
        {
            foreach(Obstacle o in Obstacles)
            {
                string kind=(o.Kind??"").ToLowerInvariant();if(kind!="hazard"&&kind!="cable"&&kind!="short"&&kind!="track")continue;
                float phase=(HazardClock+(o.X+o.Y)*.003f)%5;
                if(phase>3.8f&&X>o.X-8&&X<o.X+o.W+8&&Y>o.Y-8&&Y<o.Y+o.H+8)DamagePlayer(9);
            }
        }
        private void BeginRhythm(string questId)
        {
            if(RhythmMode)return;if(Carrying){Say("Apoie o equipamento com [G] antes de tocar o refrão.");return;}RepairTargetId="";RepairProgress=0;rhythmQuest=questId;RhythmMode=true;RhythmTime=-2;RhythmBeat=-1;RhythmHits=RhythmMisses=0;BeatPhase=0;rhythmTapped=beatCue=false;
            Bullets.Clear();Enemies.RemoveAll(delegate(Enemy e){return e.Kind!=3;});Say("Prepare o refrão: aperte [F] ou ESPAÇO quando a marca passar pelo centro. Acerte pelo menos 8 de 12 batidas.");Cue("quest");
        }
        private void UpdateRhythm(float dt)
        {
            RhythmTime+=dt;if(RhythmTime<0)return;int beat=(int)Math.Floor(RhythmTime/.6f);BeatPhase=(RhythmTime%.6f)/.6f;
            if(beat!=RhythmBeat)
            {
                if(RhythmBeat>=0&&!rhythmTapped)RhythmMisses++;RhythmBeat=beat;rhythmTapped=beatCue=false;
                if(beat>=12)
                {
                    Quest q=FindQuest(rhythmQuest);
                    if(RhythmHits>=Math.Min(8,q==null?8:q.Target)){if(q!=null)SetProgress(q,q.Target);RhythmMode=false;Say("Boa! A cidade respondeu ao refrão!");return;}
                    RhythmTime=-2;RhythmBeat=-1;RhythmHits=RhythmMisses=0;BeatPhase=0;Say("Mais um ensaio! Toque quando a marca passar no centro.");return;
                }
            }
            if(BeatPhase>=.5f&&!beatCue){beatCue=true;Cue("rhythm");}
        }
        public void RhythmTap()
        {
            if(State!=GameState.Playing||!RhythmMode||RhythmTime<0||RhythmBeat>=12||rhythmTapped)return;rhythmTapped=true;
            if(BeatPhase>=.28f&&BeatPhase<=.72f){RhythmHits++;Score+=65;Fans+=4;Burst(X,Y,Color.Gold,14,130);Cue("quest");}else{RhythmMisses++;Cue("hit");}
        }
        private void FocusOnObjective()
        {
            FocusX=ExitX;FocusY=ExitY;
            Npc destination=DeliveryTarget;if(destination!=null){FocusX=destination.X;FocusY=destination.Y;return;}
            foreach(Quest q in Quests)
            {
                if(!q.Active||q.Optional||q.Done)continue;
                foreach(WorldItem i in Items)if(i.Active&&!i.Collected&&i.QuestId==q.Id)
                {
                    if(q.Type=="circuit"){int number,dot=i.Id.LastIndexOf('.');if(dot<0||!Int32.TryParse(i.Id.Substring(dot+1),out number)||number!=q.Current+1)continue;}
                    if(q.Type=="sequence"||q.Type=="switch"){int[] order={0,2,1};if(q.Current>=order.Length||i.Kind!="switch"+order[q.Current])continue;}
                    FocusX=i.X;FocusY=i.Y;return;
                }
                foreach(Npc n in Npcs)if(n.Active&&!n.Done&&n.QuestId==q.Id){FocusX=n.X;FocusY=n.Y;return;}
                foreach(Enemy e in Enemies)if(q.Type=="boss"&&e.Kind==3){FocusX=e.X;FocusY=e.Y;return;}
            }
        }
        private string CurrentObjective()
        {
            foreach(Quest q in Quests)if(q.Active&&!q.Optional&&!q.Done)return q.Name+" "+q.Current+"/"+q.Target;
            string[] reasons=Stages[Stage].WaitReasons;
            if(reasons!=null&&Act>0&&Act<=reasons.Length&&!String.IsNullOrEmpty(reasons[Act-1]))return reasons[Act-1];
            return "A equipe está concluindo os preparativos desta etapa.";
        }
        private void UpdateStatus()
        {
            if(ReadyToExit()){Status="CAPÍTULO CONCLUÍDO! Vá até a saída e use [F]";FocusX=ExitX;FocusY=ExitY;return;}
            float gate=Stages[Stage].MinSeconds/3f*Act;Status="ATO "+Act+"/3 | "+CurrentObjective()+" | etapa: "+(int)Math.Max(0,gate-Time)+"s";
            if(DefensePaused)Status="Proteção em pausa: "+DefensePauseReason;
            if(Carrying)Status="Levando "+CarriedItem.Name+". [G] apoia o volume para você tocar.";
            if(RhythmMode)Status="REFRÃO "+RhythmHits+"/8 | batida "+Math.Min(12,RhythmBeat+1)+"/12";
            FocusOnObjective();
        }
        private void UpdatePrompt()
        {
            string prompt="",promptKey="";
            if(RhythmMode){prompt="[F] / ESPAÇO — toque no centro";promptKey="rhythm";}
            else if(ReadyToExit()&&Distance(X,Y,ExitX,ExitY)<InteractionRadius){prompt="[F] Seguir para o próximo capítulo";promptKey="exit";}
            else
            {
                WorldItem item;Npc npc;FindInteraction(out item,out npc);
                if(item!=null)
                {
                    promptKey="item:"+item.Id;Quest q=FindQuest(item.QuestId);
                    if(q!=null&&(q.Type=="sequence"||q.Type=="switch"))
                    {string[] next={"SOL","RAIO","LUA"};prompt="[F] "+item.Name+" — próximo: "+next[Math.Min(2,q.Current)];}
                    else if(q!=null&&q.Type=="circuit")prompt="Passe pelo ponto "+(q.Current+1)+" de "+q.Target+" da rota.";
                    else prompt="[F] "+(item.Kind=="purple-door"?"Porta roxa":item.Kind=="cargo"?"Levar "+item.Name:item.Name);
                }
                else if(npc!=null)
                {
                    promptKey="npc:"+(String.IsNullOrEmpty(npc.Id)?npc.Name:npc.Id);
                    if(npc.Role=="delivery"&&Carrying&&npc.QuestId==CarriedQuestId)prompt="[F] Entregar "+CarriedItem.Name+" para "+npc.Name;
                    else if(Carrying&&(npc.Role=="repair"||npc.Role=="rhythm"))prompt="[G] Apoie o equipamento para continuar";
                    else if(npc.Role=="repair"&&!npc.Done)
                    {float amount=repairAmounts.ContainsKey(npc.Id)?repairAmounts[npc.Id]:0;prompt="Segure [F] ou [E] para reparar: "+(int)(amount/RepairDuration*100)+"%";}
                    else prompt="[F] "+npc.Name;
                }
                else if(Carrying){prompt="[F] Apoiar "+CarriedItem.Name+" no chão";promptKey="drop:"+CarriedItem.Id;}
            }
            InteractionPrompt=prompt;
            if(promptKey!=""&&promptKey!=lastPrompt&&promptCooldown<=0){PromptTime=2;PromptShake=.6f;promptCooldown=1.8f;Cue("prompt");}
            lastPrompt=promptKey;
        }
        private void CompleteStage()
        {
            if(State!=GameState.Playing||!ReadyToExit())return;Stars=1+(OptionalDone?1:0)+(secretThisRun?1:0);Score+=300+(int)Math.Max(0,HP)*2;Fans+=60;
            Save.Completed[Stage]=true;Save.Secrets[Stage]|=secretThisRun;Save.BestScores[Stage]=Math.Max(Save.BestScores[Stage],Score);Save.BestStars[Stage]=Math.Max(Save.BestStars[Stage],Stars);Save.Stars[Stage]=Save.BestStars[Stage];
            if(Stage<7)Save.Unlocked=Math.Max(Save.Unlocked,Stage+2);Save.BestScore=Math.Max(Save.BestScore,Score);Save.TotalFans+=Fans;
            Award("Primeiro acorde");if(Stars==3)Award("Tres estrelas");if(Combo>=10)Award("Roda punk");if(Stage==7){Save.TotalWins++;Award("Festival de 2001");}if(Stage==8)Award("Depois da meia-noite");
            ResultText="CAPÍTULO CONCLUÍDO — "+Stars+"/3 estrelas | "+Score+" pontos | +"+Fans+" fãs. "+Stages[Stage].Reward;
            State=Stage==7||Stage==8?GameState.Victory:GameState.Results;Cue(State==GameState.Victory?"victory":"stage");SaveProgress();StartCutscene(4);
        }
        private int DynamicItemCount(){int total=0;foreach(WorldItem item in Items)if(item.Id.StartsWith("drop")||item.Id.StartsWith("supply"))total++;return total;}
        private void SaveProgress(){if(Persist!=null)Persist(Save);}
        private void Award(string name){if(Save.Achievements.Contains(name)||name=="Tres estrelas"&&Save.Achievements.Contains("Três estrelas"))return;Save.Achievements.Add(name);History.Add("Conquista: "+(name=="Tres estrelas"?"Três estrelas":name));}
        private void Defeat(string reason){if(State!=GameState.Playing)return;HP=Math.Max(0,HP);State=GameState.Defeat;ResultText=reason;Cue("death");}
        public void Retry(){StartStage(Stage);}
        public void NextStage(){if(Stage<7)StartStage(Stage+1);else State=GameState.Select;}
        public void TogglePause(){if(State==GameState.Playing)State=GameState.Pause;else if(State==GameState.Pause)State=GameState.Playing;}
        public void ToggleJournal(){if(State==GameState.Journal)State=JournalReturn;else if(State==GameState.Playing||State==GameState.Pause){JournalReturn=State;State=GameState.Journal;}}
        public void ToggleBestiary(){if(State==GameState.Bestiary)State=BestiaryReturn;else{BestiaryReturn=State;State=GameState.Bestiary;}}
        public void Menu(){State=GameState.Title;Dialogue="";}
        private void Burst(float x,float y,Color c,int count,float speed)
        {
            for(int i=0;i<count;i++){float a=Random(0,6.283185f),s=Random(speed*.25f,speed),life=Random(.2f,.6f);Particles.Add(new Particle{X=x,Y=y,VX=(float)Math.Cos(a)*s,VY=(float)Math.Sin(a)*s,Life=life,MaxLife=life,Color=c,Size=Random(1,4)});}
            if(Particles.Count>450)Particles.RemoveRange(0,Particles.Count-450);
        }
        private void UpdateParticles(float dt){for(int i=Particles.Count-1;i>=0;i--){Particle p=Particles[i];p.X+=p.VX*dt;p.Y+=p.VY*dt;p.Life-=dt;if(p.Life<=0)Particles.RemoveAt(i);}}
        private float Random(float min,float max){return min+(float)rng.NextDouble()*(max-min);}
        public static float Length(float x,float y){return (float)Math.Sqrt(x*x+y*y);}
        public static float Distance(float x,float y,float x2,float y2){return Length(x2-x,y2-y);}
        private static float Clamp(float v,float min,float max){return Math.Max(min,Math.Min(max,v));}
    }
}


// MODULE: Renderer.cs
namespace SuplaSP_a2f76d8d7360
{
    // Original pixel assets and camera renderer. No world-sized bitmap is kept;
    // tile/zone and object drawing is culled to the 640x312 visible rectangle.
    public sealed class GameRenderer : IDisposable
    {
        public int SelectedStage, SettingIndex, JournalScroll;
        public float AimX=320,AimY=180;
        private Graphics g;
        private float time,animateTime,previousTime,cameraX,cameraY,shakeX,shakeY;
        private int lastStage=-1;
        private bool reducedMotion;
        private readonly Dictionary<int,SolidBrush> brushes=new Dictionary<int,SolidBrush>();
        private static readonly Color Ink=Color.FromArgb(12,13,23),Cream=Color.FromArgb(249,239,215),Pink=Color.FromArgb(255,84,135),Cyan=Color.FromArgb(81,230,219),Gold=Color.FromArgb(255,211,82),Muted=Color.FromArgb(141,153,177);
        private static readonly string[] Titles={"VAO LIVRE DO MASP","GALERIA DO ROCK","ESTACAO REPUBLICA","SANTA IFIGENIA","HANGAR 110 / BOM RETIRO","ENSAIO NO BIXIGA","VALE DO ANHANGABAU","CONCRETO E DISTORCAO","MADAME SATA"};
        private static readonly string[] Destinations={"RECUPERE OS CASES E REUNA A EQUIPE","BUSQUE O MATERIAL DE DIVULGACAO","BUSQUE O AMPLIFICADOR NO METRO","CONSERTE O EQUIPAMENTO","LIBERE A ENTRADA DA BANDA","ENSAIE COM A BANDA","LEVE O EQUIPAMENTO AO PALCO","MONTE O PALCO E FACA O SHOW","PREPARE O SHOW SECRETO"};
        public GameRenderer() { }
        public PointF ScreenToWorld(float x,float y) { return new PointF(x+cameraX-shakeX,y-48+cameraY-shakeY); }
        public float CameraX {get{return cameraX;}}
        public float CameraY {get{return cameraY;}}
        private SolidBrush B(Color c)
        {
            int key=c.ToArgb();SolidBrush b;
            if(!brushes.TryGetValue(key,out b))
            {
                // Shapes consume brushes synchronously; safe bounded recycling.
                if(brushes.Count>=768){foreach(SolidBrush old in brushes.Values)old.Dispose();brushes.Clear();}
                b=new SolidBrush(c);brushes.Add(key,b);
            }
            return b;
        }
        private void R(Color c,float x,float y,float w,float h){if(w>0&&h>0)g.FillRectangle(B(c),(int)x,(int)y,(int)w,(int)h);}
        private void Line(Color c,int x1,int y1,int x2,int y2)
        {
            int dx=Math.Abs(x2-x1),sx=x1<x2?1:-1,dy=-Math.Abs(y2-y1),sy=y1<y2?1:-1,err=dx+dy;
            for(;;){R(c,x1,y1,1,1);if(x1==x2&&y1==y2)break;int e=2*err;if(e>=dy){err+=dy;x1+=sx;}if(e<=dx){err+=dx;y1+=sy;}}
        }
        private void Box(int x,int y,int w,int h,Color c){R(c,x,y,w,1);R(c,x,y+h-1,w,1);R(c,x,y,1,h);R(c,x+w-1,y,1,h);}
        private void Panel(int x,int y,int w,int h,Color accent){R(Color.FromArgb(242,19,22,35),x,y,w,h);Box(x,y,w,h,Color.FromArgb(61,69,94));R(accent,x,y,3,h);}
        private void Text(string s,int x,int y,Color c,int scale){T(s,x,y,c,scale);}
        private bool Visible(float x,float y,float w,float h){return x+w>=cameraX-26&&y+h>=cameraY-26&&x<=cameraX+666&&y<=cameraY+338;}
        private static float Clamp(float v,float lo,float hi){return Math.Max(lo,Math.Min(hi,v));}
        private static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
        private static float Distance(float x,float y,float a,float b){float dx=x-a,dy=y-b;return(float)Math.Sqrt(dx*dx+dy*dy);}
        public void Render(Graphics target,GameModel m,float uiTime)
        {
            g=target;time=uiTime;reducedMotion=m.Save.ReducedMotion;animateTime=reducedMotion?0:uiTime;
            g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.Half;g.Clear(Ink);
            if(m.State==GameState.Title){Title(m);return;}
            if(m.State==GameState.Select){Select(m);return;}
            if(m.State==GameState.Settings){Settings(m);return;}
            if(m.State==GameState.Credits){Credits();return;}
            if(m.State==GameState.Cutscene){Cutscene(m);return;}
            if(m.State==GameState.Bestiary){Bestiary(m);return;}
            World(m);
            if(m.State==GameState.Pause)Pause(m);
            else if(m.State==GameState.Journal)Journal(m);
            else if(m.State==GameState.Results)Results(m,false);
            else if(m.State==GameState.Defeat)Results(m,true);
            else if(m.State==GameState.Victory)Victory(m);
        }
        private void Camera(GameModel m)
        {
            float maxX=Math.Max(0,m.WorldWidth-640),maxY=Math.Max(0,m.WorldHeight-312);
            float tx=Clamp(m.X-320,0,maxX),ty=Clamp(m.Y-156,0,maxY);
            float dt=Clamp(time-previousTime,0,.1f);previousTime=time;
            if(lastStage!=m.Stage||reducedMotion||dt<=0){cameraX=tx;cameraY=ty;lastStage=m.Stage;}
            else {float t=1-(float)Math.Exp(-dt*12);cameraX+=(tx-cameraX)*t;cameraY+=(ty-cameraY)*t;}
            cameraX=(float)Math.Round(cameraX);cameraY=(float)Math.Round(cameraY);
            float shake=m.Save.Shake&&!reducedMotion?Math.Min(5,m.Shake):0;
            shakeX=(float)Math.Round(Math.Sin(time*79)*shake);shakeY=(float)Math.Round(Math.Cos(time*67)*shake);
        }
        private void World(GameModel m)
        {
            Camera(m);GraphicsState state=g.Save();g.SetClip(new Rectangle(0,48,640,312));
            g.TranslateTransform(-cameraX+shakeX,48-cameraY+shakeY);
            Floor(m);ZoneDetails(m);SceneDressing(m);Telegraphs(m);
            foreach(Obstacle o in m.Obstacles)if(Visible(o.X,o.Y,o.W,o.H))DrawObstacle(o,m);
            DrawExit(m);
            foreach(WorldItem item in m.Items)if(!item.Collected&&item.Active&&Visible(item.X-18,item.Y-23,36,46))Item(item,m);
            foreach(Npc npc in m.Npcs)if(npc.Active&&Visible(npc.X-22,npc.Y-28,44,50))NpcSprite(npc,m);
            foreach(Bullet b in m.Bullets)if(Visible(b.X-8,b.Y-8,16,16))
            {
                Color c=b.Hostile?Pink:Cyan;R(Color.FromArgb(60,c),b.X-3,b.Y-3,7,7);R(c,b.X-1,b.Y-1,3,3);
                float len=(float)Math.Sqrt(b.VX*b.VX+b.VY*b.VY);if(len>0)Line(c,(int)b.X,(int)b.Y,(int)(b.X-b.VX/len*6),(int)(b.Y-b.VY/len*6));
            }
            foreach(Enemy e in m.Enemies)if(Visible(e.X-36,e.Y-45,72,90))EnemySprite(e,m);
            bool walking=Math.Abs(m.X-playerPrevX)+Math.Abs(m.Y-playerPrevY)>.1f;playerPrevX=m.X;playerPrevY=m.Y;
            if(m.Invulnerable<=0||(int)(time*16)%2==0)Player((int)m.X,(int)m.Y,walking?(int)(animateTime*10)%2:0,m.PulseEffect>0,1,m.Carrying);
            if(m.PulseEffect>0)
            {
                int radius=(int)((1-m.PulseEffect/.45f)*145);
                for(int a=0;a<360;a+=6){double r=a*Math.PI/180;R(Gold,m.X+(float)Math.Cos(r)*radius,m.Y+(float)Math.Sin(r)*radius,2,2);}
            }
            foreach(Particle p in m.Particles)if(Visible(p.X,p.Y,p.Size,p.Size))
            {int alpha=(int)(Clamp(p.Life/Math.Max(.001f,p.MaxLife),0,1)*8)*28;R(Color.FromArgb(Math.Min(224,alpha),p.Color),p.X,p.Y,Math.Max(1,p.Size),Math.Max(1,p.Size));}
            if(m.State==GameState.Playing&&!m.RhythmMode&&!m.Carrying)
            {
                int ax=(int)m.AimX,ay=(int)m.AimY;Box(ax-4,ay-4,9,9,Cream);R(Pink,ax,ay,1,1);R(Cream,ax-7,ay,2,1);R(Cream,ax+6,ay,2,1);
            }
            g.Restore(state);Hud(m);Minimap(m);MissionFeedback(m);Interaction(m);
            if(m.MessageTime>0&&!String.IsNullOrEmpty(m.Message)&&m.State==GameState.Playing&&!m.RhythmMode)
            {
                Panel(90,58,460,37,Gold);Wrap(m.Message,100,66,440,Cream,1,10);
            }
            if(m.RhythmMode&&m.State==GameState.Playing)Rhythm(m);
        }
        private float playerPrevX,playerPrevY;
        private void Floor(GameModel m)
        {
            int stage=Clamp(m.Stage,0,8);StageDefinition def=Catalog.Stages[stage];
            Color baseColor=FloorColor(stage,"");R(baseColor,0,0,m.WorldWidth,m.WorldHeight);
            foreach(ZoneDefinition zone in def.Zones)if(Visible(zone.X,zone.Y,zone.W,zone.H))
                R(FloorColor(stage,zone.Kind),zone.X,zone.Y,zone.W,zone.H);
            int tile=stage==2?16:stage==5||stage==7?24:32;
            int left=Math.Max(0,(int)(cameraX/tile)*tile),top=Math.Max(0,(int)(cameraY/tile)*tile);
            for(int y=top;y<Math.Min(m.WorldHeight,cameraY+340);y+=tile)
            for(int x=left;x<Math.Min(m.WorldWidth,cameraX+666);x+=tile)
            {
                int hash=((x/tile)*17+(y/tile)*31)&7;
                Color seam;
                if(stage==0)
                {
                    seam=Color.FromArgb(140,145,134);R(seam,x,y,tile,1);R(Color.FromArgb(208,204,181),x,y+1,1,tile-1);
                    int wave=(int)(Math.Sin(x*.012)*35);if((y+wave)%160<tile)R(Color.FromArgb(105,115,110),x,y+tile/2,tile,3);
                    if(hash==0)R(Color.FromArgb(152,156,143),x+8,y+13,3,1);
                }
                else if(stage==1)
                {
                    R(Color.FromArgb(31,33,41),x,y,tile,1);R(Color.FromArgb(31,33,41),x,y,1,tile);
                    if(hash<3)R(Color.FromArgb(99,92,94),x+6,y+7,3,2);
                    if(hash>4)R(Color.FromArgb(38,38,48),x+18,y+21,4,2);
                }
                else if(stage==2)
                {
                    R(Color.FromArgb(116,145,130),x,y,tile,1);R(Color.FromArgb(116,145,130),x,y,1,tile);
                    if(hash==0)R(Color.FromArgb(204,216,187),x+4,y+4,3,3);
                }
                else if(stage==3)
                {
                    R(Color.FromArgb(63,70,72),x,y,tile,1);R(Color.FromArgb(100,108,105),x,y,1,tile);
                    if(hash<3){Line(Color.FromArgb(107,114,108),x+9,y+12,x+14,y+8);Line(Color.FromArgb(107,114,108),x+20,y+26,x+25,y+22);}
                }
                else if(stage==4||stage==8)
                {
                    Color dark=stage==4?Color.FromArgb(38,40,44):Color.FromArgb(78,35,48);
                    R(dark,x,y,tile,1);R(dark,x,y,1,tile);
                    if(hash%2==0)Box(x+4,y+4,tile-8,tile-8,stage==4?Color.FromArgb(85,77,67):Color.FromArgb(105,49,61));
                }
                else if(stage==5)
                {
                    R(Color.FromArgb(76,51,44),x,y,tile,1);R(Color.FromArgb(163,111,70),x,y+1,tile,1);
                    R(Color.FromArgb(76,51,44),x+hash*3,y,1,tile);
                    if(hash==2)R(Color.FromArgb(74,48,41),x+11,y+9,3,1);
                }
                else if(stage==6)
                {
                    R(Color.FromArgb(108,122,112),x,y,tile,1);R(Color.FromArgb(108,122,112),x,y,1,tile);
                    if(hash<3)R(Color.FromArgb(123,145,117),x+9,y+10,3,2);
                }
                else
                {
                    R(Color.FromArgb(20,23,34),x,y,tile,1);R(Color.FromArgb(55,53,66),x,y+1,tile,1);
                    R(Color.FromArgb(18,20,29),x+hash*3,y,1,tile);
                }
            }
            Box(18,18,(int)m.WorldWidth-36,(int)m.WorldHeight-36,def.Accent);
        }
        private Color FloorColor(int stage,string kind)
        {
            if(stage==0)return kind=="garden"?Color.FromArgb(134,151,121):kind=="museum"?Color.FromArgb(162,162,149):Color.FromArgb(184,182,163);
            if(stage==1)return kind=="recordshop"?Color.FromArgb(93,57,60):kind=="rooftop"?Color.FromArgb(84,94,100):Color.FromArgb(67,62,70);
            if(stage==2)return kind=="service"?Color.FromArgb(92,112,108):kind=="concourse"?Color.FromArgb(178,194,175):Color.FromArgb(155,181,164);
            if(stage==3)return kind=="workshop"?Color.FromArgb(93,103,102):kind=="store"?Color.FromArgb(127,114,89):Color.FromArgb(104,111,108);
            if(stage==4)return kind=="dancefloor"?Color.FromArgb(53,54,58):kind=="backstage"?Color.FromArgb(68,57,48):Color.FromArgb(44,43,47);
            if(stage==5)return kind=="courtyard"?Color.FromArgb(128,123,108):kind=="rehearsal"?Color.FromArgb(126,83,59):Color.FromArgb(109,77,58);
            if(stage==6)return kind=="garden"?Color.FromArgb(130,152,124):kind=="stageyard"?Color.FromArgb(97,108,111):Color.FromArgb(144,143,126);
            if(stage==7)return kind=="audience"?Color.FromArgb(47,39,59):kind=="backstage"?Color.FromArgb(60,62,72):Color.FromArgb(40,36,53);
            return kind=="salon"?Color.FromArgb(101,47,62):kind=="cellar"?Color.FromArgb(60,40,52):Color.FromArgb(76,36,52);
        }
        private void ZoneDetails(GameModel m)
        {
            StageDefinition def=Catalog.Stages[Clamp(m.Stage,0,8)];
            foreach(ZoneDefinition z in def.Zones)
            {
                if(!Visible(z.X,z.Y,z.W,z.H))continue;
                Color accent=def.Accent;int zx=(int)z.X,zy=(int)z.Y,zw=(int)z.W,zh=(int)z.H;
                // In-world signage lives on floors/overhead structure; only model
                // obstacles are presented as solid walls and physical furniture.
                int tx=zx+Math.Max(12,(zw-z.Name.Length*6)/2);
                if(Visible(tx,zy+30,z.Name.Length*6,20))
                {R(Color.FromArgb(180,Ink),tx-8,zy+26,z.Name.Length*6+16,17);T(z.Name,tx,zy+31,accent,1);}
                if(m.Stage==0&&z.Kind=="museum")
                {
                    for(int y=zy+130;y<zy+zh;y+=320)if(Visible(zx,y,zw,24))
                    {
                        R(Color.FromArgb(35,0,0,0),zx,y+13,zw,38);R(Color.FromArgb(196,52,55),zx,y,zw,10);R(Color.FromArgb(241,83,68),zx,y,zw,2);
                        for(int x=zx+12;x<zx+zw-10;x+=22){R(Color.FromArgb(72,113,121),x,y-43,18,40);R(Color.FromArgb(157,188,179),x+1,y-42,16,9);R(Color.FromArgb(104,146,148),x+1,y-30,16,25);}
                        T("MASP / VAO LIVRE",zx+zw/2-48,y+21,Color.FromArgb(90,107,108),1);
                    }
                }
                else if(m.Stage==1)
                {
                    for(int y=zy+90;y<zy+zh;y+=180)if(Visible(zx,y,zw,18))
                    {
                        R(Color.FromArgb(47,37,48),zx+10,y,zw-20,12);R(Color.FromArgb(162,72,74),zx+10,y,zw-20,2);
                        T(z.Kind=="rooftop"?"LAJE / CENTRO":z.Kind=="recordshop"?"LONG PLAY / TROCAS / IMPORTADOS":"GALERIA / DISCOS / CAMISETAS",zx+28,y+4,Gold,1);
                    }
                }
                else if(m.Stage==2)
                {
                    for(int y=zy+70;y<zy+zh;y+=145)if(Visible(zx,y,zw,12))
                    {
                        R(Color.FromArgb(55,112,106),zx+12,y,zw-24,4);R(Color.FromArgb(213,199,96),zx+12,y+7,zw-24,2);
                        if(z.Kind=="service")
                        {for(int x=zx+18;x<zx+zw-10;x+=16)R(Color.FromArgb(69,83,86),x,y-11,11,9);}
                        else T("M  REPUBLICA / LINHA VERMELHA",zx+31,y-12,Color.FromArgb(40,83,78),1);
                    }
                }
                else if(m.Stage==3)
                {
                    for(int y=zy+95;y<zy+zh;y+=220)if(Visible(zx,y,zw,25))
                    {
                        R(Color.FromArgb(70,77,72),zx+25,y,zw-50,13);R(Color.FromArgb(215,177,80),zx+25,y,zw-50,2);
                        T(z.Kind=="workshop"?"CONSERTO / VALVULAS / SOLDAS":z.Kind=="store"?"PECAS / NOTAS / GARANTIA":"SANTA IFIGENIA / ELETRONICA",zx+40,y+4,Cream,1);
                    }
                }
                else if(m.Stage==4||m.Stage==8)
                {
                    int cx=zx+zw/2,cy=zy+zh/2;
                    if(Visible(cx-190,cy-150,380,300))
                    {
                        Box(cx-181,cy-141,362,282,m.Stage==8?Color.FromArgb(137,71,84):Color.FromArgb(169,91,61));
                        Box(cx-173,cy-133,346,266,m.Stage==8?Color.FromArgb(137,71,84):Color.FromArgb(79,74,68));
                        string sign=m.Stage==8?"MADAME SATA":z.Kind=="dancefloor"?"HANGAR / PISTA":z.Kind=="backstage"?"BASTIDORES":"HANGAR 110";
                        T(sign,cx-sign.Length*6,cy-104,accent,2);
                    }
                    Spotlights(zx+zw/2,zy+zh/2,accent,m.Stage==8?Gold:Cyan);
                }
                else if(m.Stage==5)
                {
                    int cx=zx+zw/2,cy=zy+zh/2;
                    if(z.Kind=="rehearsal"&&Visible(cx-180,cy-185,360,370))
                    {
                        R(Color.FromArgb(79,42,46),cx-170,cy-175,340,350);Box(cx-170,cy-175,340,350,Color.FromArgb(191,139,84));
                        Box(cx-162,cy-167,324,334,Color.FromArgb(133,79,60));T("ESTUDIO DO BIXIGA",cx-96,cy-151,Gold,2);
                        for(int x=cx-155;x<cx+154;x+=11){R(Color.FromArgb(143,83,66),x,cy-158,3,2);R(Color.FromArgb(143,83,66),x,cy+156,3,2);}
                    }
                }
                else if(m.Stage==6)
                {
                    for(int y=zy+105;y<zy+zh;y+=230)if(Visible(zx,y,zw,18))
                    {
                        R(Color.FromArgb(91,109,100),zx+20,y,zw-40,2);
                        T(z.Kind=="garden"?"VALE DO ANHANGABAU":z.Kind=="loading"?"CARGA E DESCARGA / PRODUCAO":"ACESSO DO FESTIVAL / CREDENCIAIS",zx+37,y+9,Color.FromArgb(54,75,72),1);
                    }
                }
                else if(m.Stage==7)
                {
                    for(int y=zy+90;y<zy+zh;y+=300)if(Visible(zx,y,zw,30))
                    {
                        R(Color.FromArgb(74,73,90),zx+12,y,zw-24,3);
                        for(int x=zx+16;x<zx+zw-24;x+=22){Line(Muted,x,y-14,x+16,y);Line(Muted,x+16,y-14,x,y);}
                        T(z.Kind=="deck"?"PAPITO / AO VIVO / 2001":z.Kind=="audience"?"O PUBLICO ESTA COM A BANDA":"FESTIVAL / BASTIDORES",zx+30,y+12,Gold,2);
                    }
                    Spotlights(zx+zw/2,zy+zh/2,Pink,Cyan);
                }
            }
        }
        private void Spotlights(int cx,int cy,Color c1,Color c2)
        {
            for(int i=0;i<3;i++)
            {
                int x=cx-125+i*125;int shift=(int)(Math.Sin(animateTime*.7+i)*30);
                if(!Visible(x-70,cy-170,140,320))continue;
                Point[] p={new Point(x,cy-160),new Point(x+8,cy-160),new Point(x+66+shift,cy+150),new Point(x-47+shift,cy+150)};
                g.FillPolygon(B(Color.FromArgb(14,i%2==0?c1:c2)),p);R(i%2==0?c1:c2,x,cy-164,8,4);
            }
        }
        private void SceneDressing(GameModel m)
        {
            // Flat scene dressing never advertises collision or interaction.
            // Signs, leads, paper and shoe marks populate the walkable areas;
            // all furniture and barriers still come from the physical catalog.
            foreach(ZoneDefinition z in Catalog.Stages[Clamp(m.Stage,0,8)].Zones)
            {
                if(!Visible(z.X,z.Y,z.W,z.H))continue;
                int zx=(int)z.X,zy=(int)z.Y,zw=(int)z.W,zh=(int)z.H;
                for(int n=0;n<4;n++)
                {
                    int x=zx+58+(n*83)%Math.Max(90,zw-110);
                    int y=zy+160+(n*197)%Math.Max(200,zh-230);
                    if(!Visible(x-45,y-22,90,44))continue;
                    if(m.Stage==0||m.Stage==6)
                    {
                        // Chalk, fallen leaves and a pigeon on the paving.
                        Color chalk=m.Stage==0?Color.FromArgb(128,137,129):Color.FromArgb(91,113,94);
                        if(n%2==0)T(m.Stage==0?"O SOM E DA RUA":"FEITO PELA CIDADE",x-36,y,chalk,1);
                        for(int i=0;i<7;i++)R(m.Stage==0?Color.FromArgb(155,150,111):Color.FromArgb(110,125,91),x-25+i*9,y+12+(i*7)%13,3,1);
                        int bob=reducedMotion?0:((int)(animateTime*.7+n)%2);
                        R(Color.FromArgb(92,105,105),x+15+bob,y-12,5,3);R(Color.FromArgb(197,202,187),x+18+bob,y-14,2,3);
                    }
                    else if(m.Stage==1)
                    {
                        // Flyers and worn inlaid wayfinding, not raised boxes.
                        R(Color.FromArgb(157,135,126),x,y,14,9);R(Color.FromArgb(93,61,76),x+2,y+2,10,2);R(Color.FromArgb(68,60,67),x+2,y+6,7,1);
                        T(n%2==0?"DISCOS / TROCAS":"FANZINES / CENA",x-35,y+22,Color.FromArgb(121,108,112),1);
                        R(Color.FromArgb(41,42,53),x+34,y-7,8,8);R(Color.FromArgb(94,71,80),x+36,y-5,4,4);
                    }
                    else if(m.Stage==2)
                    {
                        Color mark=Color.FromArgb(82,122,112);
                        T(z.Kind=="service"?"ACESSO TECNICO":"PLATAFORMA",x-28,y+12,mark,1);
                        Line(mark,x-15,y,x+15,y);Line(mark,x+15,y,x+10,y-4);Line(mark,x+15,y,x+10,y+4);
                        R(Color.FromArgb(187,199,177),x+27,y+9,10,6);R(Color.FromArgb(115,139,124),x+29,y+11,6,1);
                    }
                    else if(m.Stage==3||m.Stage==5)
                    {
                        Color cable=m.Stage==3?Color.FromArgb(47,59,63):Color.FromArgb(57,39,38);
                        // A laid-down cable loop and gaffer-tape label.
                        Line(cable,x-29,y-7,x-13,y-7);Line(cable,x-13,y-7,x-5,y+1);Line(cable,x-5,y+1,x-5,y+11);
                        Line(cable,x-5,y+11,x-16,y+16);Line(cable,x-16,y+16,x-27,y+10);Line(cable,x-27,y+10,x-23,y+1);
                        R(Color.FromArgb(160,140,106),x+5,y+1,21,5);T(m.Stage==3?"SOM":"GTR",x+7,y,Color.FromArgb(70,61,53),1);
                        for(int i=0;i<3;i++)R(cable,x+32+i*3,y-8+i*4,2,1);
                    }
                    else if(m.Stage==4||m.Stage==8)
                    {
                        Color paper=m.Stage==8?Color.FromArgb(157,115,107):Color.FromArgb(139,97,137);
                        R(paper,x-4,y-5,18,13);R(m.Stage==8?Color.FromArgb(86,43,61):Color.FromArgb(62,34,78),x-1,y-2,12,3);
                        R(Color.FromArgb(43,29,47),x,y+3,10,1);R(Color.FromArgb(43,29,47),x,y+5,7,1);
                        // Dance scuffs are monochrome and carry no hazard cue.
                        for(int i=0;i<5;i++)R(m.Stage==8?Color.FromArgb(118,62,75):Color.FromArgb(85,56,102),x+24+i*4,y+12+(i%2)*5,2,3);
                    }
                    else
                    {
                        Color tape=Color.FromArgb(120,112,111),lead=Color.FromArgb(17,20,30);
                        R(tape,x-8,y,16,2);R(tape,x-1,y-7,2,16);
                        Line(lead,x+13,y+10,x+32,y+10);Line(lead,x+32,y+10,x+38,y+18);
                        T("CANAL "+(n+1),x-20,y+25,Color.FromArgb(102,93,109),1);
                    }
                }
                // Background visitors gather at outer edges, without quest
                // icons or solid silhouettes that suggest a blocked corridor.
                int edgeY=zy+zh-63;
                int edgeX=zx+zw/2;
                if(Visible(edgeX-35,edgeY-22,90,40))
                {
                    Spectator(edgeX-18,edgeY,m.Stage,0);Spectator(edgeX+9,edgeY+4,m.Stage,1);
                    if(m.Stage==1||m.Stage==4||m.Stage==7||m.Stage==8)Spectator(edgeX+34,edgeY-3,m.Stage,2);
                }
            }
        }
        private void Spectator(int x,int y,int stage,int variant)
        {
            Color skin=variant==0?Color.FromArgb(161,120,102):Color.FromArgb(130,105,96);
            Color cloth=stage==0||stage==6?Color.FromArgb(91,115,102):stage==2?Color.FromArgb(70,111,113):Color.FromArgb(104,73,98);
            R(Color.FromArgb(55,0,0,0),x-4,y+4,9,2);R(Color.FromArgb(47,38,44),x-3,y-13,7,5);R(skin,x-2,y-9,5,5);
            R(cloth,x-4,y-4,9,9);R(Color.FromArgb(56,57,71),x-3,y+5,2,5);R(Color.FromArgb(56,57,71),x+2,y+5,2,5);
            int hand=reducedMotion?0:(int)(Math.Sin(animateTime*2+variant)*1.5);
            R(skin,x+5,y-2+hand,2,4);
        }
        private void Telegraphs(GameModel m)
        {
            foreach(Enemy e in m.Enemies)
            {
                if(e.Telegraph<=0)continue;
                Color warn=e.BossPhase>=3?Pink:Gold;
                int tx=(int)e.TelegraphX,ty=(int)e.TelegraphY,r=(int)e.TelegraphRadius;
                if(e.AttackPattern==0)
                {
                    if(!Visible(tx-r,ty-r,r*2,r*2))continue;
                    g.FillEllipse(B(Color.FromArgb(38,warn)),tx-r,ty-r,r*2,r*2);
                    Circle(tx,ty,r,warn,true);Line(warn,tx-6,ty,tx+6,ty);Line(warn,tx,ty-6,tx,ty+6);
                }
                else
                {
                    float dx=tx-e.X,dy=ty-e.Y,len=Math.Max(1,(float)Math.Sqrt(dx*dx+dy*dy));float nx=dx/len,ny=dy/len;
                    int reach=e.AttackPattern==2?312:260;
                    if(e.AttackPattern==2&&e.BossId==0)
                    {
                        for(int n=0;n<4;n++)for(int k=-1;k<=1;k++)
                        {double a=n*Math.PI/2+k*.12;Dotted((int)e.X,(int)e.Y,(int)(e.X+Math.Cos(a)*260),(int)(e.Y+Math.Sin(a)*260),warn);}
                    }
                    else if(e.AttackPattern==2)
                    {
                        Point[] p={new Point((int)(e.X-ny*13),(int)(e.Y+nx*13)),new Point((int)(e.X+ny*13),(int)(e.Y-nx*13)),new Point((int)(e.X+nx*reach+ny*13),(int)(e.Y+ny*reach-nx*13)),new Point((int)(e.X+nx*reach-ny*13),(int)(e.Y+ny*reach+nx*13))};
                        g.FillPolygon(B(Color.FromArgb(40,warn)),p);
                        Line(warn,(int)e.X,(int)e.Y,(int)(e.X+nx*reach),(int)(e.Y+ny*reach));
                    }
                    else
                    {
                        float angle=(float)Math.Atan2(dy,dx);
                        int count=e.Kind>=3?5+e.BossPhase*2:5;
                        for(int n=0;n<count;n++)
                        {
                            float a=angle+(n-(count-1)*.5f)*.14f;int ex=(int)(e.X+Math.Cos(a)*reach),ey=(int)(e.Y+Math.Sin(a)*reach);
                            Dotted((int)e.X,(int)e.Y,ex,ey,warn);
                        }
                    }
                }
                if(Visible(e.X-80,e.Y-48,160,25))
                {T("! "+e.AttackName,(int)e.X-60,(int)e.Y-45,warn,1);}
            }
        }
        private void Circle(int x,int y,int radius,Color c,bool dashed)
        {
            int step=radius>100?3:6;
            for(int a=0;a<360;a+=step){if(dashed&&(a/18)%2==0)continue;double r=a*Math.PI/180;R(c,x+(float)Math.Cos(r)*radius,y+(float)Math.Sin(r)*radius,2,2);}
        }
        private void Dotted(int x,int y,int ex,int ey,Color c)
        {
            float len=Distance(x,y,ex,ey);for(float d=0;d<len;d+=8){float t=d/Math.Max(1,len);R(c,x+(ex-x)*t,y+(ey-y)*t,3,3);}
        }
        private bool RequiredItem(WorldItem item,GameModel m)
        {
            foreach(Quest q in m.Quests)if(q.Id==item.QuestId)return q.Required;return false;
        }
        private void Item(WorldItem item,GameModel m)
        {
            int x=(int)item.X,y=(int)item.Y+(int)(Math.Sin(animateTime*4+item.X)*1.4);
            bool near=Distance(m.X,m.Y,item.X,item.Y)<45;bool required=RequiredItem(item,m);
            Color c=item.Secret?Pink:required?Cyan:Gold;string kind=(item.Kind??"").ToLowerInvariant();
            R(Color.FromArgb(80,0,0,0),x-7,y+8,15,3);
            if(kind.Contains("switch")||kind.Contains("panel")||kind=="power")
            {
                R(Color.FromArgb(31,40,48),x-9,y-8,19,17);Box(x-9,y-8,19,17,c);
                R(c,x-5,y-5,11,5);R(Ink,x-4,y-4,3,3);R(Gold,x+2,y+3,3,2);
            }
            else if(kind=="vinyl"||kind=="record")
            {R(Ink,x-7,y-7,15,15);Box(x-6,y-6,13,13,Muted);Box(x-4,y-4,9,9,Color.FromArgb(63,65,77));R(Pink,x-2,y-2,5,5);R(Cream,x,y,1,1);}
            else if(kind=="heal"||kind=="water")
            {R(Cyan,x-4,y-6,9,14);R(Cream,x-2,y-10,5,4);R(Cream,x-2,y,5,5);}
            else if(kind=="zine"||kind=="invite"||kind=="paper")
            {R(kind=="invite"?Gold:Pink,x-6,y-8,13,17);R(Cream,x-4,y-5,9,3);R(Ink,x-4,y,7,1);R(Ink,x-4,y+4,9,1);}
            else if(kind.Contains("door"))
            {R(Color.FromArgb(43,23,58),x-12,y-22,25,35);Box(x-12,y-22,25,35,Pink);R(Gold,x+7,y-4,2,2);T("?",x-2,y-14,Cream,1);}
            else if(kind.Contains("amp")||kind=="speaker")
            {R(Ink,x-9,y-11,19,22);Box(x-9,y-11,19,22,Muted);Box(x-5,y-5,11,11,c);R(c,x-6,y-8,3,1);}
            else if(kind=="battery"||kind=="part"||kind=="fuse"||kind=="cable")
            {R(Color.FromArgb(57,69,76),x-7,y-6,15,13);Box(x-7,y-6,15,13,c);T("+",x-2,y-3,c,1);}
            else
            {R(Color.FromArgb(69,52,68),x-9,y-6,19,15);Box(x-9,y-6,19,15,c);R(c,x-3,y-9,7,3);R(Cream,x-2,y-2,5,7);}
            if(required){R(Cyan,x-1,y-18,3,3);R(Cyan,x-2,y-17,5,1);}
            else if(item.Secret){T("?",x-2,y-20,Pink,1);}
            else T("+",x-2,y-19,Gold,1);
            if(near){int length=Math.Min(32,item.Name.Length);Label(item.Name.Substring(0,length),x,y+17,c);}
        }
        private void Label(string text,int x,int y,Color c)
        {int width=text.Length*6+8;R(Color.FromArgb(225,Ink),x-width/2,y-2,width,12);T(text,x-width/2+4,y,c,1);}
        private void NpcSprite(Npc n,GameModel m)
        {
            int x=(int)n.X,y=(int)n.Y;
            if(n.Role=="defend")
            {
                Amp(x,y,false);R(Ink,x-25,y-28,50,4);R(m.ObjectiveHP>30?Cyan:Pink,x-25,y-28,50*Clamp(m.ObjectiveHP/100,0,1),3);
                if(Distance(m.X,m.Y,n.X,n.Y)<85)Label(n.Name,x,y+21,Gold);
                T("!",x-2,y-40,Cyan,1);return;
            }
            if(n.Role=="repair")
            {
                RepairEquipment(n,m);return;
            }
            bool female=n.Role=="escort"||n.Name.StartsWith("Bia")||n.Name.StartsWith("Nina");
            Color shirt=n.Done?Color.FromArgb(93,150,119):n.Role=="escort"?Cyan:Gold;
            R(Color.FromArgb(85,0,0,0),x-7,y+7,15,4);
            R(female?Color.FromArgb(93,45,48):Color.FromArgb(68,43,45),x-5,y-16,11,female?14:6);
            R(Color.FromArgb(222,162,124),x-4,y-11,9,7);R(Ink,x-2,y-8,2,1);R(Ink,x+2,y-8,2,1);
            R(shirt,x-5,y-4,11,12);R(Color.FromArgb(45,43,61),x-4,y+8,3,6);R(Color.FromArgb(45,43,61),x+2,y+8,3,6);
            R(Cream,x-5,y+13,4,2);R(Cream,x+2,y+13,5,2);
            bool near=Distance(m.X,m.Y,n.X,n.Y)<50;
            bool mandatory=false;foreach(Quest q in m.Quests)if(q.Id==n.QuestId&&q.Required)mandatory=true;
            T(n.Done?"OK":mandatory?"!":"+",x-(n.Done?5:2),y-29,n.Done||mandatory?Cyan:Gold,1);
            if(near)Label(n.Name,x,y+20,Cream);
            if(n.Role=="escort"&&n.HP<100){R(Ink,x-13,y-22,26,3);R(n.HP>30?Cyan:Pink,x-13,y-22,26*Math.Max(0,n.HP)/100,3);}
            if(n.Role=="delivery"){R(Color.FromArgb(72,56,67),x+12,y+2,12,10);Box(x+12,y+2,12,10,Gold);R(Cream,x+16,y+4,4,5);}
        }
        private void RepairEquipment(Npc n,GameModel m)
        {
            int x=(int)n.X,y=(int)n.Y;string name=(n.Name??"").ToLowerInvariant();Color c=n.Done?Cyan:Gold;
            R(Color.FromArgb(75,0,0,0),x-15,y+9,31,4);
            if(name.Contains("roda")||name.Contains("carrinho")||name.Contains("case"))
            {
                R(Color.FromArgb(65,58,72),x-13,y-12,27,23);Box(x-13,y-12,27,23,Muted);
                R(c,x-9,y-7,19,2);R(Cream,x-2,y-10,4,5);R(Ink,x-13,y+8,7,7);R(Ink,x+7,y+8,7,7);
                R(n.Done?Cyan:Pink,x-11,y+10,3,3);R(Muted,x+9,y+10,3,3);
            }
            else if(name.Contains("amp")||name.Contains("retorno")||name.Contains("monitor"))Amp(x,y,!n.Done);
            else
            {
                R(Color.FromArgb(52,67,74),x-15,y-10,31,21);Box(x-15,y-10,31,21,Muted);
                for(int k=0;k<3;k++){R(Cream,x-10+k*9,y-6,6,8);R(Ink,x-8+k*9,y-4,1,3);}
                R(c,x-10,y+6,6,2);Line(Color.FromArgb(37,39,46),x+15,y+4,x+23,y+10);Line(Color.FromArgb(37,39,46),x+23,y+10,x+30,y+7);
            }
            if(n.Done)T("OK",x-5,y-31,Cyan,1);
            else
            {
                // Pixel spanner identifies equipment, never a human portrait.
                Line(Gold,x-6,y-24,x+2,y-32);R(Gold,x-8,y-25,4,4);R(Gold,x,y-34,5,2);R(Gold,x+3,y-33,2,4);
                if(n.Id==m.RepairTargetId){R(Ink,x-18,y-19,36,4);R(Cyan,x-18,y-19,36*Clamp(m.RepairProgress/GameModel.RepairDuration,0,1),3);}
            }
            if(Distance(m.X,m.Y,n.X,n.Y)<57)Label(n.Name,x,y+20,c);
        }
        private void EnemySprite(Enemy e,GameModel m)
        {
            bool boss=e.Kind>=3||e.BossId>=0;int kind=boss?e.BossId:e.Kind;
            int x=(int)e.X,y=(int)e.Y;int frame=(int)(animateTime*8+e.Phase)%2;
            Rival(x,y,kind,boss,frame,e.Slow>0);
            int width=boss?64:28;
            if(boss||e.HP<e.MaxHP)
            {
                R(Ink,x-width/2,y-(boss?48:28),width,4);
                R(e.Invulnerable?Muted:e.Slow>0?Cyan:boss?Gold:Pink,x-width/2,y-(boss?48:28),width*Clamp(e.HP/Math.Max(1,e.MaxHP),0,1),3);
            }
            if(e.Invulnerable){Box(x-(boss?20:10),y-(boss?36:20),boss?40:20,boss?58:36,Color.FromArgb(104,137,166));}
            if(boss){Label(e.Name+" / FASE "+e.BossPhase,x,y-63,Cream);}
        }
        private void Rival(int x,int y,int kind,bool boss,int frame,bool slowed)
        {
            int s=boss?2:1;
            Color suit=boss?kind==0?Color.FromArgb(58,139,152):kind==1?Color.FromArgb(130,67,161):Cream:kind==0?Color.FromArgb(172,59,77):kind==1?Color.FromArgb(37,38,51):Color.FromArgb(53,113,142);
            if(slowed)suit=Color.FromArgb(88,177,184);
            Color skin=Color.FromArgb(215,162,125),hair=kind==0?Color.FromArgb(65,45,39):kind==1?Color.FromArgb(35,32,39):Color.FromArgb(98,62,43);
            int body=kind==1?14:10;
            R(Color.FromArgb(75,0,0,0),x-8*s,y+8*s,17*s,4*s);
            R(hair,x-4*s,y-17*s,9*s,6*s);R(skin,x-4*s,y-12*s,9*s,8*s);
            if(kind==1){R(Ink,x-5*s,y-11*s,11*s,3*s);R(Muted,x-3*s,y-11*s,2*s,s);}
            else{R(Ink,x-2*s,y-10*s,s,s);R(Ink,x+2*s,y-10*s,s,s);}
            R(suit,x-body/2*s,y-4*s,body*s,13*s);
            R(Color.FromArgb(39,40,53),x-4*s,y+9*s,3*s,(6+frame)*s);R(Color.FromArgb(39,40,53),x+2*s,y+9*s,3*s,(7-frame)*s);
            R(Ink,x-5*s,y+(15+frame)*s,5*s,2*s);R(Ink,x+2*s,y+(16-frame)*s,5*s,2*s);
            if(kind==0)
            {
                if(boss){R(Color.FromArgb(42,78,91),x-3*s,y-s,7*s,10*s);R(Ink,x-4*s,y-5*s,9*s,2*s);}
                R(skin,x+5*s,y+2*s,3*s,4*s);R(Color.FromArgb(47,41,51),x+7*s,y+s,9*s,11*s);Box(x+7*s,y+s,9*s,11*s,Muted);
                R(Gold,x-5*s,y+2*s,2*s,2*s);
            }
            else if(kind==1)
            {
                R(Gold,x-body/2*s,y-2*s,4*s,3*s);R(Color.FromArgb(167,122,76),x+3*s,y-s,11*s,15*s);R(Cream,x+4*s,y+s,9*s,11*s);
                R(Ink,x+6*s,y+4*s,5*s,s);R(Ink,x+6*s,y+7*s,5*s,s);
            }
            else
            {
                if(boss){R(Pink,x,y-3*s,2*s,9*s);R(skin,x+5*s,y,3*s,3*s);R(Color.FromArgb(170,171,172),x+8*s,y-3*s,9*s,8*s);R(Ink,x+15*s,y-4*s,3*s,10*s);}
                else
                {
                    R(Ink,x-6*s,y-13*s,2*s,8*s);R(Ink,x+5*s,y-13*s,2*s,8*s);R(Ink,x-5*s,y-16*s,11*s,2*s);
                    R(Gold,x+6*s,y+2*s,6*s,8*s);R(Ink,x+7*s,y+4*s,3*s,2*s);
                    Line(Color.FromArgb(42,33,42),x+7*s,y+10*s,x+3*s,y+15*s);
                }
            }
            if(boss&&kind==0){R(Ink,x-7*s,y-13*s,3*s,8*s);R(Ink,x+5*s,y-13*s,3*s,8*s);R(Color.FromArgb(54,41,39),x-3*s,y-7*s,7*s,4*s);}
        }
        private void Hud(GameModel m)
        {
            R(Ink,0,0,640,48);R(Pink,0,46,640,2);T("SUPLA",12,7,Gold,2);
            T(Titles[Clamp(m.Stage,0,8)],92,8,Cream,1);T("PONTOS "+m.Score,493,8,Cyan,1);
            T("ENERGIA",12,28,Muted,1);R(Color.FromArgb(45,51,69),62,27,137,9);
            R(m.HP>m.MaxHP*.3f?Cyan:Pink,63,28,135*Clamp(m.HP/Math.Max(1,m.MaxHP),0,1),7);T(((int)m.HP).ToString(),205,28,Cream,1);
            Ability("ESQUIVA",245,27,m.DashCooldown,1.65f,Cyan,m.Carrying);Ability("PULSO",365,27,m.PulseCooldown,5.5f,Gold,m.Carrying);
            T("ATO "+m.Act+"/3",493,28,Cream,1);T("FAS "+m.Fans,560,28,Muted,1);
            R(Ink,0,360,640,40);R(Cyan,0,360,640,1);
            string focusedQuestId="";
            if(!String.IsNullOrEmpty(m.RepairTargetId))foreach(Npc target in m.Npcs)if(target.Id==m.RepairTargetId){focusedQuestId=target.QuestId;break;}
            if(String.IsNullOrEmpty(focusedQuestId)&&m.Carrying)focusedQuestId=m.CarriedQuestId;
            Quest current=null;
            if(!String.IsNullOrEmpty(focusedQuestId))foreach(Quest q in m.Quests)if(q.Id==focusedQuestId&&q.Active&&!q.Done){current=q;break;}
            if(current==null)foreach(Quest q in m.Quests)if(q.Active&&q.Required&&!q.Done){current=q;break;}
            string icon=current==null||current.Required?"[!]":current.Secret?"[?]":"[+]";
            string objective=current==null?m.Status:(icon+" "+current.Name+" - "+QuestCounter(current));
            if(objective.Length>78)objective=objective.Substring(0,75)+"...";
            bool waiting=current==null&&!m.ReadyToExit()&&!m.RhythmMode;
            if(waiting)Wrap(m.Status,12,367,500,Cream,1,12);else T(objective,12,368,current!=null&&!current.Required?Gold:Cream,1);
            float min=Catalog.Stages[Clamp(m.Stage,0,8)].MinSeconds;
            string active=m.Time<min?"FALTAM "+Clock(min-m.Time):"TEMPO OK";T(active,528,368,Gold,1);
            if(!waiting)T(m.Carrying?"F ENTREGAR  G APOIAR A CARGA  WASD MOVER  J MISSOES  P PAUSA":"F INTERAGIR  ESPACO ESQUIVA  R PULSO  J MISSOES  B RIVAIS  P PAUSA",12,386,Muted,1);
            if(m.Combo>1)T("X"+(1+Math.Min(4,m.Combo/5)),599,386,Pink,1);
            Enemy boss=null;foreach(Enemy e in m.Enemies)if(e.Kind>=3){boss=e;break;}
            if(boss!=null)
            {
                Panel(166,103,308,29,Pink);T(boss.Name+" / FASE "+boss.BossPhase,176,109,Cream,1);
                R(Color.FromArgb(56,48,67),176,122,226,3);R(boss.Invulnerable?Muted:Pink,176,122,226*Clamp(boss.HP/Math.Max(1,boss.MaxHP),0,1),3);
                T(boss.Invulnerable?"GUARDA":"ATAQUE!",414,119,boss.Invulnerable?Muted:Gold,1);
            }
            ObjectivePointer(m);
        }
        private static string Clock(float seconds){int s=Math.Max(0,(int)seconds);return(s/60).ToString("00")+":"+(s%60).ToString("00");}
        private void Ability(string label,int x,int y,float remaining,float duration,Color color,bool blocked)
        {
            T(label,x,y,Muted,1);R(Color.FromArgb(44,49,66),x+49,y-1,54,9);
            R(blocked?Muted:color,x+50,y,52*(1-Clamp(remaining/duration,0,1)),7);
            if(blocked)T("BLOQ.",x+60,y,Ink,1);else if(remaining<=0)T("OK",x+70,y,Ink,1);
        }
        private void ObjectivePointer(GameModel m)
        {
            if(m.State!=GameState.Playing||m.FocusX<=0&&m.FocusY<=0)return;
            float sx=m.FocusX-cameraX,sy=m.FocusY-cameraY+48;
            if(sx>20&&sx<620&&sy>66&&sy<342)return;
            float cx=Clamp(sx,21,619),cy=Clamp(sy,68,338);
            int x=(int)cx,y=(int)cy;R(Ink,x-7,y-7,15,15);Box(x-7,y-7,15,15,Gold);T("!",x-2,y-3,Gold,1);
            if(sx<20)T("<",x-15,y-3,Gold,1);else if(sx>620)T(">",x+10,y-3,Gold,1);
            else if(sy<66){Line(Gold,x-3,y-11,x,y-14);Line(Gold,x,y-14,x+3,y-11);}
            else {Line(Gold,x-3,y+11,x,y+14);Line(Gold,x,y+14,x+3,y+11);}
        }
        private void Minimap(GameModel m)
        {
            const int px=523,py=270,w=105,h=62;Panel(px-4,py-4,w+9,h+30,Cyan);
            float sx=w/Math.Max(1,m.WorldWidth),sy=h/Math.Max(1,m.WorldHeight);
            foreach(ZoneDefinition z in Catalog.Stages[Clamp(m.Stage,0,8)].Zones)
                R(FloorColor(m.Stage,z.Kind),px+z.X*sx,py+z.Y*sy,Math.Max(1,z.W*sx),Math.Max(1,z.H*sy));
            foreach(Obstacle o in m.Obstacles)if(o.Solid)
                R(Color.FromArgb(32,38,49),px+o.X*sx,py+o.Y*sy,Math.Max(1,o.W*sx),Math.Max(1,o.H*sy));
            Box(px+(int)(cameraX*sx),py+(int)(cameraY*sy),Math.Max(1,(int)(640*sx)),Math.Max(1,(int)(312*sy)),Muted);
            int fx=px+(int)(m.FocusX*sx),fy=py+(int)(m.FocusY*sy),vx=px+(int)(m.X*sx),vy=py+(int)(m.Y*sy);
            Box(fx-2,fy-2,5,5,Gold);R(Cyan,vx-2,vy,5,1);R(Cyan,vx,vy-2,1,5);
            T("+ VOCE",px+3,py+h+4,Cyan,1);T("[] OBJETIVO",px+3,py+h+15,Gold,1);
        }
        private void MissionFeedback(GameModel m)
        {
            if(m.State!=GameState.Playing||m.RhythmMode)return;
            if(m.Carrying)
            {
                Panel(12,141,406,48,Gold);string cargo="LEVANDO: "+m.CarriedItem.Name;
                if(cargo.Length>62)cargo=cargo.Substring(0,59)+"...";
                T(cargo,23,149,Cream,1);
                Npc target=m.DeliveryTarget;string destination=target==null?"SIGA O OBJETIVO AMARELO NO MAPA":"ENTREGUE PARA "+target.Name;
                if(destination.Length>62)destination=destination.Substring(0,59)+"...";
                T(destination,23,163,Gold,1);T("F ENTREGAR / G APOIAR / MAOS OCUPADAS: SEM ATAQUES.",23,177,Muted,1);
            }
            if(m.DefensePaused)
            {
                Panel(90,196,460,37,Gold);T("A EQUIPE PRECISA DE AJUDA",101,203,Gold,1);
                Wrap(m.DefensePauseReason,101,216,438,Cream,1,10);
            }
            if(!String.IsNullOrEmpty(m.RepairTargetId))
            {
                Panel(137,292,367,32,Cyan);T("SEGURE F ATE TERMINAR O REPARO",149,299,Cream,1);
                R(Color.FromArgb(48,58,74),149,313,341,4);R(Cyan,149,313,341*Clamp(m.RepairProgress/GameModel.RepairDuration,0,1),4);
                T(((int)(Clamp(m.RepairProgress/GameModel.RepairDuration,0,1)*100))+"%",465,299,Gold,1);
            }
        }
        private string QuestCounter(Quest q)
        {
            if(q.Type=="sequence"||q.Type=="switch")
            {string[] order={"SOL","RAIO","LUA"};return q.Current>=q.Target?"PRONTO":"PROXIMO: "+order[q.Current%3];}
            if(q.Type=="circuit")return q.Current>=q.Target?"ROTA PRONTA":"PONTO "+(q.Current+1)+" DE "+q.Target;
            if(q.Type=="repair")return q.Current+"/"+q.Target+" REPAROS";
            if(q.Type=="delivery")return q.Current+"/"+q.Target+" ENTREGAS";
            if(q.Type=="escort")return q.Done?"CHEGOU":"ACOMPANHE";
            if(q.Type=="defend"||q.Type=="survive")return q.Current+"/"+q.Target+" SEG";
            return q.Current+" / "+q.Target;
        }
        private string QuestInstruction(Quest q)
        {
            if(q.Type=="delivery")return "Pegue com F e entregue com F a pessoa indicada. G apoia a carga para liberar as maos e voltar a lutar.";
            if(q.Type=="repair")return "Aproxime-se do equipamento e segure F. Se soltar, o reparo pausa; voce pode continuar depois.";
            if(q.Type=="sequence"||q.Type=="switch")return "Ative os paineis na ordem: SOL > RAIO > LUA. O indicador mostra qual deve ser acionado agora.";
            if(q.Type=="circuit")return "Passe pelos pontos na ordem indicada. Siga o objetivo amarelo no mapa: cada ponto e marcado quando voce chega perto.";
            if(q.Type=="escort")return "Converse com a pessoa e acompanhe o caminho. Ela espera se voce se afastar. Proteja-a dos rivais.";
            return q.Description;
        }
        private void Interaction(GameModel m)
        {
            if(m.State!=GameState.Playing||String.IsNullOrEmpty(m.InteractionPrompt)||m.RhythmMode)return;
            int shake=m.PromptShake>0&&!reducedMotion?(int)(Math.Sin(time*70)*3):0;
            int bob=reducedMotion?0:(int)(Math.Sin(time*5)*1.5);
            string prompt=m.InteractionPrompt;
            if(prompt.Length>74)prompt=prompt.Substring(0,71)+"...";
            int width=Math.Min(600,prompt.Length*6+29);int x=(640-width)/2+shake,y=328+bob;
            Panel(x,y,width,22,((int)(animateTime*3)%2)==0?Gold:Pink);T(prompt,x+12,y+8,Cream,1);
        }
        private void Dim(){R(Color.FromArgb(224,10,12,23),0,0,640,400);}
        private void Rhythm(GameModel m)
        {
            Panel(74,142,492,151,Pink);T("ACERTE O REFRAO!",160,157,Gold,3);
            T("APERTE F OU ESPACO QUANDO A BARRA PASSAR NO CENTRO",176,187,Cream,1);
            R(Color.FromArgb(46,53,73),108,216,424,24);R(Color.FromArgb(47,109,103),226,216,187,24);Box(226,216,187,24,Cyan);
            R(Cream,319,211,2,34);int mark=108+(int)(m.BeatPhase*424);R(Gold,mark-2,209,5,38);
            string status=m.RhythmTime<0?"PREPARE...":("ACERTOS "+m.RhythmHits+"/8   BATIDA "+Math.Min(12,m.RhythmBeat+1)+"/12");
            T(status,211,257,Cyan,1);T("SE NAO CONSEGUIR, VOCE PODE TENTAR DE NOVO.",182,277,Muted,1);
        }
        private void Header(string title,string subtitle)
        {
            R(Color.FromArgb(23,27,43),0,0,640,49);R(Pink,0,46,640,3);
            T(title,22,11,Cream,2);T(subtitle,23,34,Cyan,1);
        }
        private void Title(GameModel m)
        {
            // A screen-printed tour poster, with a living city behind the band.
            R(Color.FromArgb(24,27,44),0,0,640,400);
            for(int i=0;i<18;i++)
            {
                int x=i*39-12;int h=44+(i*43)%117;R(Color.FromArgb(29,35,53),x,400-h,32,h);
                for(int xx=x+5;xx<x+28;xx+=8)for(int yy=407-h;yy<395;yy+=10)if((xx+yy+i)%4!=0)R(Color.FromArgb(61,70,86),xx,yy,3,4);
            }
            R(Pink,26,29,3,329);for(int i=0;i<9;i++){int y=49+i*34;R(Ink,23,y,9,9);Box(23,y,9,9,i==8?Pink:Cyan);}
            int offset=reducedMotion?0:(int)(Math.Sin(time*.8)*2);
            T("UMA AVENTURA PUNK EM SAO PAULO",53,34,Muted,1);
            T("SUPLA",52,64+offset,Gold,9);R(Pink,54,138,368,3);
            T("PAPITO EM SAO PAULO",55,153,Cream,3);T("A CAMINHO DO GRANDE SHOW",56,181,Cyan,1);
            Panel(54,206,363,73,Pink);
            Wrap("Sao Paulo, 2001. O Concreto e Distorcao esta no cartaz, mas a van quebrou e a Trava-Som quer nosso horario. Reuna a banda. A cidade vai ouvir esse rock!",66,219,337,Cream,1,12);
            Player(520,243+(int)(Math.Sin(animateTime*2)*2),0,true,4);
            T("8 CAPITULOS + 1 ROTA SECRETA",55,294,Gold,1);
            if(reducedMotion||(int)(time*2)%2==0)T("ENTER  INICIAR CAMPANHA",55,315,Cream,2);
            T("O OPCOES   B RIVAIS   C CREDITOS   F11 TELA CHEIA",55,351,Muted,1);
            T("WASD: MOVER / MOUSE: MIRAR / CLIQUE: TOCAR",55,375,Muted,1);T("V4.2",597,385,Muted,1);
        }
        private void Select(GameModel m)
        {
            Header("CAPITULOS", "SAO PAULO / 2001 / A CIDADE NO VOLUME MAXIMO");
            SelectedStage=Clamp(SelectedStage,0,8);
            for(int i=0;i<9;i++)
            {
                bool open=i==8?m.Save.SecretUnlocked:i<m.Save.Unlocked;bool sel=i==SelectedStage;
                int y=62+i*30;Panel(21,y,371,27,sel?Gold:open?Cyan:Muted);
                if(sel){R(Color.FromArgb(38,Gold),25,y+1,366,25);T(">",383+(int)(Math.Sin(animateTime*5)*2),y+10,Gold,1);}
                T(i==8?"?":(i+1).ToString("00"),32,y+9,open?Gold:Muted,1);
                T(open?Titles[i]:i==8?"LOCAL SECRETO":"CAPITULO BLOQUEADO",61,y+5,open?Cream:Muted,1);
                string subtitle=open?Destinations[i]:i==8?"AJUDE OS CONTATOS PARA DESCOBRIR O LOCAL":"CONCLUA O CAPITULO ANTERIOR";
                T(subtitle,61,y+16,Muted,1);
                if(open)for(int j=0;j<3;j++)Star(344+j*14,y+12,j<m.Save.BestStars[i]?Gold:Color.FromArgb(60,66,85));
                else T("X",374,y+10,Muted,1);
            }
            int selected=SelectedStage;Panel(407,63,213,269,selected==8?Pink:Cyan);
            Poster(selected,425,86,176,114);
            string name=selected==8&&!m.Save.SecretUnlocked?"LOCAL SECRETO":Titles[selected];
            Wrap(name,423,219,179,Gold,1,12);
            Wrap(selected==8&&!m.Save.SecretUnlocked?"Ajude os contatos da cidade para descobrir este lugar.":Destinations[selected],423,251,179,Cream,1,12);
            T("3 ATOS / MAPA AMPLO",423,301,Muted,1);
            T("SETAS OU 1-9  ESCOLHER / ENTER JOGAR / ESC VOLTAR",23,349,Cream,1);
            T("O OPCOES  B RIVAIS  /  FAS "+m.Save.TotalFans+"  /  SHOWS "+m.Save.TotalWins,23,371,Muted,1);
            T("BOM SHOW, PAPITO!",23,388,Cyan,1);
        }
        private void Poster(int stage,int x,int y,int width,int height)
        {
            R(FloorColor(stage,""),x,y,width,height);Box(x,y,width,height,Catalog.Stages[stage].Accent);
            if(stage==0)
            {
                R(Color.FromArgb(208,55,58),x+16,y+26,width-32,8);R(Color.FromArgb(208,55,58),x+18,y+32,8,39);R(Color.FromArgb(208,55,58),x+width-26,y+32,8,39);
                R(Color.FromArgb(69,113,128),x+29,y+35,width-58,16);for(int xx=x+33;xx<x+width-35;xx+=9)R(Color.FromArgb(159,194,186),xx,y+37,5,12);
                T("MASP",x+width/2-12,y+75,Ink,1);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(48,105,100),x+8,y+17,width-16,14);T("M REPUBLICA",x+17,y+21,Cream,1);
                for(int i=0;i<6;i++){R(Color.FromArgb(47,62,68),x+8+i*27,y+46,23,33);R(Cream,x+11+i*27,y+49,17,11);}
                R(Gold,x+8,y+85,width-16,2);
            }
            else if(stage==4||stage==8)
            {
                for(int xx=x+4;xx<x+width-3;xx+=8){R(stage==8?Color.FromArgb(110,38,62):Color.FromArgb(80,30,91),xx,y+5,4,height-10);}
                string sign=stage==8?"MADAME SATA":"HANGAR 110";T(sign,x+(width-sign.Length*12)/2,y+32,stage==8?Gold:Pink,2);
                T("AO VIVO",x+width/2-21,y+64,Cyan,1);
            }
            else if(stage==5)
            {
                for(int yy=y+5;yy<y+height-4;yy+=7)R(Color.FromArgb(87,54,43),x+4,yy,width-8,1);
                R(Color.FromArgb(79,41,48),x+29,y+22,width-58,67);Drum(x+width/2,y+62);T("ENSAIO",x+width/2-18,y+96,Gold,1);
            }
            else if(stage==7)
            {
                R(Ink,x+22,y+18,width-44,38);T("PAPITO",x+width/2-36,y+27,Gold,2);
                for(int i=0;i<4;i++){int bx=x+25+i*40;Line(Pink,bx,y+60,bx-12,y+95);Line(Cyan,bx,y+60,bx+15,y+95);}
            }
            else
            {
                string sign=stage==1?"GALERIA":stage==3?"OFICINA":"ANHANGABAU";
                R(Ink,x+15,y+19,width-30,19);T(sign,x+(width-sign.Length*6)/2,y+25,Catalog.Stages[stage].Accent,1);
                for(int i=0;i<4;i++){R(Color.FromArgb(44,51,60),x+14+i*40,y+48,30,41);R(Catalog.Stages[stage].Accent,x+14+i*40,y+48,30,4);}
            }
        }
        private void Settings(GameModel m)
        {
            Header("OPCOES", "AJUSTE O JOGO DO SEU JEITO");
            string[] names={"DIFICULDADE","MUSICA","EFEITOS SONOROS","MOVIMENTO DA TELA"};
            string[] values={new string[]{"FACIL","NORMAL","DIFICIL"}[Clamp(m.Save.Difficulty,0,2)],m.Save.Music?Percent(m.Save.MusicVolume):"DESLIGADA",m.Save.Sound?Percent(m.Save.SfxVolume):"DESLIGADOS",m.Save.ReducedMotion?"REDUZIDO":"NORMAL"};
            SettingIndex=Clamp(SettingIndex,0,3);
            string[] hints={"Vale a partir da proxima tentativa.","Setas ajustam o volume. Enter liga ou desliga.","Setas ajustam o volume. Enter liga ou desliga.","Reduz animacoes, tremores e movimento da camera."};
            for(int i=0;i<4;i++)
            {
                int y=72+i*61;Panel(42,y,556,52,i==SettingIndex?Gold:Muted);T(names[i],59,y+11,Cream,1);
                T(values[i],437,y+11,i==SettingIndex?Gold:Cyan,1);T(hints[i],59,y+33,Muted,1);
                if(i==1||i==2)
                {
                    float v=i==1?m.Save.MusicVolume:m.Save.SfxVolume;bool enabled=i==1?m.Save.Music:m.Save.Sound;
                    R(Color.FromArgb(47,53,72),320,y+10,102,7);R(enabled?Cyan:Muted,321,y+11,100*Clamp(v,0,1),5);
                }
            }
            T("CIMA / BAIXO: ESCOLHER   ESQUERDA / DIREITA: AJUSTAR",43,346,Cream,1);
            T("ENTER: ALTERAR   ESC: VOLTAR",43,370,Cream,1);
        }
        private static string Percent(float v){return((int)Math.Round(Clamp(v,0,1)*100))+"%";}
        private void Bestiary(GameModel m)
        {
            Header("QUEM E A TRAVA-SOM?", "CONHECA OS RIVAIS E APRENDA A ENFRENTA-LOS");
            int selected=((JournalScroll%6)+6)%6;
            for(int i=0;i<6;i++)
            {
                int y=65+i*45;bool boss=i>=3;string name=boss?Catalog.Bosses[i-3].Name:Catalog.Enemies[i].Name;
                Color c=boss?Catalog.Bosses[i-3].Color:Catalog.Enemies[i].Color;
                Panel(19,y,204,39,selected==i?Gold:c);T(boss?"CHEFE":"EQUIPE",31,y+7,Muted,1);
                Wrap(name,31,y+21,184,selected==i?Cream:c,1,9);
            }
            bool chosenBoss=selected>=3;int kind=chosenBoss?selected-3:selected;
            string title=chosenBoss?Catalog.Bosses[kind].Name:Catalog.Enemies[kind].Name;
            string role=chosenBoss?Catalog.Bosses[kind].Role:Catalog.Enemies[kind].Role;
            string motivation=chosenBoss?Catalog.Bosses[kind].Motivation:Catalog.Enemies[kind].Motivation;
            string look=chosenBoss?Catalog.Bosses[kind].Look:Catalog.Enemies[kind].Look;
            string advice=chosenBoss?Catalog.Bosses[kind].Advice:Catalog.Enemies[kind].Advice;
            Color color=chosenBoss?Catalog.Bosses[kind].Color:Catalog.Enemies[kind].Color;
            Panel(237,65,383,270,color);Wrap(title,251,78,290,Cream,2,18);Wrap(role,252,117,254,color,1,10);
            Rival(579,120,kind,chosenBoss,(int)(animateTime*3)%2,false);
            int y0=Wrap("O QUE ELE QUER: "+motivation,252,156,350,Cream,1,11);
            y0=Wrap("COMO RECONHECER: "+look,252,y0+11,350,Muted,1,11);
            Wrap("COMO ENFRENTAR: "+advice,252,y0+11,350,Gold,1,11);
            T("SETAS ESCOLHER  /  ESC OU B VOLTAR",23,356,Cream,1);
            T("LEIA O MOVIMENTO. ESPERE A ABERTURA. RESPONDA COM UM ACORDE.",23,382,Muted,1);
        }
        private void Credits()
        {
            Header("CREDITOS", "UMA AVENTURA INDEPENDENTE EM SAO PAULO");
            T("SUPLA: PAPITO EM SAO PAULO",34,73,Gold,3);
            int y=Wrap("Uma tour punk por Sao Paulo, em 2001. Do vao livre ao ultimo acorde, a banda atravessa a cidade para fazer o Concreto e Distorcao acontecer.",37,121,560,Cream,1,13);
            y=Wrap("Personagens, cenarios, trilha e efeitos foram criados para este jogo. A campanha acompanha uma banda pela cidade, dos primeiros preparativos ao ultimo acorde.",37,y+18,560,Muted,1,13);
            y=Wrap("Uma homenagem ao rock e a quem faz a cena acontecer: bandas, tecnicos, lojistas, produtores e publico. A historia e seus conflitos sao ficticios.",37,y+18,560,Muted,1,13);
            Wrap("Obrigado por jogar e por apoiar a musica independente. Que o proximo show tenha muita gente, equipamento funcionando e um bom lugar para todo mundo.",37,y+18,560,Muted,1,13);
            T("ESC / ENTER  VOLTAR",37,379,Cyan,1);
        }
        private void Pause(GameModel m)
        {
            Dim();Panel(115,54,410,293,Pink);T("PAUSA",196,75,Gold,3);
            T("P / ESC  VOLTAR AO JOGO",144,123,Cream,1);T("J  DIARIO E OBJETIVOS",144,145,Cream,1);
            T("B  CONHECER A TRAVA-SOM",144,167,Cream,1);T("O  CONFIGURACOES",144,189,Cream,1);
            T("M  LIGAR OU DESLIGAR OS EFEITOS",144,211,Cream,1);T("BACKSPACE  ESCOLHER CAPITULO",144,233,Cream,1);
            Wrap("O jogo esta pausado. Volte quando estiver pronto. Use F11 para entrar ou sair da tela cheia.",144,272,354,Muted,1,12);
            T("TEMPO JOGADO NESTE CAPITULO: "+Clock(m.Time),144,326,Cyan,1);
        }
        private void Journal(GameModel m)
        {
            Dim();Panel(25,18,590,365,Cyan);T("MISSOES",45,34,Gold,2);
            T(Titles[Clamp(m.Stage,0,8)]+" / ATO "+m.Act,45,57,Muted,1);
            List<Quest> active=new List<Quest>();foreach(Quest q in m.Quests)if(q.Active&&!q.Done)active.Add(q);
            int visible=3;JournalScroll=Clamp(JournalScroll,0,Math.Max(0,active.Count-visible));
            int y=81;
            if(active.Count==0)T("OBJETIVOS CONCLUIDOS. AGUARDE A EQUIPE OU EXPLORE O MAPA.",45,y,Cyan,1);
            for(int i=JournalScroll;i<Math.Min(active.Count,JournalScroll+visible);i++)
            {
                Quest q=active[i];Color c=q.Required?Cyan:q.Secret?Pink:Gold;Panel(43,y,550,73,c);
                T(q.Required?"[!] OBRIGATORIA":q.Secret?"[?] SEGREDO":"[+] OPCIONAL",55,y+7,c,1);
                T(QuestCounter(q),426,y+7,c,1);T(q.Name,55,y+20,Cream,1);
                int after=Wrap(QuestInstruction(q),55,y+33,521,Muted,1,10);
                string reward="RECOMPENSA: "+q.Reward;if(reward.Length>86)reward=reward.Substring(0,83)+"...";
                T(reward,55,Math.Min(y+61,after+2),c,1);y+=79;
            }
            if(active.Count>visible)T("SETAS ROLAR "+(JournalScroll+1)+"-"+Math.Min(active.Count,JournalScroll+visible)+" / "+active.Count,45,324,Gold,1);
            int completed=0;foreach(Quest q in m.Quests)if(q.Done)completed++;
            T("NESTE CAPITULO, VOCE JA CONCLUIU "+completed+" MISSOES.",45,343,Muted,1);
            T("J / ESC: VOLTAR   [!] OBRIGATORIA   [+] OPCIONAL",45,366,Cream,1);
        }
        private void Results(GameModel m,bool defeated)
        {
            Dim();Panel(89,41,462,314,defeated?Pink:Gold);
            T(defeated?"HORA DE RESPIRAR":"CAPITULO CONCLUIDO!",defeated?146:110,61,defeated?Pink:Gold,3);
            T(Titles[Clamp(m.Stage,0,8)],114,94,Muted,1);Player(319,142,0,!defeated,2);
            T("PONTOS  "+m.Score,125,190,Cream,1);T("FAS  "+m.Fans,383,190,Cyan,1);
            T("TEMPO JOGADO "+Clock(m.Time),125,211,Muted,1);
            if(defeated)
            {
                Wrap("Respire, releia o diario e tente novamente. Seus capitulos desbloqueados e recordes continuam salvos. A banda esta com voce.",124,242,390,Cream,1,12);
                T("ENTER / T  TENTAR O CAPITULO NOVAMENTE",124,318,Gold,1);
            }
            else
            {
                for(int i=0;i<3;i++)Star(294+i*24,242,i<m.Stars?Gold:Muted);
                Wrap(m.Stage==8?"Voce encontrou uma outra voz da cidade. O convite era uma corrente de favores, e a cena ganhou um show secreto.":"A equipe terminou o trabalho por aqui. Guarde o equipamento e siga em frente: a proxima parada esta liberada!",124,265,390,Cream,1,12);
                T("ENTER  PROXIMO CAPITULO",124,320,Gold,1);
            }
            T("ESC  ESCOLHER CAPITULO",124,340,Muted,1);
        }
        private void Victory(GameModel m)
        {
            Dim();for(int i=0;i<64;i++){int x=(i*97+31)%640,y=((int)(animateTime*20)+i*41)%400;R(i%3==0?Gold:i%3==1?Pink:Cyan,x,y,2,4);}
            T("SAO PAULO",142,36,Cream,6);T("VIROU ROCK!",121,90,Gold,6);Player(320,213,0,true,4);
            T("NINGUEM TOCA SOZINHO",145,281,Cyan,3);
            Wrap("A banda ocupou o palco e Sao Paulo fez o coro. O Concreto e Distorcao virou a noite. Do MASP ao ultimo acorde, essa cidade nunca mais vai soar igual. C'mon Kids!",88,319,465,Cream,1,12);
            T("ENTER REVISITAR CAPITULOS / BUSCAR ESTRELAS E O CONVITE ROXO",88,380,Gold,1);
        }
        private void Cutscene(GameModel m)
        {
            StageDefinition stage=Catalog.Stages[Clamp(m.Stage,0,8)];
            SceneDefinition scene=stage.Scenes.Count>0?stage.Scenes[Clamp(m.SceneFrame,0,stage.Scenes.Count-1)]:new SceneDefinition{Title=stage.Name,Location=stage.Name,Text=m.CutsceneText,Year="2001",Art=stage.Theme,Speaker="Narrador",Shot="wide"};
            R(Ink,0,0,640,400);T("SAO PAULO / "+scene.Year,23,14,Gold,1);
            string loc=scene.Location.Length>57?scene.Location.Substring(0,54)+"...":scene.Location;T(loc,23,30,Muted,1);
            GraphicsState clip=g.Save();g.SetClip(new Rectangle(21,49,598,232));SceneShot(m.Stage,scene,m.SceneFrame);g.Restore(clip);Box(20,48,600,234,Catalog.Stages[m.Stage].Accent);
            Panel(20,291,600,76,Pink);
            string speaker=String.IsNullOrEmpty(scene.Speaker)?"Narrador":scene.Speaker;
            T(speaker,33,300,Pink,1);T(scene.Title.Length>58?scene.Title.Substring(0,55)+"...":scene.Title,245,300,Gold,1);
            Wrap(scene.Text,33,318,573,Cream,1,13);
            T("ENTER: CONTINUAR / ESPACO: PULAR ESTAS CENAS",24,382,Cyan,1);
            T("CENA "+Math.Max(1,m.ScenePage)+" DE "+Math.Max(1,m.SceneCount),537,382,Muted,1);
        }
        private void SceneShot(int stage,SceneDefinition scene,int index)
        {
            string shot=(scene.Shot??"wide").ToLowerInvariant();
            string speaker=String.IsNullOrEmpty(scene.Speaker)?"Supla":scene.Speaker;
            bool wide=shot=="wide"||shot=="crowd";
            Tableau(stage,scene.Act,wide);
            if(shot=="wide")return;
            if(shot=="medium")
            {
                R(Color.FromArgb(74,Ink),21,49,598,232);
                Player(244,232,0,false,5);SceneProp(stage,454,218,1,index,scene.Text);
                return;
            }
            if(shot=="close")
            {
                R(Color.FromArgb(155,Ink),21,49,598,232);
                Portrait(speaker,217,239,4);SceneProp(stage,465,208,1,index,scene.Text);
                T(speaker,390,91,Catalog.Stages[stage].Accent,speaker.Length>18?1:2);return;
            }
            if(shot=="detail")
            {
                R(Color.FromArgb(167,Ink),21,49,598,232);SceneProp(stage,320,244,2,index,scene.Text);
                return;
            }
            if(shot=="duo")
            {
                R(Color.FromArgb(133,Ink),21,49,598,232);
                string other=speaker.IndexOf("Supla",StringComparison.OrdinalIgnoreCase)>=0||speaker.IndexOf("Papito",StringComparison.OrdinalIgnoreCase)>=0?"Nina":"Supla";
                Portrait(speaker,188,240,4);Portrait(other,458,240,4);
                R(Catalog.Stages[stage].Accent,311,118,2,100);T(speaker,97,74,Gold,1);T(other,423,74,Cyan,1);return;
            }
            if(shot=="boss")
            {
                R(Color.FromArgb(105,Ink),21,49,598,232);int boss=stage==4?1:stage==7?2:0;
                Player(190,237,0,true,4);GraphicsState pose=g.Save();g.TranslateTransform(447,228);g.ScaleTransform(2,2);Rival(0,0,boss,true,0,false);g.Restore(pose);
                T(Catalog.Bosses[boss].Name,333,78,Catalog.Bosses[boss].Color,2);
                R(Pink,303,112,3,120);T("VS",295,218,Gold,1);return;
            }
            if(shot=="band")
            {
                R(Color.FromArgb(39,Ink),21,49,598,232);
                Player(269,227,0,true,4);LargeFriend(153,225,Color.FromArgb(166,77,116));LargeFriend(424,223,Cyan);
                Drum(423,228);Amp(119,237,false);Amp(488,239,false);
                for(int n=0;n<3;n++){int x=177+n*132;T("*",x,104+(n%2)*17,n%2==0?Gold:Cyan,2);}
                return;
            }
            if(shot=="travel")
            {
                R(Color.FromArgb(75,Ink),21,49,598,232);
                int sway=reducedMotion?0:(int)(Math.Sin(animateTime*3)*2);
                GraphicsState van=g.Save();g.TranslateTransform(79,225+sway);g.ScaleTransform(2,2);Van(0,0);g.Restore(van);
                Player(495,228,0,false,3);
                T(Titles[Clamp(stage,0,8)],363,122,Cream,1);
                for(int n=0;n<4;n++)R(Color.FromArgb(108,113,117),65+n*61,258,32,2);return;
            }
            if(shot=="crowd")
            {
                R(Color.FromArgb(47,Ink),21,49,598,232);Player(321,218,0,true,4);
                for(int row=0;row<2;row++)for(int n=0;n<27;n++)
                {
                    int x=28+n*23+row*9,y=246+row*23;
                    int wave=reducedMotion?0:(int)(Math.Sin(animateTime*4+n)*2);
                    Color c=n%3==0?Color.FromArgb(125,67,107):n%3==1?Color.FromArgb(57,112,126):Color.FromArgb(112,101,130);
                    R(c,x,y+wave,9,9);R(c,x-4,y+7+wave,17,18);if(n%4==0){R(c,x-7,y-10+wave,3,20);R(c,x+13,y-8+wave,3,20);}
                }
                return;
            }
        }
        private void LargeFriend(int x,int y,Color shirt)
        {GraphicsState s=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(2,2);StageFriend(0,0,shirt);g.Restore(s);}
        private void Portrait(string name,int x,int y,int s)
        {
            string n=(name??"").ToLowerInvariant();bool papito=n.Contains("supla")||n.Contains("papito");bool nina=n.Contains("nina");bool bia=n.Contains("bia");bool duda=n.Contains("duda");bool chiado=n.Contains("chiado")||n.Contains("sergio");bool lista=n.Contains("lista")||n.Contains("cesar");bool maestro=n.Contains("maestro")||n.Contains("valter");
            Color skin=nina||duda?Color.FromArgb(196,139,111):Color.FromArgb(231,173,132);
            Color hair=papito?Gold:nina?Color.FromArgb(107,48,46):bia?Color.FromArgb(57,29,45):duda?Color.FromArgb(120,77,48):Color.FromArgb(60,41,40);
            Color shirt=papito?Ink:nina?Cyan:bia?Pink:duda?Color.FromArgb(129,99,158):lista?Color.FromArgb(131,66,160):maestro?Cream:Color.FromArgb(65,121,139);
            R(Color.FromArgb(36,Ink),x-23*s,y-4*s,46*s,14*s);
            R(hair,x-13*s,y-36*s,26*s,22*s);
            if(papito)
            {
                R(hair,x-14*s,y-39*s,4*s,11*s);R(hair,x-6*s,y-43*s,4*s,14*s);R(hair,x+3*s,y-41*s,4*s,12*s);R(hair,x+11*s,y-38*s,4*s,10*s);
            }
            else if(nina||bia||duda)
            {R(hair,x-15*s,y-29*s,6*s,31*s);R(hair,x+10*s,y-29*s,6*s,31*s);}
            R(skin,x-10*s,y-28*s,20*s,20*s);R(Color.FromArgb(160,102,82),x-11*s,y-20*s,2*s,6*s);R(Color.FromArgb(160,102,82),x+10*s,y-20*s,2*s,6*s);
            R(skin,x-4*s,y-8*s,8*s,9*s);R(shirt,x-20*s,y,40*s,12*s);R(shirt,x-14*s,y-3*s,28*s,5*s);
            if(papito||lista)
            {R(Ink,x-11*s,y-24*s,22*s,6*s);R(Color.FromArgb(81,94,107),x-7*s,y-23*s,4*s,s);R(Color.FromArgb(81,94,107),x+3*s,y-23*s,4*s,s);}
            else
            {R(Ink,x-6*s,y-22*s,3*s,2*s);R(Ink,x+4*s,y-22*s,3*s,2*s);R(hair,x-7*s,y-25*s,5*s,s);R(hair,x+3*s,y-25*s,5*s,s);}
            R(Color.FromArgb(173,109,91),x-2*s,y-18*s,4*s,3*s);R(Ink,x-5*s,y-11*s,11*s,2*s);R(Cream,x-3*s,y-11*s,7*s,s);
            if(papito){R(Cream,x-5*s,y-1*s,10*s,11*s);R(Pink,x-2*s,y+2*s,4*s,7*s);R(Muted,x-15*s,y,s,9*s);R(Muted,x+14*s,y,s,9*s);}
            if(chiado){R(hair,x-8*s,y-14*s,17*s,7*s);R(Ink,x-16*s,y-29*s,5*s,16*s);R(Ink,x+12*s,y-29*s,5*s,16*s);}
            if(maestro){R(Pink,x-s,y,3*s,10*s);}
        }
        private void SceneProp(int stage,int cx,int cy,int scale,int frame,string context)
        {
            GraphicsState s=g.Save();g.TranslateTransform(cx,cy);g.ScaleTransform(scale,scale);
            string detail=(context??"").ToLowerInvariant();
            bool paper=detail.Contains("nota")||detail.Contains("comprov")||detail.Contains("autoriza")||detail.Contains("credencia")||detail.Contains("patch")||detail.Contains("lista");
            if(paper)
            {
                R(Color.FromArgb(133,94,64),-69,-90,138,95);R(Cream,-62,-84,124,82);R(Muted,-18,-95,36,13);
                string heading=detail.Contains("patch")?"CANAIS DO PALCO":detail.Contains("nota")?"NOTA DO CONSERTO":"EQUIPE AUTORIZADA";
                T(heading,-heading.Length*3,-72,Ink,1);
                for(int row=0;row<4;row++){R(Color.FromArgb(108,117,118),-48,-51+row*12,76,2);T("+",41,-54+row*12,Color.FromArgb(43,121,96),1);}
                T("CONFERIDO",-24,8,Gold,1);g.Restore(s);return;
            }
            if(detail.Contains("tomad")||detail.Contains("consert")||detail.Contains("rodas")||detail.Contains("travas"))
            {
                R(Color.FromArgb(55,65,70),-80,-76,160,65);Box(-80,-76,160,65,Muted);
                for(int n=0;n<3;n++){int x=-57+n*45;R(Cream,x,-59,25,27);R(Ink,x+6,-53,3,7);R(Ink,x+15,-53,3,7);}
                Line(Gold,-64,-15,-39,-4);Line(Gold,-39,-4,12,-4);Line(Gold,12,-4,48,-14);R(Pink,44,-17,16,6);
                T("CONFIRA OS CONECTORES",-60,9,Gold,1);g.Restore(s);return;
            }
            if(stage==8&&detail.Contains("cartaz"))
            {
                for(int n=0;n<4;n++){int x=-82+n*43;R(n%2==0?Pink:Gold,x,-87,37,73);Box(x,-87,37,73,Cream);T(n%2==0?"PUNK":"ROCK",x+6,-74,Ink,1);R(Ink,x+8,-49,21,18);}
                T("CARTAZES DO SALAO",-48,8,Cream,1);g.Restore(s);return;
            }
            if(stage==2&&detail.Contains("fonte"))
            {
                R(Ink,-70,-84,80,78);Box(-70,-84,80,78,Muted);Box(-60,-64,60,50,Cyan);R(Gold,-59,-77,10,2);
                R(Color.FromArgb(54,64,69),33,-51,42,42);Box(33,-51,42,42,Gold);T("+",51,-36,Gold,1);Line(Gold,13,-24,32,-24);
                T("AMP E FONTE",-33,10,Cream,1);g.Restore(s);return;
            }
            if(stage==0)
            {
                R(Color.FromArgb(57,44,56),-63,-74,126,64);Box(-63,-74,126,64,Gold);R(Gold,-17,-86,34,12);R(Cream,-11,-56,22,30);
                T("KIT DA BANDA",-36,-5,Gold,1);T("MIC / GUITARRA / CABOS",-63,9,Cream,1);
            }
            else if(stage==1)
            {
                for(int n=0;n<3;n++)
                {int x=-69+n*49;R(n%2==0?Pink:Gold,x,-80,42,57);R(Ink,x+4,-74,34,34);Box(x+8,-70,26,26,Muted);R(n%2==0?Cyan:Pink,x+16,-62,10,10);T("LP",x+15,-36,Ink,1);}
                T("DISCOS E FANZINES",-48,-4,Cream,1);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(45,63,67),-79,-87,158,79);Box(-79,-87,158,79,Muted);
                string[] words={"SOL","RAIO","LUA"};Color[] colors={Gold,Cyan,Pink};
                for(int n=0;n<3;n++){int x=-60+n*48;R(colors[n],x,-65,25,22);R(n==frame%3?Cream:Ink,x+6,-59,13,10);T(words[n],x+2,-31,Cream,1);}
                T("LIGUE NA ORDEM",-39,3,Gold,1);
            }
            else if(stage==3)
            {
                R(Color.FromArgb(60,70,77),-78,-84,156,75);Box(-78,-84,156,75,Muted);
                R(Ink,-69,-72,62,43);for(int n=0;n<7;n++)Line(Cyan,-64+n*7,-52+(n%2)*8,-57+n*7,-44-(n%2)*8);
                for(int n=0;n<3;n++){R(Gold,8+n*22,-69,12,28);R(Cream,10+n*22,-72,8,5);R(Color.FromArgb(79,56,49),8+n*22,-37,12,5);}
                T("SEM CHIADO",-27,4,Gold,1);
            }
            else if(stage==4)
            {
                R(Color.FromArgb(137,95,61),-55,-89,110,94);R(Cream,-48,-82,96,77);R(Muted,-16,-95,32,14);T("LISTA DA BANDA",-39,-70,Ink,1);
                string[] names={"SUPLA","NINA","BIA","DUDA"};for(int n=0;n<4;n++){T(names[n],-36,-51+n*12,Ink,1);T("+",29,-51+n*12,Color.FromArgb(44,118,94),1);}
            }
            else if(stage==5)
            {
                R(Cream,-69,-90,138,96);Box(-69,-90,138,96,Gold);T("ENSAIO / ROTEIRO",-45,-78,Ink,1);
                for(int n=0;n<4;n++){R(Muted,-54,-59+n*12,108,1);T((n+1)+".",-55,-57+n*12,Ink,1);R(Color.FromArgb(67,81,98),-35,-55+n*12,61,2);}
                T("TODO MUNDO JUNTO",-45,-3,Color.FromArgb(58,112,99),1);
            }
            else if(stage==6)
            {
                R(Color.FromArgb(64,62,73),-75,-67,65,62);Box(-75,-67,65,62,Cyan);R(Color.FromArgb(64,62,73),4,-91,73,86);Box(4,-91,73,86,Gold);
                T("AMP",-52,-43,Cyan,1);T("CABOS",23,-59,Gold,1);T("CARGA DO SHOW",-36,11,Cream,1);
            }
            else if(stage==7)
            {
                R(Color.FromArgb(45,53,67),-89,-92,178,93);Box(-89,-92,178,93,Muted);
                for(int n=0;n<8;n++){int x=-75+n*20;R(Cyan,x,-80,9,10);R(Ink,x+3,-60,2,44);R(n%2==0?Gold:Pink,x-1,-46+(n%3)*8,11,5);T((n+1).ToString(),x+2,-8,Cream,1);}
                T("O SOM DA BANDA",-39,12,Gold,1);
            }
            else
            {
                R(Color.FromArgb(92,42,102),-73,-88,146,93);Box(-73,-88,146,93,Gold);Box(-67,-82,134,81,Pink);
                T("CONVITE ROXO",-36,-69,Gold,1);T("MADAME SATA",-33,-47,Cream,1);
                for(int n=0;n<3;n++){R(Gold,-44+n*33,-25,17,12);T("+",-38+n*33,-22,Ink,1);}
            }
            g.Restore(s);
        }
        private void Tableau(int stage,int act,bool cast)
        {
            R(Color.FromArgb(25,32,49),21,49,598,232);
            // Layered silhouettes establish place; these narrative tableaux do
            // not simulate a map or claim to reproduce an actual historical gig.
            for(int i=0;i<19;i++)
            {
                int x=22+i*34;int h=27+(i*19)%50;R(Color.FromArgb(43,53,70),x,148-h,28,h);
                for(int xx=x+4;xx<x+25;xx+=7)R(Color.FromArgb(99,112,124),xx,152-h,3,4);
            }
            R(FloorColor(stage,""),21,148,598,133);
            if(stage==0)
            {
                R(Color.FromArgb(213,55,56),94,83,453,12);R(Color.FromArgb(213,55,56),101,91,14,103);R(Color.FromArgb(213,55,56),522,91,14,103);
                R(Color.FromArgb(61,109,123),127,98,383,51);for(int x=131;x<505;x+=18)R(Color.FromArgb(154,190,184),x,102,12,40);
                T("MASP",277,115,Cream,3);Van(100,232);Tree(572,217);
                R(Color.FromArgb(82,72,68),384,222,37,25);Box(384,222,37,25,Gold);R(Gold,397,216,12,6);
            }
            else if(stage==1)
            {
                R(Color.FromArgb(43,35,47),64,65,512,139);
                for(int floor=0;floor<3;floor++)
                {
                    int y=82+floor*40;R(Color.FromArgb(157,94,83),65,y,510,4);
                    for(int i=0;i<8;i++){R(Color.FromArgb(32,30,40),78+i*61,y+9,49,24);R(i%2==0?Gold:Pink,78+i*61,y+9,49,3);}
                }
                T("GALERIA DO ROCK",166,68,Gold,3);Line(Muted,550,94,486,192);Line(Muted,558,94,494,192);
                for(int i=0;i<8;i++)Line(Muted,548-i*8,100+i*12,557-i*8,100+i*12);
            }
            else if(stage==2)
            {
                R(Color.FromArgb(170,196,179),21,60,598,91);R(Color.FromArgb(53,111,108),40,70,560,17);T("M  REPUBLICA / LINHA VERMELHA",145,75,Cream,1);
                R(Color.FromArgb(110,138,140),44,100,551,67);R(Color.FromArgb(47,103,105),44,158,551,9);
                for(int i=0;i<9;i++){R(Color.FromArgb(32,61,77),54+i*61,110,40,28);R(Color.FromArgb(192,210,191),61+i*61,115,26,4);}
                R(Gold,25,177,591,4);for(int x=28;x<615;x+=19)R(Color.FromArgb(76,105,95),x,184,9,3);
            }
            else if(stage==3)
            {
                R(Color.FromArgb(68,82,85),57,68,529,103);
                for(int i=0;i<3;i++){int y=81+i*30;R(Color.FromArgb(153,119,70),66,y,510,4);for(int x=76;x<565;x+=39){R(Color.FromArgb(51,54,67),x,y-15,26,15);R(Cyan,x+4,y-11,6,4);}}
                T("SANTA IFIGENIA / CONSERTOS",149,69,Gold,2);
                R(Color.FromArgb(88,67,57),353,202,189,29);R(Gold,353,202,189,4);for(int i=0;i<4;i++)Amp(374+i*39,198,false);
                Rival(469,225,0,true,(int)(animateTime*3)%2,false);
            }
            else if(stage==4)
            {
                R(Color.FromArgb(66,52,46),58,62,524,135);
                for(int y=66;y<196;y+=12)for(int x=62+(y/12%2)*15;x<580;x+=30){R(Color.FromArgb(100,69,54),x,y,27,9);R(Color.FromArgb(127,84,60),x,y,27,1);}
                R(Color.FromArgb(103,108,111),66,65,507,5);R(Color.FromArgb(103,108,111),70,65,7,132);R(Color.FromArgb(103,108,111),563,65,7,132);
                for(int x=82;x<560;x+=34){Line(Muted,x,70,x+16,87);Line(Muted,x+16,87,x+32,70);}
                R(Ink,173,84,296,52);Box(173,84,296,52,Gold);T("HANGAR 110",202,96,Gold,4);
                R(Gold,86,115,47,52);T("PUNK",93,124,Ink,1);T("ROCK",93,139,Ink,1);R(Pink,145,142,34,49);T("DIY",152,152,Ink,1);
                R(Ink,381,145,104,84);R(Color.FromArgb(124,84,63),381,145,15,84);R(Color.FromArgb(124,84,63),470,145,15,84);
                T("LISTA?",486,170,Gold,2);Rival(436,239,1,true,0,false);
            }
            else if(stage==5)
            {
                R(Color.FromArgb(61,52,48),49,61,538,114);for(int x=57;x<582;x+=13)for(int y=68;y<166;y+=12)R(Color.FromArgb(81,68,59),x,y,9,8);
                T("GARAGEM 013 / BIXIGA",164,79,Gold,3);R(Color.FromArgb(79,41,46),164,155,311,111);Box(164,155,311,111,Gold);
                Drum(380,204);Amp(191,224,false);Amp(465,222,false);StageFriend(386,221,Pink);StageFriend(454,234,Cyan);
            }
            else if(stage==6)
            {
                R(Color.FromArgb(71,104,92),21,142,598,16);R(Color.FromArgb(165,160,132),21,158,598,123);
                for(int i=0;i<4;i++){Tree(61+i*168,173);}
                R(Color.FromArgb(89,96,108),353,102,228,5);R(Color.FromArgb(89,96,108),353,104,6,93);R(Color.FromArgb(89,96,108),575,104,6,93);
                for(int i=0;i<8;i++){Line(Muted,360+i*26,82,378+i*26,102);}
                Van(91,235);R(Color.FromArgb(55,60,72),415,215,39,34);Box(415,215,39,34,Gold);R(Color.FromArgb(55,60,72),459,208,39,41);Box(459,208,39,41,Cyan);
                T("ANHANGABAU / MONTAGEM",169,119,Cream,2);
            }
            else if(stage==7)
            {
                R(Color.FromArgb(37,27,50),38,60,566,164);R(Color.FromArgb(96,95,117),38,67,566,5);
                for(int x=42;x<600;x+=27){Line(Muted,x,73,x+19,86);Line(Muted,x+19,73,x,86);}
                R(Ink,160,93,323,62);Box(160,93,323,62,Pink);T("PAPITO",214,106,Gold,5);
                Drum(367,198);Amp(189,205,false);Amp(486,207,false);StageFriend(398,218,Pink);StageFriend(457,225,Cyan);
                if(act==3)Rival(512,247,2,true,0,false);
                for(int i=0;i<37;i++){int x=27+i*16,y=272+(int)(Math.Sin(animateTime*5+i)*2);R(Color.FromArgb(62,51,78),x,y,7,7);R(Color.FromArgb(62,51,78),x-3,y+5,13,9);}
            }
            else
            {
                R(Color.FromArgb(59,27,43),51,59,539,161);
                for(int i=0;i<5;i++){int x=72+i*104;R(Color.FromArgb(103,52,64),x,75,76,135);Box(x,75,76,135,Color.FromArgb(145,91,91));R(Color.FromArgb(29,24,37),x+10,88,56,85);R(Gold,x+20,101,3,29);R(Gold,x+51,101,3,29);}
                R(Ink,157,58,326,34);T("MADAME SATA",191,68,Gold,4);R(Color.FromArgb(36,23,36),252,142,145,110);
                for(int x=259;x<391;x+=11)R(Color.FromArgb(83,42,65),x,145,6,106);
                T("UMA NOITE SECRETA",229,115,Cream,2);
            }
            int sway=reducedMotion?0:(int)(Math.Sin(time*2)*1.5);
            if(cast){Player(stage==7?270:263,236+sway,0,true,3);if(stage!=5&&stage!=7)StageFriend(322,246,Cyan);}
            R(Color.FromArgb(26,Ink),21,49,598,232);
        }
        private void StageFriend(int x,int y,Color shirt)
        {
            R(Color.FromArgb(54,33,39),x-8,y-31,16,12);R(Color.FromArgb(218,160,127),x-6,y-23,12,13);
            R(shirt,x-9,y-10,18,23);R(Ink,x-7,y+13,5,13);R(Ink,x+3,y+13,5,13);R(Cream,x-9,y+25,8,3);R(Cream,x+3,y+25,9,3);
        }
        private void Van(int x,int y)
        {
            R(Color.FromArgb(53,93,114),x,y-47,112,43);R(Color.FromArgb(133,178,184),x+6,y-42,45,18);R(Color.FromArgb(133,178,184),x+64,y-42,34,18);
            R(Cream,x+7,y-19,94,3);R(Ink,x+10,y-9,18,16);R(Ink,x+83,y-9,18,16);R(Muted,x+15,y-5,8,8);R(Muted,x+88,y-5,8,8);T("ROCK",x+57,y-11,Gold,1);
        }
        private void Tree(int x,int y)
        {R(Color.FromArgb(88,64,46),x-2,y-17,5,25);R(Color.FromArgb(37,88,63),x-19,y-44,39,29);R(Color.FromArgb(57,116,74),x-14,y-53,29,28);R(Color.FromArgb(87,136,83),x-7,y-53,15,9);}
        private void Drum(int x,int y)
        {R(Color.FromArgb(159,52,73),x-12,y-6,24,20);Box(x-12,y-6,24,20,Cream);R(Cream,x-20,y-20,13,2);R(Cream,x+8,y-18,15,2);R(Muted,x-14,y-18,1,13);R(Muted,x+15,y-16,1,11);}
        private void Amp(int x,int y,bool damage)
        {R(Ink,x-11,y-17,22,30);Box(x-11,y-17,22,30,damage?Pink:Muted);Box(x-7,y-9,14,17,Muted);R(Gold,x-6,y-13,4,1);}
        private void Star(int x,int y,Color c)
        {R(c,x,y-4,1,9);R(c,x-1,y-2,3,6);R(c,x-4,y-1,9,2);R(c,x-3,y+1,7,1);R(c,x-2,y+2,1,2);R(c,x+2,y+2,1,2);}
        private void DrawObstacle(Obstacle o,GameModel m)
        {
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            string kind=(o.Kind??"").ToLowerInvariant();
            if(kind=="wall"){Wall(o,m);return;}
            if(kind=="hazard"||kind=="cable"||kind=="short"||kind=="track"){Hazard(o,m);return;}
            R(Color.FromArgb(70,0,0,0),x+3,y+3,w,h);
            if(o.Kind=="amp"||o.Kind=="speaker")
            {
                R(Color.FromArgb(19,22,31),x,y,w,h);Box(x,y,w,h,Muted);
                for(int yy=y+5;yy<y+h-3;yy+=4)R(Color.FromArgb(60,64,77),x+4,yy,w-8,1);
                if(o.Kind=="amp")
                {
                    T("ROCK",x+12,y+3,Gold,1);
                    R(Color.FromArgb(54,55,71),x,y-7,w,4);R(m.ObjectiveHP>30?Cyan:Pink,x,y-7,w*Math.Max(0,m.ObjectiveHP)/100,4);
                }
                else
                {
                    Box(x+4,y+5,w-8,8,Color.FromArgb(83,74,99));Box(x+4,y+15,w-8,8,Color.FromArgb(83,74,99));
                    R(Pink,x+3,y+2,3,1);
                }
            }
            else if(o.Kind=="canteiro")
            {
                R(Color.FromArgb(133,132,113),x,y,w,h);R(Color.FromArgb(218,210,177),x,y,w,3);
                R(Color.FromArgb(48,85,60),x+3,y+4,w-6,h-7);
                for(int i=0;i<w-8;i+=6){R(Color.FromArgb(72,120,73),x+5+i,y+5+(i%3),4,h-10);R(Color.FromArgb(119,147,80),x+5+i,y+5+(i%3),2,2);}
            }
            else if(o.Kind=="banca")
            {
                R(Color.FromArgb(89,100,96),x,y,w,h);R(Color.FromArgb(39,63,64),x+3,y+7,w-6,h-10);
                for(int i=0;i<5;i++){R(i%2==0?Pink:Cream,x+5+i*7,y+11,5,9);R(Color.FromArgb(45,55,56),x+6+i*7,y+14,3,1);}
                R(Color.FromArgb(41,118,101),x-1,y,w+2,6);T("JORNAIS",x+2,y-9,Color.FromArgb(39,69,68),1);
            }
            else if(o.Kind=="banco")
            {
                R(Color.FromArgb(71,66,59),x+5,y+h-4,4,4);R(Color.FromArgb(71,66,59),x+w-9,y+h-4,4,4);
                for(int yy=y;yy<y+h-4;yy+=5){R(Color.FromArgb(132,91,63),x,yy,w,4);R(Color.FromArgb(168,124,83),x,yy,w,1);}
            }
            else if(o.Kind=="bar")
            {
                R(Color.FromArgb(84,43,70),x,y,w,h);R(Color.FromArgb(153,77,108),x,y,w,6);
                R(Color.FromArgb(47,26,48),x+3,y+8,w-6,h-11);
                for(int xx=x+5;xx<x+w-4;xx+=7){R(Cyan,xx,y+1,3,3);R(Gold,xx+1,y,1,1);}
                R(Pink,x,y+h-2,w,2);
            }
            else if(o.Kind=="mixer")
            {
                R(Color.FromArgb(21,25,38),x,y,w,h);Box(x,y,w,h,Muted);
                for(int xx=x+4;xx<x+w-3;xx+=6){R(Color.FromArgb(65,72,87),xx,y+4,2,h-8);R(xx%2==0?Cyan:Pink,xx-1,y+7+(xx%5),4,2);}
                R(Cyan,x+4,y+2,w-8,1);
            }
            else if(o.Kind=="pillar"||o.Kind=="predio")
            {
                if(m.Stage==2)
                {
                    R(Color.FromArgb(85,126,121),x,y,w,h);R(Color.FromArgb(140,174,155),x+3,y+3,w-10,h-6);R(Color.FromArgb(41,79,82),x+w-6,y,6,h);
                    for(int xx=x+4;xx<x+w-7;xx+=7)for(int yy=y+5;yy<y+h-3;yy+=8)R(Color.FromArgb(168,190,168),xx,yy,5,5);
                    R(Color.FromArgb(35,88,90),x,y+26,w-7,7);T("M",x+w/2-5,y+26,Cream,1);
                }
                else if(m.Stage==8)
                {
                    R(Color.FromArgb(91,71,83),x,y,w,h);R(Color.FromArgb(161,126,129),x,y,w,5);R(Color.FromArgb(51,36,53),x+w-7,y,7,h);
                    for(int xx=x+5;xx<x+w-8;xx+=9)R(Color.FromArgb(133,104,113),xx,y+8,3,h-16);
                    R(Gold,x+4,y+7,w-15,2);R(Gold,x+4,y+h-12,w-15,2);
                }
                else
                {
                    R(Color.FromArgb(110,99,99),x,y,w,h);R(Color.FromArgb(177,157,140),x,y,w,4);R(Color.FromArgb(63,59,72),x+w-7,y,7,h);
                    for(int yy=y+8;yy<y+h-5;yy+=17)R(Color.FromArgb(142,125,119),x+4,yy,w-15,2);
                    R(Color.FromArgb(188,128,82),x+3,y+28,w-13,11);R(Color.FromArgb(42,38,48),x+5,y+31,w-17,5);
                }
            }
            else if(o.Kind=="turnstile")
            {
                R(Color.FromArgb(102,133,127),x,y,w,h);Box(x,y,w,h,Color.FromArgb(48,79,80));
                for(int xx=x+4;xx<x+w-3;xx+=12){R(Color.FromArgb(190,203,183),xx,y+2,5,h-4);R(Cyan,xx,y+2,3,2);Line(Color.FromArgb(46,80,81),xx+3,y+6,xx+9,y+10);}
            }
            else if(o.Kind=="sofa")
            {
                R(Color.FromArgb(64,77,62),x,y,w,h);R(Color.FromArgb(92,105,77),x+3,y+3,w-6,h-7);
                R(Color.FromArgb(125,129,89),x+3,y+2,w-6,4);R(Color.FromArgb(44,58,49),x+2,y+5,5,h-7);R(Color.FromArgb(44,58,49),x+w-7,y+5,5,h-7);
                R(Color.FromArgb(55,70,52),x+w/2,y+7,1,h-11);
            }
            else if(o.Kind=="rack")
            {
                R(Color.FromArgb(34,37,43),x,y,w,h);Box(x,y,w,h,Muted);
                for(int yy=y+3;yy<y+h-3;yy+=6){R(Color.FromArgb(77,78,82),x+3,yy,w-6,4);R(Cyan,x+5,yy+1,2,1);R(Gold,x+w-8,yy+1,3,1);}
            }
            else if(o.Kind=="monitor"||o.Kind=="caixa")
            {
                R(Color.FromArgb(54,56,71),x,y,w,h);R(Color.FromArgb(77,80,93),x,y,w,4);
                R(Color.FromArgb(26,30,44),x+3,y+5,w-6,h-8);Box(x+6,y+8,w-12,h-14,Color.FromArgb(71,76,92));
                R(Cyan,x+3,y+h-3,3,1);
            }
            else if(o.Kind=="tower")
            {
                R(Color.FromArgb(22,23,36),x,y,w,h);Box(x,y,w,h,Color.FromArgb(130,133,151));
                for(int yy=y+3;yy<y+h-4;yy+=9){Line(Muted,x+3,yy,x+w-4,yy+7);Line(Muted,x+w-4,yy,x+3,yy+7);}
                R(Pink,x+4,y+4,w-8,4);
            }
            else if(kind=="crate")
            {
                R(Color.FromArgb(91,74,58),x,y,w,h);Box(x,y,w,h,Color.FromArgb(172,135,83));
                Line(Color.FromArgb(158,120,77),x+3,y+3,x+w-4,y+h-4);Line(Color.FromArgb(158,120,77),x+w-4,y+3,x+3,y+h-4);
            }
            else
            {
                R(Color.FromArgb(76,72,90),x,y,w,h);Box(x,y,w,h,Muted);
            }
        }
        private void Wall(Obstacle o,GameModel m)
        {
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            R(Color.FromArgb(70,0,0,0),x+4,y+5,w,h);
            if(m.Stage==0)
            {
                R(Color.FromArgb(147,137,118),x,y,w,h);R(Color.FromArgb(215,202,169),x,y,w,4);
                for(int xx=x+8;xx<x+w-5;xx+=22)R(Color.FromArgb(112,112,103),xx,y+6,1,h-10);
                R(Color.FromArgb(187,56,56),x,y+h-5,w,5);
            }
            else if(m.Stage==2)
            {
                R(Color.FromArgb(111,154,135),x,y,w,h);
                for(int xx=x+3;xx<x+w-3;xx+=8)for(int yy=y+3;yy<y+h-3;yy+=8)R(Color.FromArgb(169,195,169),xx,yy,6,6);
                R(Color.FromArgb(52,111,103),x,y+h/2-3,w,7);R(Cream,x,y,Math.Max(0,w),2);
            }
            else if(m.Stage==4||m.Stage==8)
            {
                R(Color.FromArgb(60,27,60),x,y,w,h);for(int xx=x;xx<x+w;xx+=7)R(m.Stage==8?Color.FromArgb(105,43,62):Color.FromArgb(92,34,89),xx,y,4,h);
                R(m.Stage==8?Gold:Pink,x,y,w,2);R(Color.FromArgb(36,22,42),x,y+h-3,w,3);
            }
            else if(m.Stage==5)
            {
                R(Color.FromArgb(47,43,44),x,y,w,h);
                for(int xx=x+3;xx<x+w-4;xx+=10)for(int yy=y+3;yy<y+h-3;yy+=9)
                {R(Color.FromArgb(74,63,57),xx,yy,7,6);R(Color.FromArgb(100,79,63),xx,yy,5,1);}
                R(Color.FromArgb(148,101,65),x,y+h-3,w,3);
            }
            else if(m.Stage==7)
            {
                R(Color.FromArgb(29,31,44),x,y,w,h);Box(x,y,w,h,Muted);
                if(w>=h)for(int xx=x+3;xx<x+w-8;xx+=14){Line(Muted,xx,y+2,xx+10,y+h-3);Line(Muted,xx+10,y+2,xx,y+h-3);}
                else for(int yy=y+3;yy<y+h-8;yy+=14){Line(Muted,x+2,yy,x+w-3,yy+10);Line(Muted,x+w-3,yy,x+2,yy+10);}
            }
            else
            {
                Color c=m.Stage==1?Color.FromArgb(112,86,91):m.Stage==3?Color.FromArgb(81,96,95):Color.FromArgb(100,123,103);
                R(c,x,y,w,h);R(Color.FromArgb(176,171,151),x,y,w,3);
                for(int xx=x+5;xx<x+w-4;xx+=12)R(Color.FromArgb(42,50,56),xx,y+6,2,h-10);
            }
        }
        private void Hazard(Obstacle o,GameModel m)
        {
            float phase=(m.HazardClock+(o.X+o.Y)*.003f)%5;bool active=phase>3.8f;
            Color c=active?Pink:phase>3?Gold:Color.FromArgb(92,115,117);
            int x=(int)o.X,y=(int)o.Y,w=(int)o.W,h=(int)o.H;
            R(Color.FromArgb(active?64:25,c),x,y,w,h);Box(x,y,w,h,c);
            if(w>=h)
            {
                int yy=y+h/2;
                for(int xx=x+3;xx<x+w-5;xx+=9)
                {
                    if(active){int dy=((xx/9+(int)(animateTime*14))%2==0)?-h/3:h/3;Line(c,xx,yy,xx+4,yy+dy);Line(c,xx+4,yy+dy,xx+8,yy);}
                    else R(c,xx,yy,4,2);
                }
            }
            else
            {
                int xx=x+w/2;
                for(int yy=y+3;yy<y+h-5;yy+=9)
                {
                    if(active){int dx=((yy/9+(int)(animateTime*14))%2==0)?-w/3:w/3;Line(c,xx,yy,xx+dx,yy+4);Line(c,xx+dx,yy+4,xx,yy+8);}
                    else R(c,xx,yy,2,4);
                }
            }
            if(phase>3){T("!",x+w/2-2,y-13,c,1);}
        }
        private void DrawExit(GameModel m)
        {
            if(!Visible(m.ExitX-34,m.ExitY-40,68,80))return;int x=(int)m.ExitX,y=(int)m.ExitY;bool ready=m.ReadyToExit();Color c=ready?Cyan:Muted;
            if(m.Stage==0||m.Stage==6){Van(x-28,y+8);}
            else
            {R(Color.FromArgb(24,28,43),x-16,y-29,33,49);Box(x-16,y-29,33,49,c);R(c,x-12,y-25,25,3);R(Gold,x+8,y-2,2,2);}
            Label(ready?"F / PROXIMO CAPITULO":"SAIDA DO LOCAL",x,y+28,ready?Gold:Muted);
        }
        private static readonly Dictionary<char,string> Glyphs = new Dictionary<char,string>
        {
            {'A',"0E11111F111111"},{'B',"1E11111E11111E"},{'C',"0F10101010100F"},{'D',"1E11111111111E"},
            {'E',"1F10101E10101F"},{'F',"1F10101E101010"},{'G',"0F10101711110F"},{'H',"1111111F111111"},
            {'I',"0E04040404040E"},{'J',"0702020212120C"},{'K',"11121418141211"},{'L',"1010101010101F"},
            {'M',"111B1515111111"},{'N',"11191513111111"},{'O',"0E11111111110E"},{'P',"1E11111E101010"},
            {'Q',"0E11111115120D"},{'R',"1E11111E141211"},{'S',"0F10100E01011E"},{'T',"1F040404040404"},
            {'U',"1111111111110E"},{'V',"11111111110A04"},{'W',"11111115151B11"},{'X',"11110A040A1111"},
            {'Y',"11110A04040404"},{'Z',"1F01020408101F"},{'0',"0E11131519110E"},{'1',"040C040404040E"},
            {'2',"0E11010204081F"},{'3',"1E01010E01011E"},{'4',"02060A121F0202"},{'5',"1F101E0101110E"},
            {'6',"0610101E11110E"},{'7',"1F010204080808"},{'8',"0E11110E11110E"},{'9',"0E11110F01010C"},
            {' ',"00000000000000"},{'.',"00000000000C0C"},{',',"00000000000C08"},{':',"000C0C000C0C00"},
            {';',"000C0C000C0C08"},{'!',"04040404040004"},{'?',"0E110102040004"},{'-',"0000001F000000"},
            {'+',"0004041F040400"},{'/',"01010204081010"},{'\\',"10100804020101"},{'|',"04040404040404"},
            {'(',"02040808080402"},{')',"08040202020408"},{'[',"0E08080808080E"},{']',"0E02020202020E"},
            {'%',"191A0204080B13"},{'=',"00001F001F0000"},{'>',"10080402040810"},{'<',"01020408040201"},
            {'*',"000A041F040A00"},{'"',"0A0A0A00000000"},{'\'',"04040400000000"},{'_',"0000000000001F"},{'#',"0A0A1F0A1F0A0A"}
        };
        private static char Fold(char c)
        {
            c=Char.ToUpperInvariant(c);
            if(c=='—'||c=='–')return '-';if(c=='→')return '>';if(c=='…')return '.';if(c=='’')return '\'';
            if("ÁÀÃÂÄ".IndexOf(c)>=0)return 'A';if("ÉÈÊË".IndexOf(c)>=0)return 'E';if("ÍÌÎÏ".IndexOf(c)>=0)return 'I';
            if("ÓÒÕÔÖ".IndexOf(c)>=0)return 'O';if("ÚÙÛÜ".IndexOf(c)>=0)return 'U';if(c=='Ç')return 'C';return c;
        }
        private void T(string text,int x,int y,Color color,int scale)
        {
            if(String.IsNullOrEmpty(text))return;
            int start=x;
            foreach(char raw in text)
            {
                if(raw=='\n'){x=start;y+=9*scale;continue;}
                string rows; if(!Glyphs.TryGetValue(Fold(raw),out rows))rows=Glyphs['?'];
                for(int row=0;row<7;row++)
                {
                    int bits=Convert.ToInt32(rows.Substring(row*2,2),16);
                    for(int col=0;col<5;col++)if((bits&(1<<(4-col)))!=0)R(color,x+col*scale,y+row*scale,scale,scale);
                }
                x+=6*scale;
            }
        }
        private int Wrap(string text,int x,int y,int width,Color color,int scale,int lineHeight)
        {
            if(String.IsNullOrEmpty(text))return y;
            int chars=Math.Max(1,width/(6*scale));string line="";
            foreach(string word in text.Split(' '))
            {
                if(line.Length>0&&line.Length+word.Length+1>chars){T(line,x,y,color,scale);y+=lineHeight;line="";}
                line+=(line.Length>0?" ":"")+word;
            }
            if(line.Length>0){T(line,x,y,color,scale);y+=lineHeight;}return y;
        }
        private void Player(int x,int y,int frame,bool performing,int scale,bool carrying=false)
        {
            // Original 13x23 blond punk sprite, two-step walk and guitar pose.
            int s=scale;int step=frame==1?1:0;
            R(Color.FromArgb(80,0,0,0),x-7*s,y+6*s,15*s,3*s);
            R(Gold,x-5*s,y-15*s,10*s,5*s);R(Gold,x-6*s,y-17*s,2*s,5*s);R(Gold,x-2*s,y-19*s,2*s,6*s);R(Gold,x+2*s,y-18*s,2*s,5*s);R(Gold,x+5*s,y-16*s,2*s,4*s);
            R(Color.FromArgb(241,187,143),x-4*s,y-10*s,8*s,6*s);R(Ink,x-4*s,y-9*s,8*s,2*s);R(Cream,x+2*s,y-6*s,3*s,s);
            R(Ink,x-5*s,y-4*s,10*s,10*s);R(Muted,x-5*s,y-4*s,s,9*s);R(Muted,x+4*s,y-4*s,s,9*s);
            R(Cream,x-2*s,y-3*s,4*s,5*s);R(Pink,x-s,y-s,2*s,3*s);
            R(Color.FromArgb(241,187,143),x-7*s,y-s,2*s,5*s);R(Color.FromArgb(241,187,143),x+5*s,y-s,2*s,5*s);
            R(Color.FromArgb(42,48,68),x-4*s,y+6*s,3*s,(4+step)*s);R(Color.FromArgb(42,48,68),x+s,y+6*s,3*s,(5-step)*s);
            R(Cream,x-5*s,y+(10+step)*s,4*s,2*s);R(Cream,x+s,y+(11-step)*s,5*s,2*s);
            // Cherry-red guitar and pale fretboard.
            if(carrying)
            {
                R(Color.FromArgb(73,51,63),x-8*s,y-s,17*s,12*s);Box(x-8*s,y-s,17*s,12*s,Gold);R(Cream,x-2*s,y+2*s,5*s,6*s);
                R(Color.FromArgb(241,187,143),x-10*s,y+s,3*s,5*s);R(Color.FromArgb(241,187,143),x+8*s,y+s,3*s,5*s);
            }
            else {R(Pink,x+3*s,y+s,5*s,6*s);R(Pink,x+s,y+3*s,8*s,3*s);R(Gold,x+7*s,y-s,6*s,2*s);R(Cream,x+12*s,y-2*s,2*s,3*s);}
            if(performing){T("*",x-15*s,y-11*s,Cyan,s);T("*",x+12*s,y-14*s,Gold,s);}
        }
        public void Dispose(){foreach(SolidBrush b in brushes.Values)b.Dispose();brushes.Clear();}
    }
}


// MODULE: Services.cs
namespace SuplaSP_a2f76d8d7360
{
    [Serializable]
    public sealed class SaveData
    {
        public int Version = 2;
        public int Unlocked = 1;
        public int[] BestScores = new int[9];
        public int[] Stars = new int[9];
        public int[] BestStars = new int[9];
        public bool[] Completed = new bool[9];
        public bool[] Secrets = new bool[9];
        public int BestScore;
        public int TotalFans;
        public int Difficulty = 1;
        public bool Sound = true;
        public bool Music = true;
        public bool Shake = true;
        public bool ReducedMotion;
        public bool SecretUnlocked;
        public float MusicVolume = .45f;
        public float SfxVolume = .7f;
        public float VoiceVolume = .8f; // Legacy XML compatibility only; not used by the V4.2 audio engine.
        public int TotalWins;
        public List<string> Achievements = new List<string>();
        public List<string> QuestFlags = new List<string>();
    }

    // Versioned local progress: a failed or interrupted write never truncates progress.xml.
    public sealed class SaveStore
    {
        public readonly string DirectoryPath;
        public readonly string FilePath;
        public string LastError { get; private set; }
        private bool newerVersion;
        private readonly object gate = new object();
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(SaveData));

        public SaveStore(string directory = null)
        {
            DirectoryPath = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SuplaSP");
            FilePath = Path.Combine(DirectoryPath, "progress.xml");
            LastError = "";
        }

        public SaveData Load()
        {
            lock (gate)
            {
                LastError = "";
                newerVersion = false;
                if (!File.Exists(FilePath))
                {
                    if (File.Exists(FilePath + ".bak")) return RecoverBackup("Arquivo principal ausente. ");
                    return new SaveData();
                }
                try { return Read(FilePath); }
                catch (NotSupportedException)
                {
                    newerVersion = true;
                    LastError = "O progresso pertence a uma versao mais nova. Salvamento protegido; arquivo preservado.";
                    return new SaveData();
                }
                catch (Exception ex)
                {
                    LastError = "Progresso ilegivel: " + SafeMessage(ex) + ". ";
                    try
                    {
                        string quarantine = FilePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                        File.Move(FilePath, quarantine);
                    }
                    catch { LastError += "Nao foi possivel separar o arquivo danificado. "; }
                    return RecoverBackup(LastError);
                }
            }
        }

        private SaveData RecoverBackup(string prefix)
        {
            if (File.Exists(FilePath + ".bak"))
            {
                try
                {
                    SaveData backup = Read(FilePath + ".bak");
                    LastError = prefix + "Backup recuperado.";
                    return backup;
                }
                catch (NotSupportedException)
                {
                    newerVersion = true;
                    LastError = prefix + "Backup de uma versao mais nova preservado; salvamento protegido.";
                    return new SaveData();
                }
                catch { }
            }
            LastError = prefix + "Nenhum backup valido; iniciando progresso temporario.";
            return new SaveData();
        }

        private static SaveData Read(string path)
        {
            XmlReaderSettings settings = new XmlReaderSettings();
            settings.DtdProcessing = DtdProcessing.Prohibit;
            settings.XmlResolver = null;
            settings.MaxCharactersInDocument = 262144;
            using (XmlReader reader = XmlReader.Create(path, settings))
            {
                SaveData data = (SaveData)Serializer.Deserialize(reader);
                if (data == null) throw new InvalidDataException("Arquivo vazio");
                if (data.Version > 2) throw new NotSupportedException("Versao futura");
                if (data.Version < 1) throw new InvalidDataException("Versao invalida");
                if (data.Version == 1) MigrateLegacy(data);
                Normalize(data);
                return data;
            }
        }

        public bool Save(SaveData data)
        {
            lock (gate)
            {
                if (newerVersion)
                {
                    LastError = "Salvamento protegido: existe progresso de uma versao mais nova.";
                    return false;
                }
                if (data == null) { LastError = "Progresso nao informado."; return false; }
                // Also protect callers that save before explicitly calling Load().
                string existing = File.Exists(FilePath) ? FilePath : File.Exists(FilePath + ".bak") ? FilePath + ".bak" : null;
                if (existing != null)
                {
                    try { Read(existing); }
                    catch (NotSupportedException)
                    {
                        newerVersion = true;
                        LastError = "Salvamento protegido: existe progresso de uma versao mais nova.";
                        return false;
                    }
                    catch { /* A recoverable damaged checkpoint must not prevent writing the recovered session. */ }
                }
                string temporary = FilePath + ".tmp-" + Guid.NewGuid().ToString("N");
                try
                {
                    if (data.Version == 1) MigrateLegacy(data);
                    if (data.Version != 2) throw new NotSupportedException("Versao invalida");
                    Normalize(data);
                    Directory.CreateDirectory(DirectoryPath);
                    XmlWriterSettings settings = new XmlWriterSettings();
                    settings.Encoding = new UTF8Encoding(false);
                    settings.Indent = true;
                    using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        using (XmlWriter writer = XmlWriter.Create(stream, settings))
                        {
                            Serializer.Serialize(writer, data);
                            writer.Flush();
                            stream.Flush(true);
                        }
                    }
                    Read(temporary); // Verify the complete serialized file before replacing the checkpoint.
                    if (File.Exists(FilePath))
                    {
                        // .NET/NTFS atomic replace keeps the immediately previous good checkpoint.
                        File.Replace(temporary, FilePath, FilePath + ".bak", true);
                    }
                    else File.Move(temporary, FilePath);
                    LastError = "";
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = "Nao foi possivel salvar: " + SafeMessage(ex);
                    return false;
                }
                finally
                {
                    try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
                }
            }
        }

        private static string SafeMessage(Exception ex)
        {
            while (ex.InnerException != null) ex = ex.InnerException;
            return ex.Message.Replace("\r", " ").Replace("\n", " ");
        }

        private static int Clamp(int value, int min, int max) { return Math.Min(max, Math.Max(min, value)); }
        private static int[] Resize(int[] source)
        {
            int[] result = new int[9];
            if (source != null) Array.Copy(source, result, Math.Min(9, source.Length));
            return result;
        }
        private static bool[] Resize(bool[] source)
        {
            bool[] result = new bool[9];
            if (source != null) Array.Copy(source, result, Math.Min(9, source.Length));
            return result;
        }
        private static float Volume(float value, float fallback)
        { return Single.IsNaN(value) || Single.IsInfinity(value) ? fallback : Math.Max(0, Math.Min(1, value)); }
        private static List<string> CleanFlags(List<string> source, int maximum)
        {
            List<string> clean = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (source != null) foreach (string item in source)
            {
                if (clean.Count >= maximum) break;
                if (!String.IsNullOrWhiteSpace(item) && item.Length <= 100 && seen.Add(item)) clean.Add(item);
            }
            return clean;
        }
        private static void MigrateLegacy(SaveData data)
        {
            // Old route: Paulista, Augusta, Centro, rehearsal, show.
            // Preserve those records in the expanded route, but do not skip new intervening chapters.
            int[] map = { 0, 4, 2, 5, 7 };
            int[] scores = new int[9], stars = new int[9];
            bool[] completed = new bool[9], secrets = new bool[9];
            for (int old = 0; old < 5; old++)
            {
                int destination = map[old];
                if (data.BestScores != null && old < data.BestScores.Length) scores[destination] = data.BestScores[old];
                if (data.BestStars != null && old < data.BestStars.Length) stars[destination] = data.BestStars[old];
                if (data.Stars != null && old < data.Stars.Length) stars[destination] = Math.Max(stars[destination], data.Stars[old]);
                completed[destination] = (data.Completed != null && old < data.Completed.Length && data.Completed[old]) || old < data.Unlocked - 1 || (old == 4 && data.TotalWins > 0);
                if (data.Secrets != null && old < data.Secrets.Length) secrets[destination] = data.Secrets[old];
            }
            data.BestScores = scores; data.BestStars = stars; data.Stars = (int[])stars.Clone();
            data.Completed = completed; data.Secrets = secrets; data.Version = 2;
            data.Unlocked = 1;
            while (data.Unlocked < 8 && completed[data.Unlocked - 1]) data.Unlocked++;
            data.SecretUnlocked = false;
        }
        private static void Normalize(SaveData data)
        {
            data.Unlocked = Clamp(data.Unlocked, 1, 8);
            data.Difficulty = Clamp(data.Difficulty, 0, 2);
            data.TotalWins = Math.Max(0, data.TotalWins);
            data.BestScore = Math.Max(0, data.BestScore);
            data.TotalFans = Math.Max(0, data.TotalFans);
            data.BestScores = Resize(data.BestScores);
            data.Stars = Resize(data.Stars);
            data.BestStars = Resize(data.BestStars);
            data.Secrets = Resize(data.Secrets);
            data.Completed = Resize(data.Completed);
            for (int i = 0; i < 9; i++)
            {
                data.BestScores[i] = Math.Max(0, data.BestScores[i]);
                data.BestStars[i] = Clamp(Math.Max(data.BestStars[i], data.Stars[i]), 0, 3);
                data.Stars[i] = data.BestStars[i];
            }
            if (data.Achievements == null) data.Achievements = new List<string>();
            HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);
            List<string> clean = new List<string>();
            foreach (string item in data.Achievements)
            {
                if (clean.Count >= 64) break;
                if (!String.IsNullOrWhiteSpace(item) && item.Length <= 100 && unique.Add(item)) clean.Add(item);
            }
            data.Achievements = clean;
            data.QuestFlags = CleanFlags(data.QuestFlags, 256);
            data.MusicVolume = Volume(data.MusicVolume, .45f);
            data.SfxVolume = Volume(data.SfxVolume, .7f);
            data.VoiceVolume = Volume(data.VoiceVolume, .8f);
        }
    }

}

'@
if (-not ('SuplaSP_a2f76d8d7360.Launcher' -as [type])) {
    Add-Type -TypeDefinition $source -Language CSharp -ReferencedAssemblies @(
        'System.dll', 'System.Core.dll', 'System.Drawing.dll',
        'System.Windows.Forms.dll', 'System.Xml.dll'
    ) -ErrorAction Stop
}
if ($CompileOnly) { Write-Output 'Compilacao concluida.'; return }
[SuplaSP_a2f76d8d7360.Launcher]::Run($PSScriptRoot)
