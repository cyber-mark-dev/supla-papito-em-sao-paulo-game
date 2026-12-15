using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Serialization;
using SuplaSP;

public static class V4ServiceTests
{
    private static int checks;
    private static void Assert(bool condition, string name)
    { checks++; if (!condition) throw new Exception("FAIL " + name); Console.WriteLine("PASS " + name); }
    private static void RawSave(string file, SaveData data)
    { using (StreamWriter w = new StreamWriter(file)) new XmlSerializer(typeof(SaveData)).Serialize(w, data); }
    private static short[] Render(PcmMixer mixer, int frames, bool music, float musicVolume, float effectVolume, float voiceVolume)
    { short[] result = new short[frames * 2]; mixer.Render(result, frames, music, musicVolume, effectVolume, voiceVolume); return result; }
    private static int Peak(short[] data) { int result = 0; foreach (short s in data) result = Math.Max(result, Math.Abs((int)s)); return result; }
    private static byte[] Mono8()
    {
        using (MemoryStream stream = new MemoryStream()) using (BinaryWriter w = new BinaryWriter(stream))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + 800); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(8000); w.Write(8000); w.Write((short)1); w.Write((short)8); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(800);
            for (int i = 0; i < 800; i++) w.Write((byte)(128 + 50 * Math.Sin(i * .15))); w.Flush(); return stream.ToArray();
        }
    }
    public static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "SuplaSP-v4-services-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore store = new SaveStore(root); SaveData data = store.Load();
            Assert(data.Version == 2 && data.BestScores.Length == 9 && data.BestStars.Length == 9 && data.QuestFlags.Count == 0, "V4 first-run nine slots and flags");
            Assert(!Directory.Exists(root), "load is non-mutating on first run");
            data.Unlocked = 8; data.Completed[7] = true; data.SecretUnlocked = true; data.Secrets[8] = true;
            data.QuestFlags.Add("masp.vinyl"); data.QuestFlags.Add("galeria.zine"); data.ReducedMotion = true; data.VoiceVolume = .3f;
            Assert(store.Save(data), "V4 save checkpoint"); SaveData roundtrip = store.Load();
            Assert(roundtrip.Unlocked == 8 && roundtrip.SecretUnlocked && roundtrip.Secrets[8] && roundtrip.Completed[7] && roundtrip.QuestFlags.Count == 2 && roundtrip.ReducedMotion && Math.Abs(roundtrip.VoiceVolume - .3f) < .001f, "V4 fields roundtrip");
            roundtrip.BestScores[8] = 2400; Assert(store.Save(roundtrip) && File.Exists(store.FilePath + ".bak"), "atomic previous backup exists");
            File.WriteAllText(store.FilePath, "broken"); roundtrip = store.Load();
            Assert(roundtrip.SecretUnlocked && store.LastError.Contains("Backup recuperado"), "corrupt primary backup recovery");
            Assert(Directory.GetFiles(root, "*.corrupt-*").Length == 1, "corrupt primary retained separately");
            Assert(store.Save(roundtrip), "recovered data can save");
            roundtrip.MusicVolume = Single.NaN; roundtrip.SfxVolume = Single.PositiveInfinity; roundtrip.VoiceVolume = -5;
            roundtrip.Unlocked = 99; roundtrip.QuestFlags.Add("masp.vinyl"); roundtrip.QuestFlags.Add(null); roundtrip.BestStars[8] = 40;
            Assert(store.Save(roundtrip), "invalid settings normalized safely"); roundtrip = store.Load();
            Assert(roundtrip.MusicVolume == .45f && roundtrip.SfxVolume == .7f && roundtrip.VoiceVolume == 0 && roundtrip.Unlocked == 8 && roundtrip.BestStars[8] == 3 && roundtrip.QuestFlags.Count == 2, "volume bounds and deduplicated flags");
            SaveData old = new SaveData { Version = 1, Unlocked = 5, TotalWins = 1, TotalFans = 1234, BestScore = 9999,
                BestScores = new int[] { 100, 200, 300, 400, 500 }, BestStars = new int[] { 1, 2, 3, 2, 3 }, Stars = new int[] { 1, 2, 3, 2, 3 },
                Completed = new bool[] { true, true, true, true, true }, Secrets = new bool[] { true, false, true, false, true } };
            RawSave(store.FilePath, old); SaveData migrated = store.Load();
            Assert(migrated.Version == 2 && migrated.BestScores[0] == 100 && migrated.BestScores[4] == 200 && migrated.BestScores[2] == 300 && migrated.BestScores[5] == 400 && migrated.BestScores[7] == 500, "legacy five-slot score migration map");
            Assert(migrated.Unlocked == 2 && !migrated.Completed[1] && migrated.Completed[7] && !migrated.SecretUnlocked, "migration opens first new gap without skipping chapters");
            Assert(migrated.Secrets[0] && migrated.Secrets[2] && migrated.Secrets[7] && migrated.TotalFans == 1234 && migrated.BestScore == 9999, "migration preserves collectibles reputation and records");
            Assert(store.Save(migrated), "migrated checkpoint persists as version two");
            string valid = File.ReadAllText(store.FilePath); string future = valid.Replace("<Version>2</Version>", "<Version>99</Version>"); File.WriteAllText(store.FilePath, future);
            store.Load(); Assert(!store.Save(new SaveData()) && File.ReadAllText(store.FilePath) == future, "future primary is protected");
            Assert(!new SaveStore(root).Save(new SaveData()) && File.ReadAllText(store.FilePath) == future, "future primary protected even before Load");
            File.Delete(store.FilePath); File.WriteAllText(store.FilePath + ".bak", future); store.Load();
            Assert(!store.Save(new SaveData()) && File.ReadAllText(store.FilePath + ".bak") == future, "future backup is protected");
            Assert(!new SaveStore(root).Save(new SaveData()), "future backup protected even before Load");
            File.WriteAllText(store.FilePath, valid); store.Load(); Assert(store.Save(new SaveData()), "valid reload restores write access");
            File.WriteAllText(store.FilePath, "<!DOCTYPE x [<!ENTITY test SYSTEM 'file:///etc/passwd'>]><SaveData>&test;</SaveData>");
            Assert(store.Load().Version == 2 && store.LastError.Contains("ilegivel"), "DTD rejected without external resolution");
            Assert(Directory.GetFiles(root, "*.tmp-*").Length == 0, "temporary writes cleaned");
            string blocked = Path.Combine(root, "file-instead-of-directory"); File.WriteAllText(blocked, "occupied");
            SaveStore failed = new SaveStore(blocked); Assert(!failed.Save(new SaveData()) && failed.LastError.Length > 0, "write errors are nonfatal and visible");

            PcmClip effect = AudioSynth.Effect("shot"), decoded; string error;
            byte[] wave = PcmWav.Encode(effect);
            Assert(PcmWav.TryDecode(wave, out decoded, out error) && decoded.Frames == effect.Frames, "PCM16 stereo WAV roundtrip");
            Assert(PcmWav.TryDecode(Mono8(), out decoded, out error) && decoded.Frames == 2205 && decoded.Samples[201] == decoded.Samples[200], "PCM8 mono 8kHz resamples to stereo 22050");
            byte[] broken = (byte[])wave.Clone(); broken[20] = 3;
            Assert(!PcmWav.TryDecode(broken, out decoded, out error), "non-PCM WAV rejected");
            Array.Resize(ref broken, 40); Assert(!PcmWav.TryDecode(broken, out decoded, out error), "truncated WAV rejected");
            broken = (byte[])wave.Clone(); broken[22] = 3; Assert(!PcmWav.TryDecode(broken, out decoded, out error), "unsupported channel count rejected");
            Assert(!PcmWav.TryLoad(Path.Combine(root, "missing.wav"), out decoded, out error), "missing WAV returns fallback error");
            string audioDir = Path.Combine(root, "Assets", "Audio"); Directory.CreateDirectory(audioDir);
            File.WriteAllBytes(Path.Combine(audioDir, "voice_cmon.wav"), wave);
            File.WriteAllBytes(Path.Combine(audioDir, "custom.wav"), PcmWav.Encode(AudioSynth.Effect("victory")));
            File.WriteAllText(Path.Combine(audioDir, "audio-map.xml"), "<AudioMap><Cue name='shot' file='custom.wav' gain='2'/><Cue name='voice_papito' file='voice_cmon.wav'/></AudioMap>");
            AudioLibrary library = new AudioLibrary(root);
            Assert(library.Clips["shot"].Frames == effect.Frames && library.Gains["shot"] == 1, "local audio files and XML cannot replace the original effects");
            Assert(!library.Clips.ContainsKey("cmon") && !library.Clips.ContainsKey("papito") && !library.Clips.ContainsKey("aah") && library.Warnings.Count == 0, "removed voice cues are absent from the runtime audio library");
            Assert(!PcmWav.TryLoad(Path.Combine(audioDir, "custom.wav"), out decoded, out error), "filesystem playback loading stays disabled even for a valid WAV");
            File.WriteAllText(Path.Combine(audioDir, "audio-map.xml"), "<!DOCTYPE x [<!ENTITY external SYSTEM 'file:///etc/passwd'>]><AudioMap>&external;</AudioMap>");
            Assert(new AudioLibrary(root).Warnings.Count == 0, "obsolete audio maps are not parsed or resolved");
            PcmClip constant = new PcmClip(new float[] { .2f, .1f, .2f, .1f, .2f, .1f, .2f, .1f });
            PcmMixer mixer = new PcmMixer(); mixer.Add(constant, 1, false); short[] one = Render(mixer, 1, false, 0, 1, 1);
            PcmMixer twoMixer = new PcmMixer(); twoMixer.Add(constant, 1, false); twoMixer.Add(constant, 1, false); short[] two = Render(twoMixer, 1, false, 0, 1, 1);
            Assert(two[0] > one[0] && two[0] > two[1], "simultaneous effects mix and preserve stereo");
            mixer = new PcmMixer(); for (int i = 0; i < 100; i++) mixer.Add(constant, 2, i % 3 == 0);
            Assert(mixer.ActiveVoices == PcmMixer.MaximumVoices && Peak(Render(mixer, 4, false, 0, 1, 1)) < 32767 && mixer.ActiveVoices == 0, "mixed channel cap limiter and finished playback cleanup");
            mixer = new PcmMixer(); mixer.Add(constant, 1, false); mixer.Add(constant, 1, true);
            short[] mutedEffects = Render(mixer, 1, false, 0, 0, 1); Assert(Peak(mutedEffects) == 0, "all effect channels obey the same effect mute even with a legacy flag");
            mixer = new PcmMixer(); mixer.Add(constant, 1, false); Assert(Peak(Render(mixer, 4, false, Single.NaN, Single.PositiveInfinity, -1)) == 0, "NaN infinity and negative mixer volumes safe");
            mixer = new PcmMixer(); mixer.Add(constant, Single.NaN, false); Assert(Peak(Render(mixer, 4, false, 0, 1, 1)) > 0, "NaN cue gain sanitized");
            mixer = new PcmMixer(); mixer.SetMusic(AudioSynth.Theme(0, false)); short[] music = Render(mixer, PcmClip.Rate, true, 1, 1, 1); Assert(Peak(music) > 100 && Peak(music) < 32767, "original theme produces unclipped music signal");
            short[] fade = Render(mixer, 1000, false, 1, 1, 1); Assert(fade[fade.Length - 1] == 0, "pause fades backing to silence");
            byte[] route = PcmWav.Encode(AudioSynth.Theme(3, false)), boss = PcmWav.Encode(AudioSynth.Theme(3, true)); Assert(route.Length != boss.Length, "boss and route use distinct tempo arrangements");
            for (int stage = 0; stage < 9; stage++) { PcmClip theme = AudioSynth.Theme(stage, false); Assert(theme.Duration > 5 && theme.Duration < 8, "bounded original theme stage " + stage); }
            using (AudioEngine engine = new AudioEngine(root))
            {
                engine.Play("unknown"); engine.Play("cmon"); engine.Play("voice_papito"); engine.SetScene(8, true); engine.Update(.02f, true);
                if (Environment.OSVersion.Platform != PlatformID.Win32NT) Assert(!engine.Available && engine.LastError.Contains("silencioso"), "non-Windows gracefully stays silent without native calls");
            }
            Console.WriteLine("V4 SERVICE TESTS: " + checks + " passed"); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { } }
    }
}
