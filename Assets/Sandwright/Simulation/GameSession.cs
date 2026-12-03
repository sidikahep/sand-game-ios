using System;
using System.Globalization;
using System.Text;

namespace Sandwright.Sim
{
    public sealed class GameSession
    {
        public const float XpPerKg = 0.1f;
        public const float XpPerLevel = 100f;
        public const float DepotX = 6f;
        public const float DepotZ = 6f;
        public const float ShopX = 11f;
        public const float ShopZ = 6f;
        public const float InteractReach = 2.6f;

        public readonly SandField Sand;
        public readonly Economy Economy;
        public readonly SkillGraph Skills;
        public readonly FindField Finds;
        public readonly Stamina Stamina;

        public int Level = 1;
        public float Xp;
        public int UnspentPoints;
        public int Round = 1;
        public bool Plaque;
        public bool NorthGate;
        public float MilestoneMoney;
        public float BurstLeft;
        public float BurstCooldown;
        public float Elapsed;
        public float BestClear;
        public float PosX;
        public float PosZ;
        public float Yaw;
        public bool Paused;

        readonly bool[] _fired = new bool[5];
        static readonly float[] Thresholds = { 0.05f, 0.25f, 0.5f, 0.75f, 1f };
        static readonly float[] Cash = { 50f, 100f, 250f, 0f, 500f };

        public GameSession(int resolution, float worldSize)
        {
            Sand = new SandField(resolution, worldSize);
            Economy = new Economy();
            Skills = new SkillGraph();
            Finds = new FindField(Sand, DepotX, DepotZ, 1);
            Stamina = new Stamina();
            PosX = DepotX;
            PosZ = DepotZ + 3f;
        }

        public SkillMods Mods { get { return Skills.Evaluate(); } }

        public float BurstSuction { get { return BurstLeft > 0f ? 3f : 1f; } }
        public float BurstNozzle { get { return BurstLeft > 0f ? 1.5f : 1f; } }

        public string BagReadout
        {
            get { return Economy.BagKg.ToString("0.00", CultureInfo.InvariantCulture) + " kg"; }
        }

        public string MoneyReadout
        {
            get { return "$" + Economy.Money.ToString("0.00", CultureInfo.InvariantCulture); }
        }

        public float ShownKgPerSec
        {
            get
            {
                SkillMods m = Mods;
                return Economy.TopSpeed(m.Suction, m.NozzleAdd, BurstSuction, BurstNozzle);
            }
        }

        public float NextMotorKgPerSec
        {
            get
            {
                if (Economy.Motor >= Economy.MotorKg.Length - 1) return ShownKgPerSec;
                int saved = Economy.Motor;
                Economy.Motor++;
                float value = ShownKgPerSec;
                Economy.Motor = saved;
                return value;
            }
        }

        public float RateAt(float x, float z)
        {
            SkillMods m = Mods;
            float suction = m.Suction;
            float radius = Economy.NozzleRadius[Economy.Nozzle] + m.NozzleAdd;
            if (Sand.Depth01(x, z, radius) > 0.5f) suction += m.DeepAdd;
            return Economy.TopSpeed(suction, m.NozzleAdd, BurstSuction, BurstNozzle);
        }

        public void Tick(float dt, bool sprintHeld, float moveX, float moveZ)
        {
            if (Paused) return;
            if (dt < 0f) dt = 0f;
            Elapsed += dt;
            TickBurst(dt);
            SkillMods m = Mods;
            bool moving = moveX * moveX + moveZ * moveZ > 0.0001f;
            Stamina.Tick(sprintHeld, moving, dt, m.Stamina, m.Recovery);
            float speed = 3.2f * m.Walk;
            if (sprintHeld && moving && Stamina.CanSprint) speed *= 1.65f;
            if (moving)
            {
                float mag = (float)Math.Sqrt(moveX * moveX + moveZ * moveZ);
                PosX += moveX / mag * speed * dt;
                PosZ += moveZ / mag * speed * dt;
            }
            if (PosX < 0.4f) PosX = 0.4f;
            if (PosZ < 0.4f) PosZ = 0.4f;
            if (PosX > Sand.WorldSize - 0.4f) PosX = Sand.WorldSize - 0.4f;
            if (PosZ > Sand.WorldSize - 0.4f) PosZ = Sand.WorldSize - 0.4f;
        }

        public DigResult DigWorld(float x, float z, float dt)
        {
            SkillMods m = Mods;
            float radius = (Economy.NozzleRadius[Economy.Nozzle] + m.NozzleAdd) * BurstNozzle;
            if (radius < 0.2f) radius = 0.2f;
            float suction = m.Suction;
            if (Sand.Depth01(x, z, radius) > 0.5f) suction += m.DeepAdd;
            float rate = Economy.TopSpeed(suction, m.NozzleAdd, BurstSuction, BurstNozzle);
            float room = Economy.Capacity(m.Bag) - Economy.BagKg;
            DigResult dig = Sand.Dig(x, z, radius, rate, dt, room);
            float accepted = Economy.AddSand(dig.Kg, Economy.Capacity(m.Bag));
            dig.Kg = accepted;
            Xp += accepted * XpPerKg * ReplayCurve.Multiplier(Round);
            while (Xp + 0.0001f >= Level * XpPerLevel)
            {
                Level++;
                UnspentPoints++;
            }
            EvaluateMilestones();
            Finds.TryCollect(Sand, PosX, PosZ, 1.8f);
            Sand.Slump(96);
            return dig;
        }

