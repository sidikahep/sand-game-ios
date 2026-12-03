using System;
using System.Globalization;
using System.IO;
using Sandwright.Sim;

namespace Sandwright.Tests
{
    public static class Checks
    {
        public static void RunAll()
        {
            SandMassIsTenThousand();
            BrushMatchesKilograms();
            DigStopsAtBedrock();
            EdgeDigDoesNotTear();
            OnlyTouchedChunks();
            SlumpKeepsMass();
            MeshRebuildDoesNotAllocate();
            DigLoopDoesNotAllocate();
            DeadzoneAndStamina();
            TouchPrefersButtonsAndSafeArea();
            FootFollowsDugFloor();
            SellPaysPartialAndFull();
            ToolsDoubleAndNozzleCaps();
            ShopLocksAndNextSpeed();
            MilestonesFireOnce();
            SkillGraphRules();
            FindsPlacementAndSale();
            SandstormKeepsProgress();
            SaveRoundtripAndBackup();
            JournalAndBudget();
        }

        static void SandMassIsTenThousand()
        {
            var small = new SandField(32, 40f);
            var large = new SandField(128, 40f);
            Near(small.RemainingKg, 10000f, 0.05f, "32 grid");
            Near(large.RemainingKg, 10000f, 0.05f, "128 grid");
            Equal(small.Progress, 0f, "fresh progress");
        }

        static void BrushMatchesKilograms()
        {
            var field = new SandField(32, 40f);
            float before = field.RemainingKg;
            DigResult dig = field.Dig(12f, 14f, 1.6f, 9f, 0.4f, 1000f);
            Near(before - field.RemainingKg, dig.Kg, 0.03f, "brush kg");
            Check(dig.Kg > 0.2f, "brush removed sand");
        }

        static void DigStopsAtBedrock()
        {
            var field = new SandField(32, 40f);
            for (int i = 0; i < 30; i++)
                field.Dig(10f, 10f, 2f, 500f, 1f, 100000f);
            for (int i = 0; i < field.CellCount; i++)
                Check(field.HeightAt(i) + 0.0001f >= field.BedrockAt(i), "below bedrock");
        }

        static void EdgeDigDoesNotTear()
        {
            var field = new SandField(32, 40f);
            float corner = field.HeightAt(0);
            float far = field.HeightAt(field.CellCount - 1);
            DigResult outside = field.Dig(-8f, -8f, 0.2f, 20f, 1f, 100f);
            Near(outside.Kg, 0f, 0.0001f, "outside kg");
            Near(field.HeightAt(0), corner, 0.0001f, "outside height");
            field.Dig(0.2f, 0.2f, 0.8f, 20f, 0.2f, 100f);
            Near(field.HeightAt(field.CellCount - 1), far, 0.0001f, "far cell");
            field.Dig(field.WorldSize - 0.2f, field.WorldSize - 0.2f, 0.8f, 20f, 0.2f, 100f);
        }

        static void OnlyTouchedChunks()
        {
            var field = new SandField(32, 40f);
            field.Dig(10f, 10f, 1.5f, 8f, 0.2f, 100f);
            Equal(field.CopyDirty(new int[16]), 1, "one chunk");
            Check(field.IsChunkDirty(0), "chunk 0");
            Check(!field.IsChunkDirty(3), "far chunk");
            field.ClearDirty();
            field.Dig(19.4f, 5f, 1.6f, 8f, 0.3f, 100f);
            Check(field.CopyDirty(new int[16]) >= 2, "boundary chunks");
        }

        static void SlumpKeepsMass()
        {
            var field = new SandField(32, 40f);
            field.Dig(12f, 12f, 2.2f, 40f, 0.5f, 500f);
            float mid = field.RemainingKg;
            field.Slump(8000);
            Near(field.RemainingKg, mid, 0.05f, "slump mass");
            for (int i = 0; i < field.CellCount; i++)
                Check(field.HeightAt(i) + 0.0001f >= field.BedrockAt(i), "slump bedrock");
        }

        static void MeshRebuildDoesNotAllocate()
        {
            var field = new SandField(32, 40f);
            var buffer = new SandMeshBuffer();
            buffer.BuildChunk(field, 0, 0);
            long before = GC.GetTotalAllocatedBytes(true);
            buffer.BuildChunk(field, 0, 0);
            buffer.BuildChunk(field, 1, 0);
            long after = GC.GetTotalAllocatedBytes(true);
            Equal(after, before, "mesh gc");
        }

