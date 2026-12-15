using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SuplaSP;

public static class ServiceTests
{
    private static int checks;
    private static void Assert(bool condition, string name)
    {
        checks++;
        if (!condition) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
    }
    public static int Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "SuplaSP-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            SaveStore store = new SaveStore(root);
            SaveData first = store.Load();
            Assert(first.Unlocked == 1 && first.Sound && first.Music, "first run defaults");
            Assert(!Directory.Exists(root), "load does not create files");
            first.Unlocked = 3; first.BestScores[1] = 2400; first.BestStars[1] = 3;
            first.Secrets[1] = true; first.Completed[1] = true; first.Achievements.Add("Papito");
            first.BestScore = 8000; first.TotalFans = 800;
            Assert(store.Save(first), "save first checkpoint");
            SaveData loaded = store.Load();
            Assert(loaded.Unlocked == 3 && loaded.BestStars[1] == 3 && loaded.Stars[1] == 3, "roundtrip campaign and stars");
            Assert(loaded.Secrets[1] && loaded.Completed[1] && loaded.Achievements.Contains("Papito") && loaded.TotalFans == 800, "roundtrip details");
            loaded.Unlocked = 4;
            Assert(store.Save(loaded) && File.Exists(store.FilePath + ".bak"), "atomic replace creates previous checkpoint");
            File.WriteAllText(store.FilePath, "<broken>");
            SaveData recovered = store.Load();
            Assert(recovered.Unlocked == 3 && store.LastError.Contains("Backup recuperado"), "corrupt primary recovers backup");
            Assert(Directory.GetFiles(root, "*.corrupt-*").Length == 1, "corrupt bytes quarantined");
            Assert(store.Save(recovered), "save recovered checkpoint");
            recovered.BestScores = new int[] { -1 }; recovered.Difficulty = 90; recovered.Unlocked = 99;
            recovered.BestStars = new int[] { 99 }; recovered.Stars = null;
            recovered.Achievements.Add("Papito"); recovered.Achievements.Add(null);
            Assert(store.Save(recovered), "invalid values safely normalized");
            loaded = store.Load();
            Assert(loaded.BestScores.Length == 5 && loaded.BestScores[0] == 0 && loaded.Difficulty == 2 && loaded.Unlocked == 5 && loaded.BestStars[0] == 3, "ranges and array lengths validated");
            Assert(loaded.Achievements.Count == 1, "achievement duplicate and null removed");
            string valid = File.ReadAllText(store.FilePath);
            string future = valid.Replace("<Version>1</Version>", "<Version>99</Version>");
            File.WriteAllText(store.FilePath, future);
            store.Load();
            Assert(!store.Save(new SaveData()) && File.ReadAllText(store.FilePath) == future, "newer save protected from overwrite");
            File.WriteAllText(store.FilePath, valid);
            loaded = store.Load();
            Assert(store.Save(loaded), "future protection resets after valid reload");
            string blocked = Path.Combine(root, "not-a-directory"); File.WriteAllText(blocked, "occupied");
            SaveStore impossible = new SaveStore(blocked);
            Assert(!impossible.Save(new SaveData()) && impossible.LastError.Length > 0, "write failure is visible and nonfatal");
            Assert(Directory.GetFiles(root, "*.tmp-*").Length == 0, "temporary files cleaned");
            File.Delete(store.FilePath);
            Assert(store.Load().Unlocked >= 1 && store.LastError.Contains("Backup recuperado"), "missing primary recovers backup");
            File.WriteAllText(store.FilePath, "<!DOCTYPE x [<!ENTITY test SYSTEM 'file:///etc/passwd'>]><SaveData>&test;</SaveData>");
            Assert(store.Load().Unlocked >= 1 && store.LastError.Contains("ilegivel"), "DTD refused with recoverable failure");
            // Inspect generated PCM without requiring an audio device or instantiating SoundPlayer.
            MethodInfo riff = typeof(AudioEngine).GetMethod("MakeRiff", BindingFlags.NonPublic | BindingFlags.Static);
            byte[] wave = (byte[])riff.Invoke(null, null);
            Assert(System.Text.Encoding.ASCII.GetString(wave, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(wave, 8, 4) == "WAVE", "original audio RIFF signature");
            Assert(BitConverter.ToInt32(wave, 4) == wave.Length - 8 && BitConverter.ToInt32(wave, 40) == wave.Length - 44, "audio RIFF chunk sizes");
            Assert(BitConverter.ToInt32(wave, 24) == 22050 && BitConverter.ToInt16(wave, 22) == 1 && BitConverter.ToInt16(wave, 34) == 16, "audio mono PCM16 at 22050 Hz");
            int peak = 0;
            for (int i = 44; i < wave.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wave, i)));
            Assert(peak > 100 && peak < 32767, "original riff has signal without clipping");
            Console.WriteLine("SERVICE TESTS: " + checks + " passed");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { } }
    }
}
