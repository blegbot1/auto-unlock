using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using SAM.API;
using SAM.API.Types;
using SAM.API.Wrappers;

namespace AutoUnlock
{
    internal static class Program
    {
        private static readonly Regex GameNodeRegex =
            new Regex(@"<game\b[^>]*>\s*(\d+)\s*</game>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex AppIdJsonRegex =
            new Regex(@"""appid""\s*:\s*(\d+)", RegexOptions.Compiled);

        private class TimeoutWebClient : WebClient
        {
            private readonly int _timeoutMs;

            public TimeoutWebClient(int timeoutMs)
            {
                this._timeoutMs = timeoutMs;
            }

            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                if (request != null)
                {
                    request.Timeout = this._timeoutMs;
                }
                return request;
            }
        }

        private class AchievementDef
        {
            public string Id;
            public string Name;
            public int Permission;
        }

        private enum KeyValueType : byte
        {
            None = 0,
            String = 1,
            Int32 = 2,
            Float32 = 3,
            Pointer = 4,
            WideString = 5,
            Color = 6,
            UInt64 = 7,
            End = 8,
        }

        private class KeyValue
        {
            private static readonly KeyValue Invalid = new KeyValue();

            public string Name = "<root>";
            public KeyValueType Type;
            public bool Valid;
            public object Value;
            public List<KeyValue> Children;

            public KeyValue this[string key]
            {
                get
                {
                    if (this.Children == null)
                    {
                        return KeyValue.Invalid;
                    }

                    foreach (KeyValue child in this.Children)
                    {
                        if (string.Compare(child.Name, key, StringComparison.InvariantCultureIgnoreCase) == 0)
                        {
                            return child;
                        }
                    }

                    return KeyValue.Invalid;
                }
            }

            public string AsString(string defaultValue)
            {
                if (this.Valid == false || this.Value == null)
                {
                    return defaultValue;
                }
                return this.Value.ToString();
            }

            public int AsInteger(int defaultValue)
            {
                if (this.Valid == false)
                {
                    return defaultValue;
                }

                switch (this.Type)
                {
                    case KeyValueType.String:
                    case KeyValueType.WideString:
                    {
                        int parsed;
                        if (int.TryParse((string)this.Value, out parsed) == false)
                        {
                            return defaultValue;
                        }
                        return parsed;
                    }

                    case KeyValueType.Int32:
                    {
                        return (int)this.Value;
                    }

                    case KeyValueType.Float32:
                    {
                        return (int)((float)this.Value);
                    }

                    case KeyValueType.UInt64:
                    {
                        return (int)(((ulong)this.Value) & 0xFFFFFFFF);
                    }
                }

                return defaultValue;
            }

            public bool AsBoolean(bool defaultValue)
            {
                if (this.Valid == false)
                {
                    return defaultValue;
                }

                switch (this.Type)
                {
                    case KeyValueType.String:
                    case KeyValueType.WideString:
                    {
                        int parsed;
                        if (int.TryParse((string)this.Value, out parsed) == false)
                        {
                            return defaultValue;
                        }
                        return parsed != 0;
                    }

                    case KeyValueType.Int32:
                    {
                        return ((int)this.Value) != 0;
                    }

                    case KeyValueType.Float32:
                    {
                        return ((int)((float)this.Value)) != 0;
                    }

                    case KeyValueType.UInt64:
                    {
                        return ((ulong)this.Value) != 0;
                    }
                }

                return defaultValue;
            }

            public static KeyValue LoadAsBinary(string path)
            {
                if (File.Exists(path) == false)
                {
                    return null;
                }

                try
                {
                    using (FileStream input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        KeyValue kv = new KeyValue();
                        if (kv.ReadAsBinary(input) == false)
                        {
                            return null;
                        }
                        return kv;
                    }
                }
                catch
                {
                    return null;
                }
            }

            private static string ReadString(Stream input)
            {
                var buffer = new List<byte>();
                int b;
                while ((b = input.ReadByte()) > 0)
                {
                    buffer.Add((byte)b);
                }
                if (buffer.Count == 0)
                {
                    return string.Empty;
                }
                return Encoding.UTF8.GetString(buffer.ToArray());
            }

            private static int ReadS32(Stream input)
            {
                byte[] data = new byte[4];
                input.Read(data, 0, 4);
                return BitConverter.ToInt32(data, 0);
            }

            private static uint ReadU32(Stream input)
            {
                byte[] data = new byte[4];
                input.Read(data, 0, 4);
                return BitConverter.ToUInt32(data, 0);
            }

            private static ulong ReadU64(Stream input)
            {
                byte[] data = new byte[8];
                input.Read(data, 0, 8);
                return BitConverter.ToUInt64(data, 0);
            }

            private static float ReadF32(Stream input)
            {
                byte[] data = new byte[4];
                input.Read(data, 0, 4);
                return BitConverter.ToSingle(data, 0);
            }

            public bool ReadAsBinary(Stream input)
            {
                this.Children = new List<KeyValue>();
                try
                {
                    while (true)
                    {
                        KeyValueType type = (KeyValueType)input.ReadByte();
                        if (type == KeyValueType.End)
                        {
                            break;
                        }

                        KeyValue current = new KeyValue
                        {
                            Type = type,
                            Name = ReadString(input),
                        };

                        switch (type)
                        {
                            case KeyValueType.None:
                            {
                                current.ReadAsBinary(input);
                                break;
                            }

                            case KeyValueType.String:
                            {
                                current.Valid = true;
                                current.Value = ReadString(input);
                                break;
                            }

                            case KeyValueType.WideString:
                            {
                                throw new FormatException("wstring is unsupported");
                            }

                            case KeyValueType.Int32:
                            {
                                current.Valid = true;
                                current.Value = ReadS32(input);
                                break;
                            }

                            case KeyValueType.UInt64:
                            {
                                current.Valid = true;
                                current.Value = ReadU64(input);
                                break;
                            }

                            case KeyValueType.Float32:
                            {
                                current.Valid = true;
                                current.Value = ReadF32(input);
                                break;
                            }

                            case KeyValueType.Color:
                            case KeyValueType.Pointer:
                            {
                                current.Valid = true;
                                current.Value = ReadU32(input);
                                break;
                            }

                            default:
                            {
                                throw new FormatException();
                            }
                        }

                        if (input.Position >= input.Length)
                        {
                            throw new FormatException();
                        }

                        this.Children.Add(current);
                    }

                    this.Valid = true;
                    return input.Position == input.Length;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch
            {
            }

            bool doUnlock = args.Any(a => a.Equals("unlock", StringComparison.OrdinalIgnoreCase));
            bool doList = args.Any(a => a.Equals("list", StringComparison.OrdinalIgnoreCase));
            bool doOwned = args.Any(a => a.Equals("owned", StringComparison.OrdinalIgnoreCase));
            if (doUnlock == false && doList == false && doOwned == false)
            {
                doList = true;
            }

            long onlyApp = 0;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i].Equals("--appid", StringComparison.OrdinalIgnoreCase))
                {
                    long.TryParse(args[i + 1], out onlyApp);
                }
            }

            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch
            {
            }

            if (doOwned)
            {
                return RunOwnedList();
            }

            if (onlyApp == 0)
            {
                if (doUnlock)
                {
                    Console.WriteLine("=== UNLOCK ALL ACHIEVEMENTS ===");
                }
                else
                {
                    Console.WriteLine("=== GAME LIST (dry run, no changes) ===");
                }
            }

            List<uint> candidates = onlyApp > 0
                ? new List<uint> { (uint)onlyApp }
                : GetCandidateAppIds();

            if (candidates.Count == 0)
            {
                Console.WriteLine("Could not obtain the list of known games.");
                return 1;
            }

            if (onlyApp == 0)
            {
                Console.WriteLine("Known games to check: " + candidates.Count);
            }

            List<uint> owned;
            if (onlyApp > 0)
            {
                owned = new List<uint>(candidates);
            }
            else
            {
                owned = new List<uint>();
                try
                {
                    using (var client = new Client())
                    {
                        client.Initialize(480);
                        foreach (uint appId in candidates)
                        {
                            if (client.SteamApps008.IsSubscribedApp(appId))
                            {
                                owned.Add(appId);
                            }
                        }
                    }
                    Console.WriteLine("Owned games: " + owned.Count);
                }
                catch (Exception e)
                {
                    Console.WriteLine("Failed to connect to Steam. Is Steam running and are you logged in?");
                    Console.WriteLine("  " + e.Message);
                    return 1;
                }
            }

            if (onlyApp > 0)
            {
                ProcessGame((uint)onlyApp, doUnlock, 1, 1);
            }
            else
            {
                // Steam caches the app context per process, so each game must be
                // handled in its own process, exactly like SAM.Picker/SAM.Game.
                string selfPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                int index = 0;
                foreach (uint appId in owned)
                {
                    index++;
                    string mode = doUnlock ? "unlock" : "list";
                    string arguments = mode + " --appid " + appId.ToString();

                    Console.WriteLine("[" + index + "/" + owned.Count + "] " + appId + " ...");
                    bool ok = RunChild(selfPath, arguments);
                    if (ok == false)
                    {
                        // Steam client may be momentarily busy; give it a rest and retry once.
                        Console.WriteLine("    retrying once after a pause ...");
                        Thread.Sleep(5000);
                        RunChild(selfPath, arguments);
                    }

                    // Slow, staggered launches keep the Steam client from wedging.
                    Thread.Sleep(1500);
                }
            }

            Console.WriteLine();
            Console.WriteLine("Done.");
            return 0;
        }

        private static int RunOwnedList()
        {
            try
            {
                List<uint> candidates = GetCandidateAppIds();
                if (candidates.Count == 0)
                {
                    Console.Error.WriteLine("Could not obtain the list of known games.");
                    return 1;
                }

                using (var client = new Client())
                {
                    client.Initialize(480);
                    int owned = 0;
                    foreach (uint appId in candidates)
                    {
                        if (client.SteamApps008.IsSubscribedApp(appId))
                        {
                            owned++;
                            Console.WriteLine(appId.ToString());
                        }
                    }
                    Console.WriteLine("Owned games: " + owned);
                }
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("Failed to connect to Steam. Is Steam running? " + e.Message);
                return 1;
            }
        }

        private static bool RunChild(string selfPath, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = selfPath,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (var process = Process.Start(psi))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    string[] lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string line in lines)
                    {
                        Console.WriteLine("    " + line);
                    }
                    if (process.ExitCode != 0)
                    {
                        Console.WriteLine("    exit code: " + process.ExitCode);
                        if (string.IsNullOrEmpty(stderr) == false)
                        {
                            Console.WriteLine("    stderr: " + stderr.Trim());
                        }
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine("    ERROR: " + e.Message);
                return false;
            }
        }

        private static List<uint> GetCandidateAppIds()
        {
            var ids = new HashSet<uint>();

            try
            {
                using (var wc = new TimeoutWebClient(20000))
                {
                    byte[] data = wc.DownloadData("https://gib.me/sam/games.xml");
                    string xml = Encoding.UTF8.GetString(data);
                    foreach (Match m in GameNodeRegex.Matches(xml))
                    {
                        uint id;
                        if (uint.TryParse(m.Groups[1].Value, out id))
                        {
                            ids.Add(id);
                        }
                    }
                }
                Console.WriteLine("Game list loaded from gib.me/sam/games.xml: " + ids.Count + " apps");
            }
            catch
            {
                ids.Clear();
            }

            if (ids.Count == 0)
            {
                try
                {
                    using (var wc = new TimeoutWebClient(120000))
                    {
                        byte[] data = wc.DownloadData("https://api.steampowered.com/ISteamApps/GetAppList/v0001/");
                        string json = Encoding.UTF8.GetString(data);
                        foreach (Match m in AppIdJsonRegex.Matches(json))
                        {
                            uint id;
                            if (uint.TryParse(m.Groups[1].Value, out id))
                            {
                                ids.Add(id);
                            }
                        }
                    }
                    Console.WriteLine("Game list loaded from Steam GetAppList: " + ids.Count + " apps");
                }
                catch
                {
                    ids.Clear();
                }
            }

            return ids.ToList();
        }

        private static void ProcessGame(uint appId, bool doUnlock, int index, int total)
        {
            string name = null;
            try
            {
                using (var client = new Client())
                {
                    client.Initialize(appId);
                    name = client.SteamApps001.GetAppData(appId, "name");

                    ulong steamId = client.SteamUser.GetSteamId();
                    CallHandle handle = client.SteamUserStats.RequestUserStats(steamId);
                    if (handle == CallHandle.Invalid)
                    {
                        Log(index, total, appId, name, "RequestUserStats failed");
                        return;
                    }

                    SteamUserStats013 stats = client.SteamUserStats;
                    KeyValue schema = WaitForSchema(client, appId, 40000);
                    if (schema == null)
                    {
                        Log(index, total, appId, name, "no schema (no achievements or download failed)");
                        return;
                    }

                    List<AchievementDef> defs = ParseAchievements(schema, appId);
                    if (defs.Count == 0)
                    {
                        Log(index, total, appId, name, "0 achievements");
                        return;
                    }

                    WaitForStatsReady(client, stats, defs, 25000);

                    if (doUnlock == false)
                    {
                        int unlocked = CountUnlocked(stats, defs);
                        Log(index, total, appId, name, unlocked + "/" + defs.Count + " unlocked");
                        return;
                    }

                    int newlyUnlocked = 0;
                    int alreadyUnlocked = 0;
                    int protectedCount = 0;
                    var failed = new List<string>();
                    var protectedNames = new List<string>();
                    foreach (AchievementDef def in defs)
                    {
                        bool achieved;
                        uint unlockTime;
                        if (stats.GetAchievementAndUnlockTime(def.Id, out achieved, out unlockTime))
                        {
                            if (achieved)
                            {
                                alreadyUnlocked++;
                                continue;
                            }
                        }

                        if ((def.Permission & 3) != 0)
                        {
                            protectedCount++;
                            protectedNames.Add(def.Id);
                            continue;
                        }

                        if (stats.SetAchievement(def.Id, true))
                        {
                            newlyUnlocked++;
                        }
                        else
                        {
                            failed.Add(def.Id);
                        }
                    }

                    if (newlyUnlocked > 0)
                    {
                        if (stats.StoreStats() == false)
                        {
                            Log(index, total, appId, name,
                                "StoreStats FAILED after unlocking " + newlyUnlocked);
                            return;
                        }
                    }

                    string message = "unlocked " + newlyUnlocked + ", already " + alreadyUnlocked +
                        ", protected " + protectedCount + ", failed " + failed.Count +
                        ", total " + defs.Count;
                    if (protectedNames.Count > 0)
                    {
                        message += Environment.NewLine + "        protected: " + string.Join(", ", protectedNames.ToArray());
                    }
                    if (failed.Count > 0)
                    {
                        message += Environment.NewLine + "        failed: " + string.Join(", ", failed.ToArray());
                    }
                    Log(index, total, appId, name, message);
                }
            }
            catch (Exception e)
            {
                Log(index, total, appId, name ?? "?", "ERROR: " + e.Message);
            }
        }

        private static KeyValue WaitForSchema(Client client, uint appId, int timeoutMs)
        {
            string fileName = "UserGameStatsSchema_" + appId.ToString() + ".bin";
            string path = null;
            try
            {
                string installPath = Steam.GetInstallPath();
                if (string.IsNullOrEmpty(installPath) == false)
                {
                    path = Path.Combine(installPath, "appcache", "stats", fileName);
                }
            }
            catch
            {
                return null;
            }

            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalMilliseconds < timeoutMs)
            {
                try
                {
                    client.RunCallbacks(false);
                }
                catch
                {
                }

                if (path != null && File.Exists(path))
                {
                    KeyValue kv = KeyValue.LoadAsBinary(path);
                    if (kv != null && kv.Children != null && kv.Children.Count > 0)
                    {
                        return kv;
                    }
                }

                Thread.Sleep(500);
            }
            return null;
        }

        private static void WaitForStatsReady(Client client, SteamUserStats013 stats,
            List<AchievementDef> defs, int timeoutMs)
        {
            string probe = defs[0].Id;
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalMilliseconds < timeoutMs)
            {
                try
                {
                    client.RunCallbacks(false);
                }
                catch
                {
                }

                bool achieved;
                uint unlockTime;
                if (stats.GetAchievementAndUnlockTime(probe, out achieved, out unlockTime))
                {
                    return;
                }

                Thread.Sleep(300);
            }
        }

        private static List<AchievementDef> ParseAchievements(KeyValue schema, uint appId)
        {
            var defs = new List<AchievementDef>();
            string appIdString = appId.ToString();

            KeyValue app = schema[appIdString];
            if (app.Valid == false || app.Children == null)
            {
                return defs;
            }

            KeyValue stats = app["stats"];
            if (stats.Valid == false || stats.Children == null)
            {
                return defs;
            }

            foreach (KeyValue stat in stats.Children)
            {
                UserStatType type = UserStatType.Invalid;

                KeyValue typeNode = stat["type"];
                if (typeNode.Valid == true && typeNode.Type == KeyValueType.String)
                {
                    string rawType = typeNode.AsString("");
                    if (rawType.Length > 0 &&
                        Enum.TryParse(rawType, true, out type) == false)
                    {
                        type = UserStatType.Invalid;
                    }
                }
                else
                {
                    KeyValue typeIntNode = stat["type_int"];
                    int rawType = typeIntNode.Valid
                        ? typeIntNode.AsInteger(0)
                        : typeNode.AsInteger(0);
                    type = (UserStatType)rawType;
                }

                if (type != UserStatType.Achievements && type != UserStatType.GroupAchievements)
                {
                    continue;
                }

                if (stat.Children == null)
                {
                    continue;
                }

                foreach (KeyValue bits in stat.Children)
                {
                    if (string.Compare(bits.Name, "bits", StringComparison.InvariantCultureIgnoreCase) != 0)
                    {
                        continue;
                    }
                    if (bits.Valid == false || bits.Children == null)
                    {
                        continue;
                    }

                    foreach (KeyValue bit in bits.Children)
                    {
                        string id = bit["name"].AsString("");
                        if (string.IsNullOrEmpty(id))
                        {
                            continue;
                        }

                        string displayName = bit["display"]["name"].AsString("");
                        if (string.IsNullOrEmpty(displayName) || displayName.StartsWith("#"))
                        {
                            displayName = id;
                        }

                        defs.Add(new AchievementDef
                        {
                            Id = id,
                            Name = displayName,
                            Permission = bit["permission"].AsInteger(0),
                        });
                    }
                }
            }

            return defs;
        }

        private static int CountUnlocked(SteamUserStats013 stats, List<AchievementDef> defs)
        {
            int count = 0;
            foreach (AchievementDef def in defs)
            {
                bool achieved;
                uint unlockTime;
                if (stats.GetAchievementAndUnlockTime(def.Id, out achieved, out unlockTime) && achieved)
                {
                    count++;
                }
            }
            return count;
        }

        private static void Log(int index, int total, uint appId, string name, string message)
        {
            string display = string.IsNullOrEmpty(name) ? appId.ToString() : name;
            Console.WriteLine("[" + index + "/" + total + "] " + appId + " " + display + " : " + message);
        }
    }
}
