using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Sandwright.Sim
{
    public sealed class SaveBlob
    {
        public int Version = SaveCodec.Version;
        public float Money;
        public float BagKg;
        public float Xp;
        public int Level = 1;
        public int Points;
        public int Round = 1;
        public int Tool;
        public int Motor;
        public int Nozzle;
        public int Buyer;
        public int Bag;
        public bool Twin;
        public bool Plaque;
        public bool North;
        public float BurstLeft;
        public float BurstCooldown;
        public float Elapsed;
        public float BestClear;
        public float PosX;
        public float PosZ;
        public float Yaw;
        public float Stamina = 100f;
        public string Milestones = "00000";
        public string Skills = "";
        public string Free = "";
        public string Finds = "";
        public float[] Heights;
    }

    public static class SaveCodec
    {
        public const int Version = 1;

        public static string Write(GameSession session)
        {
            var heights = new float[session.Sand.CellCount];
            session.Sand.CopyHeights(heights);
            var skills = new StringBuilder();
            var free = new StringBuilder();
            for (int i = 0; i < session.Skills.Defs.Length; i++)
            {
                string id = session.Skills.Defs[i].Id;
                if (!session.Skills.Owns(id)) continue;
                if (session.Skills.IsFree(id))
                {
                    if (free.Length > 0) free.Append(',');
                    free.Append(id);
                }
                else
                {
                    if (skills.Length > 0) skills.Append(',');
                    skills.Append(id);
                }
            }
            var finds = new StringBuilder();
            for (int i = 0; i < session.Finds.Items.Length; i++)
            {
                BuriedFind item = session.Finds.Items[i];
                if (i > 0) finds.Append(';');
                finds.Append(item.Def.Id);
                finds.Append(':');
                finds.Append(item.Found ? '1' : '0');
                finds.Append(':');
                finds.Append(item.Sold ? '1' : '0');
            }
            var miles = new StringBuilder();
            for (int i = 0; i < 5; i++) miles.Append(session.MilestoneFired(i) ? '1' : '0');

            var bytes = new byte[heights.Length * 4];
            for (int i = 0; i < heights.Length; i++)
            {
                byte[] part = BitConverter.GetBytes(heights[i]);
                Buffer.BlockCopy(part, 0, bytes, i * 4, 4);
            }

            var sb = new StringBuilder(heights.Length * 6);
            sb.Append("{\"version\":").Append(Version.ToString(CultureInfo.InvariantCulture));
            Num(sb, "money", session.Economy.Money);
            Num(sb, "bagKg", session.Economy.BagKg);
            Num(sb, "xp", session.Xp);
            Num(sb, "level", session.Level);
            Num(sb, "points", session.UnspentPoints);
            Num(sb, "round", session.Round);
            Num(sb, "tool", session.Economy.Tool);
            Num(sb, "motor", session.Economy.Motor);
            Num(sb, "nozzle", session.Economy.Nozzle);
            Num(sb, "buyer", session.Economy.Buyer);
            Num(sb, "bag", session.Economy.Bag);
            sb.Append(",\"twin\":").Append(session.Economy.TwinOwned ? "true" : "false");
            sb.Append(",\"plaque\":").Append(session.Plaque ? "true" : "false");
            sb.Append(",\"north\":").Append(session.NorthGate ? "true" : "false");
            Num(sb, "burst", session.BurstLeft);
            Num(sb, "burstCd", session.BurstCooldown);
            Num(sb, "elapsed", session.Elapsed);
            Num(sb, "best", session.BestClear);
            Num(sb, "posX", session.PosX);
            Num(sb, "posZ", session.PosZ);
            Num(sb, "yaw", session.Yaw);
            Num(sb, "stamina", session.Stamina.Current);
            Str(sb, "milestones", miles.ToString());
            Str(sb, "skills", skills.ToString());
            Str(sb, "free", free.ToString());
            Str(sb, "finds", finds.ToString());
            Str(sb, "heights", Convert.ToBase64String(bytes));
            sb.Append('}');
            return sb.ToString();
        }

        public static GameSession Parse(string json, int resolution, float worldSize)
        {
            if (string.IsNullOrEmpty(json) || json.IndexOf("\"version\"", StringComparison.Ordinal) < 0)
                throw new InvalidDataException("missing version");
            int version = (int)ReadFloat(json, "version", float.NaN);
            if (float.IsNaN(version) || version < 0 || version > Version)
                throw new InvalidDataException("bad version");
            float money = ReadFloat(json, "money", float.NaN);
            if (float.IsNaN(money)) throw new InvalidDataException("bad money");
            string heightsText = ReadString(json, "heights");
            if (string.IsNullOrEmpty(heightsText)) throw new InvalidDataException("missing heights");
            byte[] raw;
            try { raw = Convert.FromBase64String(heightsText); }
            catch (FormatException ex) { throw new InvalidDataException("bad heights", ex); }
            int cells = resolution * resolution;
            if (raw.Length != cells * 4) throw new InvalidDataException("height size");

            var session = new GameSession(resolution, worldSize);
            var heights = new float[cells];
            for (int i = 0; i < cells; i++)
                heights[i] = BitConverter.ToSingle(raw, i * 4);
            session.Sand.LoadHeights(heights);
            session.Economy.Money = money;
            session.Economy.BagKg = ReadFloat(json, "bagKg", 0f);
            session.Xp = ReadFloat(json, "xp", 0f);
            session.Level = (int)ReadFloat(json, "level", 1f);
            if (session.Level < 1) session.Level = 1;
            session.UnspentPoints = (int)ReadFloat(json, "points", 0f);
            session.Round = (int)ReadFloat(json, "round", 1f);
            if (session.Round < 1) session.Round = 1;
            session.Economy.Tool = Clamp((int)ReadFloat(json, "tool", 0f), 0, 5);
            session.Economy.Motor = Clamp((int)ReadFloat(json, "motor", 0f), 0, Economy.MotorKg.Length - 1);
            session.Economy.Nozzle = Clamp((int)ReadFloat(json, "nozzle", 0f), 0, Economy.NozzleRadius.Length - 1);
            session.Economy.Buyer = Clamp((int)ReadFloat(json, "buyer", 0f), 0, Economy.BuyerPerKg.Length - 1);
            session.Economy.Bag = Clamp((int)ReadFloat(json, "bag", 0f), 0, Economy.BagCap.Length - 1);
            session.Economy.TwinOwned = ReadBool(json, "twin", false);
            session.Plaque = ReadBool(json, "plaque", false);
            session.NorthGate = ReadBool(json, "north", false);
            session.BurstLeft = ReadFloat(json, "burst", 0f);
            session.BurstCooldown = ReadFloat(json, "burstCd", 0f);
            session.Elapsed = ReadFloat(json, "elapsed", 0f);
            session.BestClear = ReadFloat(json, "best", 0f);
            session.PosX = ReadFloat(json, "posX", GameSession.DepotX);
            session.PosZ = ReadFloat(json, "posZ", GameSession.DepotZ);
            session.Yaw = ReadFloat(json, "yaw", 0f);
            session.Stamina.Current = ReadFloat(json, "stamina", 100f);
            string miles = ReadString(json, "milestones");
            if (!string.IsNullOrEmpty(miles))
            {
                for (int i = 0; i < miles.Length && i < 5; i++)
                    session.SetMilestoneFired(i, miles[i] == '1');
            }
            ApplyList(session, ReadString(json, "skills"), false);
            ApplyList(session, ReadString(json, "free"), true);
            string finds = ReadString(json, "finds");
            if (!string.IsNullOrEmpty(finds))
            {
                string[] parts = finds.Split(';');
                for (int i = 0; i < parts.Length; i++)
                {
                    string[] bits = parts[i].Split(':');
                    if (bits.Length < 3) continue;
                    BuriedFind item = session.Finds.ById(bits[0]);
                    if (item == null) continue;
                    item.Found = bits[1] == "1";
                    item.Sold = bits[2] == "1";
                }
            }
            return session;
        }

        public static GameSession Load(string primary, string backup, int resolution, float worldSize, out bool usedBackup)
        {
            usedBackup = false;
            try
            {
                return Parse(primary, resolution, worldSize);
            }
            catch (InvalidDataException)
            {
                if (backup == null) throw;
                usedBackup = true;
                return Parse(backup, resolution, worldSize);
            }
        }

        static void ApplyList(GameSession session, string csv, bool free)
        {
            if (string.IsNullOrEmpty(csv)) return;
            string[] ids = csv.Split(',');
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i].Length == 0) continue;
                if (free) session.Skills.GrantFree(ids[i], ref session.UnspentPoints);
                else session.Skills.RestoreOwned(ids[i], false);
            }
        }

        static int Clamp(int v, int a, int b)
        {
            if (v < a) return a;
            if (v > b) return b;
            return v;
        }

        static void Num(StringBuilder sb, string key, float value)
        {
            sb.Append(",\"").Append(key).Append("\":");
            sb.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        static void Str(StringBuilder sb, string key, string value)
        {
            sb.Append(",\"").Append(key).Append("\":\"");
            sb.Append(value ?? "");
            sb.Append('"');
        }

        public static float ReadFloat(string json, string key, float fallback)
        {
            int i = Key(json, key);
            if (i < 0) return fallback;
            int end = i;
            while (end < json.Length && json[end] != ',' && json[end] != '}') end++;
            string token = json.Substring(i, end - i).Trim();
            float value;
            if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException("bad number " + key);
            return value;
        }

        public static bool ReadBool(string json, string key, bool fallback)
        {
            int i = Key(json, key);
            if (i < 0) return fallback;
            if (json.IndexOf("true", i, StringComparison.Ordinal) == i) return true;
            if (json.IndexOf("false", i, StringComparison.Ordinal) == i) return false;
            throw new InvalidDataException("bad bool " + key);
        }

        public static string ReadString(string json, string key)
        {
            int i = Key(json, key);
            if (i < 0 || i >= json.Length || json[i] != '"') return null;
            int end = json.IndexOf('"', i + 1);
            if (end < 0) throw new InvalidDataException("bad string " + key);
            return json.Substring(i + 1, end - i - 1);
        }

        static int Key(string json, string key)
        {
            string token = "\"" + key + "\"";
            int at = json.IndexOf(token, StringComparison.Ordinal);
            if (at < 0) return -1;
            int colon = json.IndexOf(':', at + token.Length);
            if (colon < 0) return -1;
            int i = colon + 1;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\n')) i++;
            return i;
        }
    }

    public static class SaveFiles
    {
        public static void Write(string path, string json)
        {
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            File.WriteAllText(tmp, json);
            if (File.Exists(path)) File.Copy(path, bak, true);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static GameSession Read(string path, int resolution, float worldSize)
        {
            string primary = File.Exists(path) ? File.ReadAllText(path) : "";
            string bak = path + ".bak";
            string backup = File.Exists(bak) ? File.ReadAllText(bak) : null;
            string backupCopy = backup;
            bool used;
            GameSession session = SaveCodec.Load(primary, backup, resolution, worldSize, out used);
            if (backupCopy != null && File.Exists(bak) && File.ReadAllText(bak) != backupCopy)
                throw new InvalidDataException("backup was overwritten");
            return session;
        }
    }
}