        static void DigLoopDoesNotAllocate()
        {
            var field = new SandField(32, 40f);
            field.Dig(10f, 10f, 1.2f, 4f, 0.05f, 50f);
            long before = GC.GetTotalAllocatedBytes(true);
            for (int i = 0; i < 200; i++)
                field.Dig(8f + (i % 5), 9f, 1.1f, 4f, 0.04f, 40f);
            long after = GC.GetTotalAllocatedBytes(true);
            Equal(after, before, "dig gc");
        }

        static void DeadzoneAndStamina()
        {
            float x, y;
            Stick.ApplyDeadzone(0.05f, 0.02f, 0.18f, out x, out y);
            Near(x, 0f, 0.0001f, "dead x");
            Near(y, 0f, 0.0001f, "dead y");
            Stick.ApplyDeadzone(0.6f, 0f, 0.2f, out x, out y);
            Check(x > 0.4f && x < 0.6f, "scaled stick");
            var stamina = new Stamina();
            stamina.Tick(true, true, 1f, 1f, 1f);
            Near(stamina.Current, 75f, 0.01f, "drain");
            stamina.Tick(false, false, 1f, 1f, 1f);
            Near(stamina.Current, 90f, 0.01f, "regen");
        }

        static void TouchPrefersButtonsAndSafeArea()
        {
            HudLayout layout = HudLayout.Build(2532f, 1170f, 80f, 40f, 70f, 30f);
            float dx = layout.Dig.X + layout.Dig.W * 0.5f;
            float dy = layout.Dig.Y + layout.Dig.H * 0.5f;
            Equal((int)TouchRouter.Classify(dx, dy, layout), (int)PointerKind.Dig, "dig wins");
            Equal((int)TouchRouter.Classify(layout.Look.X + 30f, layout.Look.Y + 400f, layout), (int)PointerKind.Look, "look");
            Check(layout.Move.X >= 80f, "stick inset");
            Check(layout.Dig.Right <= 2532f - 70f + 0.1f, "dig inset");
            Check(layout.Dig.Y >= 40f, "dig bottom");
            Check(layout.Pause.Top <= 1170f - 30f + 0.1f, "pause top");
            ScreenRect panel = layout.Panel;
            Check(panel.X >= 80f, "panel left");
            Check(panel.Right <= 2532f - 70f + 0.1f, "panel right");
            Check(panel.Y >= 40f, "panel bottom");
            Check(panel.Top <= 1170f - 30f + 0.1f, "panel top");
        }

        static void FootFollowsDugFloor()
        {
            var field = new SandField(32, 40f);
            float before = Footing.FloorY(field, 15f, 15f);
            field.Dig(15f, 15f, 1.4f, 30f, 0.4f, 200f);
            float after = Footing.FloorY(field, 15f, 15f);
            Check(after < before - 0.05f, "floor dropped");
            Near(after, field.Sample(15f, 15f), 0.0001f, "floor sample");
            Check(after + 0.0001f >= field.BedrockAt(0), "floor bedrock");
        }

        static void SellPaysPartialAndFull()
        {
            var session = new GameSession(32, 40f);
            session.StandAt(GameSession.DepotX, GameSession.DepotZ);
            session.Economy.BagKg = 0.25f;
            float pay = session.SellAtDepot();
            Near(pay, 0.25f, 0.001f, "partial pay");
            Near(session.Economy.Money, 0.25f, 0.001f, "partial money");
            Near(session.Economy.BagKg, 0f, 0.0001f, "bag empty");
            float again = session.SellAtDepot();
            Near(again, 0f, 0.0001f, "empty sell");
            session.Economy.BagKg = session.Economy.Capacity(1f);
            session.UnspentPoints = 20;
            Check(session.TryBuySkill("rate1"), "rate");
            Check(session.TryBuySkill("full1"), "full");
            float full = session.SellAtDepot();
            float expected = 0.5f * 1f * 1.08f * 1.05f;
            Near(full, expected, 0.001f, "full bag bonus");
        }

        static void ToolsDoubleAndNozzleCaps()
        {
            Equal(Economy.ToolPower[0], 1f, "spoon");
            Equal(Economy.ToolPower[1], 2f, "spade");
            Equal(Economy.ToolPower[2], 4f, "shovel");
            Equal(Economy.ToolPower[3], 8f, "puller");
            Equal(Economy.ToolPower[4], 8f, "twin");
            Equal(Economy.ToolPower[5], 16f, "turbine");
            var economy = new Economy();
            Near(economy.TopSpeed(1f, 0f, 1f, 1f), 2f, 0.001f, "start speed");
            economy.Motor = 3;
            float capped = economy.TopSpeed(1f, 0f, 1f, 1f);
            float expect = 10f * (0.35f / 1.1f);
            Near(capped, expect, 0.001f, "nozzle cap");
            economy.Nozzle = 3;
            Near(economy.TopSpeed(1f, 0f, 1f, 1f), 10f, 0.001f, "matched nozzle");
        }

