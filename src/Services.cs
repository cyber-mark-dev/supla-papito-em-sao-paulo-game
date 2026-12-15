using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace SuplaSP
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