        public bool NearDepot()
        {
            float dx = PosX - DepotX;
            float dz = PosZ - DepotZ;
            return dx * dx + dz * dz <= InteractReach * InteractReach;
        }

        public bool NearShop()
        {
            float dx = PosX - ShopX;
            float dz = PosZ - ShopZ;
            return dx * dx + dz * dz <= InteractReach * InteractReach;
        }

        public float SellAtDepot()
        {
            if (!NearDepot()) return 0f;
            SkillMods m = Mods;
            float sand = Economy.SellSand(m.Price, m.Full, Economy.Capacity(m.Bag));
            float finds = Finds.SellFound(Economy, m.Find);
            return sand + finds;
        }

        public BuyCode BuyTool(ToolId id)
        {
            return Economy.BuyTool(id, Sand.Progress);
        }

        public BuyCode BuyUpgrade(UpgradeLine line)
        {
            return Economy.BuyUpgrade(line);
        }

        public bool TryBuySkill(string id)
        {
            return Skills.TryBuy(id, ref UnspentPoints);
        }

        public bool TryRespec()
        {
            return Skills.TryRespec(ref UnspentPoints, Economy.BagKg <= 0.0001f);
        }

        public bool TryBurst()
        {
            if (!Mods.Burst) return false;
            if (BurstLeft > 0f || BurstCooldown > 0f) return false;
            BurstLeft = 12f;
            return true;
        }

        public void TickBurst(float dt)
        {
            if (BurstLeft > 0f)
            {
                BurstLeft -= dt;
                if (BurstLeft <= 0f)
                {
                    BurstLeft = 0f;
                    BurstCooldown = 75f;
                }
            }
            else if (BurstCooldown > 0f)
            {
                BurstCooldown -= dt;
                if (BurstCooldown < 0f) BurstCooldown = 0f;
            }
        }

        public int EvaluateMilestones()
        {
            float p = Sand.Progress;
            int n = 0;
            for (int i = 0; i < Thresholds.Length; i++)
            {
                if (_fired[i] || p + 0.0000001f < Thresholds[i]) continue;
                _fired[i] = true;
                n++;
                Economy.Money += Cash[i];
                MilestoneMoney += Cash[i];
                if (i == 1) Skills.GrantFree("ear", ref UnspentPoints);
                if (i == 2) NorthGate = true;
                if (i == 4)
                {
                    UnspentPoints++;
                    Plaque = true;
                    if (BestClear <= 0f || Elapsed < BestClear) BestClear = Elapsed;
                }
            }
            return n;
        }

        public bool MilestoneFired(int index) { return _fired[index]; }

        public void SetMilestoneFired(int index, bool value) { _fired[index] = value; }

        public bool CallSandstorm()
        {
            if (Sand.RemovedKg < SandField.RemovableKg - 0.5f) return false;
            Sand.Refill();
            Round++;
            return true;
        }

        public string JournalText()
        {
            var sb = new StringBuilder();
            sb.Append("Lot  ");
            sb.Append((Sand.Progress * 100f).ToString("0", CultureInfo.InvariantCulture));
            sb.Append("%   ");
            sb.Append(MoneyReadout);
            sb.Append("   ");
            sb.Append(BagReadout);
            sb.Append("\nSpeed ");
            sb.Append(ShownKgPerSec.ToString("0.00", CultureInfo.InvariantCulture));
            sb.Append(" kg/s   next motor +");
            sb.Append((NextMotorKgPerSec - ShownKgPerSec).ToString("0.00", CultureInfo.InvariantCulture));
            sb.Append("\nRound ");
            sb.Append(Round.ToString(CultureInfo.InvariantCulture));
            sb.Append("   XP x");
            sb.Append(ReplayCurve.Multiplier(Round).ToString("0.0", CultureInfo.InvariantCulture));
            sb.Append("\nNorth Basin  locked");
            sb.Append("\nHigh Drift  locked");
            if (NorthGate) sb.Append("\nNorth gate is open.");
            if (Plaque) sb.Append("\nSurvey plaque set.");
            sb.Append("\nFinds");
            for (int i = 0; i < Finds.Items.Length; i++)
            {
                BuriedFind item = Finds.Items[i];
                sb.Append("\n");
                if (!item.Found && !(Mods.Reveal && Sand.Progress >= 0.75f))
                    sb.Append("???");
                else
                    sb.Append(item.Def.Name);
                sb.Append("  ");
                sb.Append(item.Def.Rarity);
            }
            return sb.ToString();
        }

        public void GiveMoney(float amount) { Economy.Money += amount; }

        public void StandAt(float x, float z)
        {
            PosX = x;
            PosZ = z;
        }
    }
}