        static void ShopLocksAndNextSpeed()
        {
            var session = new GameSession(32, 40f);
            Equal((int)session.BuyTool(ToolId.HandSpade), (int)BuyCode.Broke, "broke");
            session.GiveMoney(1000000f);
            Equal((int)session.BuyTool(ToolId.DustPuller), (int)BuyCode.Locked, "locked");
            Check(session.Economy.Money > 900000f, "no charge");
            Equal((int)session.BuyTool(ToolId.HandSpade), (int)BuyCode.Ok, "spade");
            Equal((int)session.BuyTool(ToolId.FieldShovel), (int)BuyCode.Ok, "shovel");
            float shown = session.ShownKgPerSec;
            float next = session.NextMotorKgPerSec;
            SkillMods mods = session.Mods;
            float direct = session.Economy.TopSpeed(mods.Suction, mods.NozzleAdd, 1f, 1f);
            Near(shown, direct, 0.001f, "shown speed");
            Check(next > shown, "next motor");
            session.Economy.Motor = Economy.MotorKg.Length - 1;
            Equal((int)session.BuyUpgrade(UpgradeLine.Motor), (int)BuyCode.Maxed, "max motor");
        }

        static void MilestonesFireOnce()
        {
            var session = new GameSession(32, 40f);
            Arm(session);
            DigUntil(session, 0.06f);
            Check(session.MilestoneFired(0), "5 percent");
            Check(!session.MilestoneFired(1), "not yet 25");
            float cash = session.MilestoneMoney;
            session.EvaluateMilestones();
            Near(session.MilestoneMoney, cash, 0.001f, "no double pay");
            session.GiveMoney(5000f);
            Equal((int)session.BuyTool(ToolId.DustPuller), (int)BuyCode.Ok, "puller unlocked");
            DigUntil(session, 1f);
            Check(session.Plaque, "plaque");
            Check(session.NorthGate, "gate");
            Check(session.MilestoneFired(4), "cleared");
            Check(session.Skills.Owns("ear") && session.Skills.IsFree("ear"), "free ear");
            Near(session.MilestoneMoney, 900f, 0.05f, "milestone cash");
            int points = session.UnspentPoints;
            session.EvaluateMilestones();
            Equal(session.UnspentPoints, points, "points once");
            Check(session.Sand.Progress <= 1f && session.Sand.Progress >= 0.99f, "progress clamp");
        }

        static void SkillGraphRules()
        {
            var graph = new SkillGraph();
            Equal(graph.Defs.Length, 48, "48 skills");
            int cost = 0;
            int capstones = 0;
            for (int i = 0; i < graph.Defs.Length; i++)
            {
                cost += graph.Defs[i].Cost;
                if (graph.Defs[i].Cost == 3) capstones++;
            }
            Equal(cost, 58, "58 points");
            Equal(capstones, 5, "five capstones");
            int points = 58;
            Check(!graph.TryBuy("whiteout", ref points), "capstone locked");
            Equal(points, 58, "untouched");
            int spent = graph.BuyEverything(ref points);
            Equal(spent, 58, "spent all");
            Equal(points, 0, "none left");
            Check(graph.Owns("whiteout"), "owns burst");
            var mods = graph.Evaluate();
            Near(mods.Suction, 1f + 0.12f + 0.12f + 0.10f + 0.10f + 0.05f, 0.001f, "suction");
            Near(mods.Find, 0.30f, 0.001f, "appraisal");
            Near(mods.Full, 0.15f, 0.001f, "full load");
            Check(mods.Burst && mods.Reveal, "ultimates");
            Check(mods.Sense >= 16f - 0.01f, "sense range");
            Check(graph.TryRespec(ref points, false) == false, "respec blocked");
            Check(graph.TryRespec(ref points, true), "respec");
            Equal(points, 58, "refund");
            Check(!graph.Owns("pull1"), "cleared");

            var session = new GameSession(32, 40f);
            session.Economy.BagKg = 1f;
            session.UnspentPoints = 10;
            Check(session.TryBuySkill("pull1"), "bought");
            Check(!session.TryRespec(), "bag blocks");
            session.Economy.BagKg = 0f;
            Check(session.TryRespec(), "empty bag respec");
            session.UnspentPoints = 30;
            Check(session.TryBuySkill("pull1"), "pull");
            Check(session.TryBuySkill("wide1"), "wide");
            Check(session.TryBuySkill("deep"), "deep");
            Check(session.TryBuySkill("whiteout"), "burst skill");
            Check(session.TryBurst(), "activate");
            Check(!session.TryBurst(), "already on");
            session.TickBurst(12f);
            Check(session.BurstCooldown > 70f, "cooldown");
            Check(!session.TryBurst(), "cooling");
            session.TickBurst(75f);
            Check(session.TryBurst(), "ready again");
            float shallow = session.RateAt(8f, 8f);
            for (int i = 0; i < 12; i++)
                session.Sand.Dig(8f, 8f, 1.2f, 80f, 0.3f, 500f);
            float deep = session.RateAt(8f, 8f);
            Check(deep > shallow + 0.05f, "deep draw");
        }

        static void FindsPlacementAndSale()
        {
            var session = new GameSession(32, 40f);
            Equal(session.Finds.Items.Length, 14, "14 finds");
            float previous = -1f;
            for (int i = 0; i < session.Finds.Items.Length; i++)
            {
                BuriedFind item = session.Finds.Items[i];
                int x, z;
                Check(session.Sand.TryCell(item.X, item.Z, out x, out z), "inside");
                int idx = z * session.Sand.Resolution + x;
                Check(item.DepthY > session.Sand.BedrockAt(idx) - 0.001f, "above rock");
                Check(item.DepthY < session.Sand.InitialAt(idx), "under sand");
                float column = session.Sand.InitialAt(idx) - session.Sand.BedrockAt(idx);
                float depth = (session.Sand.InitialAt(idx) - item.DepthY) / column;
                Check(depth + 0.02f >= previous, "deeper with value " + item.Def.Id);
                previous = depth;
                for (int j = 0; j < i; j++)
                {
                    float dx = session.Finds.Items[j].X - item.X;
                    float dz = session.Finds.Items[j].Z - item.Z;
                    Check(dx * dx + dz * dz >= 2.2f, "overlap");
                }
            }
            BuriedFind flag = session.Finds.ById("flag");
            session.StandAt(flag.X, flag.Z);
            for (int i = 0; i < 40 && session.Sand.Sample(flag.X, flag.Z) > flag.DepthY + 0.15f; i++)
                session.Sand.Dig(flag.X, flag.Z, 1.6f, 400f, 1f, 5000f);
            session.Finds.TryCollect(session.Sand, flag.X, flag.Z, 1.8f);
            Check(flag.Found, "flag dug");
            Check(session.JournalText().Contains("Survey Flag"), "named in journal");
            session.StandAt(GameSession.DepotX, GameSession.DepotZ);
            float money = session.Economy.Money;
            float pay = session.SellAtDepot();
            Check(pay >= 3000f, "flag sold");
            Check(flag.Sold, "sold flag");
            float second = session.Finds.SellFound(session.Economy, 0f);
            Near(second, 0f, 0.001f, "no second sale");
            Check(session.Economy.Money > money, "money moved");
            Check(session.JournalText().IndexOf("???", StringComparison.Ordinal) >= 0, "silhouette remains");
        }

        static void SandstormKeepsProgress()
        {
            var session = new GameSession(32, 40f);
            Check(!session.CallSandstorm(), "too early");
            Arm(session);
            session.GiveMoney(50f);
            DigUntil(session, 1f);
            session.StandAt(GameSession.DepotX, GameSession.DepotZ);
            session.SellAtDepot();
            int level = session.Level;
            float money = session.Economy.Money;
            int tool = session.Economy.Tool;
            Check(session.CallSandstorm(), "storm");
            Near(session.Sand.RemainingKg, 10000f, 0.2f, "refilled");
            Equal(session.Level, level, "level kept");
            Near(session.Economy.Money, money, 0.01f, "money kept");
            Equal(session.Economy.Tool, tool, "tool kept");
            Equal(session.Round, 2, "round 2");
            Near(ReplayCurve.Multiplier(1), 1f, 0.001f, "x1");
            Near(ReplayCurve.Multiplier(2), 1.5f, 0.001f, "x1.5");
            Near(ReplayCurve.Multiplier(5), 3f, 0.001f, "x3");
            BuriedFind flag = session.Finds.ById("flag");
            if (flag.Found)
            {
                Near(session.Finds.SellFound(session.Economy, 0f), 0f, 0.001f, "find stays sold");
            }
        }

        static void SaveRoundtripAndBackup()
        {
            var session = new GameSession(32, 40f);
            session.GiveMoney(42f);
            session.DigWorld(12f, 12f, 0.3f);
            session.UnspentPoints = 5;
            session.TryBuySkill("pull1");
            string json = SaveCodec.Write(session);
            GameSession loaded = SaveCodec.Parse(json, 32, 40f);
            Near(loaded.Economy.Money, session.Economy.Money, 0.001f, "saved money");
            Near(loaded.Economy.BagKg, session.Economy.BagKg, 0.001f, "saved bag");
            Near(loaded.Sand.HeightAt(20), session.Sand.HeightAt(20), 0.001f, "saved height");
            Check(loaded.Skills.Owns("pull1"), "saved skill");

            string migrated = json.Replace("\"plaque\":false,", "");
            GameSession old = SaveCodec.Parse(migrated, 32, 40f);
            Check(!old.Plaque, "default plaque");
            string noRound = json.Replace("\"round\":1,", "");
            GameSession round = SaveCodec.Parse(noRound, 32, 40f);
            Equal(round.Round, 1, "default round");

            string backup = json;
            bool used;
            GameSession fromBak = SaveCodec.Load("{", backup, 32, 40f, out used);
            Check(used, "used backup");
            Near(fromBak.Economy.Money, session.Economy.Money, 0.001f, "backup money");
            Equal(backup, json, "backup string");

            string dir = Path.Combine(Path.GetTempPath(), "sandwright-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "sandwright.json");
                SaveFiles.Write(path, json);
                SaveFiles.Write(path, json);
                string bak = File.ReadAllText(path + ".bak");
                File.WriteAllText(path, "{not-json");
                GameSession read = SaveFiles.Read(path, 32, 40f);
                Near(read.Economy.Money, session.Economy.Money, 0.001f, "file backup");
                Equal(File.ReadAllText(path + ".bak"), bak, "bak untouched");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        static void JournalAndBudget()
        {
            var session = new GameSession(32, 40f);
            string text = session.JournalText();
            Check(text.Contains("North Basin"), "basin");
            Check(text.Contains("High Drift"), "drift");
            Check(text.Contains(session.BagReadout), "bag line");
            Check(text.Contains("0.00 kg/s") || text.Contains(session.ShownKgPerSec.ToString("0.00", CultureInfo.InvariantCulture)), "speed line");
            Equal(FrameBudget.ChunksThisFrame(0), 0, "no chunks");
            Equal(FrameBudget.ChunksThisFrame(2), 2, "two chunks");
            Equal(FrameBudget.ChunksThisFrame(9), 2, "cap chunks");
            Equal(FrameBudget.GridForMemory(3000), 96, "low grid");
            Equal(FrameBudget.GridForMemory(4000), 128, "high grid");
            Check(!FrameBudget.SsaoForMemory(3000), "ssao off");
            Check(FrameBudget.SsaoForMemory(4000), "ssao on");
            int draws = FrameBudget.EstimateDrawCalls(64, 24, true);
            Check(draws <= 120, "draw budget");
        }

        static void Arm(GameSession session)
        {
            session.Economy.Motor = 5;
            session.Economy.Nozzle = 5;
            session.Economy.Bag = 6;
            session.Economy.Tool = 5;
            session.Economy.TwinOwned = true;
            session.GiveMoney(10f);
        }

        static void DigUntil(GameSession session, float progress)
        {
            int guard = 0;
            float step = session.Sand.WorldSize / 18f;
            while (session.Sand.Progress < progress && guard++ < 2500)
            {
                float x = ((guard % 18) + 0.5f) * step;
                float z = (((guard / 18) % 18) + 0.5f) * step;
                session.Sand.Dig(x, z, 3.4f, 8000f, 1f, 100000f);
                session.EvaluateMilestones();
            }
            Check(session.Sand.Progress + 0.001f >= progress, "reached " + progress.ToString(CultureInfo.InvariantCulture));
        }

        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static void Equal(int actual, int expected, string message)
        {
            if (actual != expected)
                throw new InvalidOperationException(message + " expected " + expected.ToString(CultureInfo.InvariantCulture) + " got " + actual.ToString(CultureInfo.InvariantCulture));
        }

        static void Equal(float actual, float expected, string message)
        {
            Near(actual, expected, 0.0001f, message);
        }

        static void Equal(string actual, string expected, string message)
        {
            if (actual != expected) throw new InvalidOperationException(message);
        }

        static void Near(float actual, float expected, float eps, string message)
        {
            if (Math.Abs(actual - expected) > eps)
                throw new InvalidOperationException(message + " expected " + expected.ToString(CultureInfo.InvariantCulture) + " got " + actual.ToString(CultureInfo.InvariantCulture));
        }
    }
}
