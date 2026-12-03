using System;

namespace Sandwright.Sim
{
    public enum ModKind
    {
        None,
        SuctionAdd,
        NozzleAdd,
        DeepAdd,
        BagAdd,
        BagDouble,
        WalkAdd,
        PriceAdd,
        FindSet,
        FullSet,
        StaminaAdd,
        StaminaDouble,
        RecoveryAdd,
        RecoveryMul,
        SenseSet,
        SenseAdd,
        DepositSet,
        Burst,
        Reveal
    }

    public sealed class SkillDef
    {
        public string Id;
        public string Branch;
        public string Title;
        public int Cost = 1;
        public string RequiresA;
        public string RequiresB;
        public ModKind Kind;
        public float Amount;
    }

    public sealed class SkillMods
    {
        public float Suction = 1f;
        public float NozzleAdd;
        public float DeepAdd;
        public float Bag = 1f;
        public float Walk = 1f;
        public float Price = 1f;
        public float Find;
        public float Full;
        public float Stamina = 1f;
        public float Recovery = 1f;
        public float Sense;
        public float Deposit = 1f;
        public bool Burst;
        public bool Reveal;
    }

    public sealed class SkillGraph
    {
        public readonly SkillDef[] Defs;
        readonly bool[] _owned;
        readonly bool[] _free;
        int _spent;

        public SkillGraph()
        {
            Defs = Build();
            _owned = new bool[Defs.Length];
            _free = new bool[Defs.Length];
        }

        public int Spent { get { return _spent; } }

        public int IndexOf(string id)
        {
            for (int i = 0; i < Defs.Length; i++)
                if (Defs[i].Id == id) return i;
            return -1;
        }

        public bool Owns(string id)
        {
            int i = IndexOf(id);
            return i >= 0 && _owned[i];
        }

        public bool IsFree(string id)
        {
            int i = IndexOf(id);
            return i >= 0 && _free[i];
        }

        public bool TryBuy(string id, ref int points)
        {
            int i = IndexOf(id);
            if (i < 0 || _owned[i]) return false;
            SkillDef d = Defs[i];
            if (!string.IsNullOrEmpty(d.RequiresA) && !Owns(d.RequiresA)) return false;
            if (!string.IsNullOrEmpty(d.RequiresB) && !Owns(d.RequiresB)) return false;
            if (points < d.Cost) return false;
            points -= d.Cost;
            _owned[i] = true;
            _spent += d.Cost;
            return true;
        }

        public void RestoreOwned(string id, bool free)
        {
            int i = IndexOf(id);
            if (i < 0 || _owned[i]) return;
            _owned[i] = true;
            if (free) _free[i] = true;
            else _spent += Defs[i].Cost;
        }

        public void GrantFree(string id, ref int points)
        {
            int i = IndexOf(id);
            if (i < 0 || _free[i]) return;
            if (_owned[i] && !_free[i])
            {
                points += Defs[i].Cost;
                _spent -= Defs[i].Cost;
            }
            _owned[i] = true;
            _free[i] = true;
        }

        public bool TryRespec(ref int points, bool bagEmpty)
        {
            if (!bagEmpty) return false;
            points += _spent;
            _spent = 0;
            for (int i = 0; i < _owned.Length; i++)
            {
                if (_free[i]) continue;
                _owned[i] = false;
            }
            return true;
        }

        public SkillMods Evaluate()
        {
            var m = new SkillMods();
            for (int i = 0; i < Defs.Length; i++)
            {
                if (!_owned[i]) continue;
                SkillDef d = Defs[i];
                switch (d.Kind)
                {
                    case ModKind.SuctionAdd: m.Suction += d.Amount; break;
                    case ModKind.NozzleAdd: m.NozzleAdd += d.Amount; break;
                    case ModKind.DeepAdd: m.DeepAdd += d.Amount; break;
                    case ModKind.BagAdd: m.Bag += d.Amount; break;
                    case ModKind.BagDouble: m.Bag *= d.Amount; break;
                    case ModKind.WalkAdd: m.Walk += d.Amount; break;
                    case ModKind.PriceAdd: m.Price += d.Amount; break;
                    case ModKind.FindSet: if (d.Amount > m.Find) m.Find = d.Amount; break;
                    case ModKind.FullSet: if (d.Amount > m.Full) m.Full = d.Amount; break;
                    case ModKind.StaminaAdd: m.Stamina += d.Amount; break;
                    case ModKind.StaminaDouble: m.Stamina *= d.Amount; break;
                    case ModKind.RecoveryAdd: m.Recovery += d.Amount; break;
                    case ModKind.RecoveryMul: m.Recovery *= d.Amount; break;
                    case ModKind.SenseSet: if (d.Amount > m.Sense) m.Sense = d.Amount; break;
                    case ModKind.SenseAdd: m.Sense += d.Amount; break;
                    case ModKind.DepositSet: if (d.Amount < m.Deposit) m.Deposit = d.Amount; break;
                    case ModKind.Burst: m.Burst = true; break;
                    case ModKind.Reveal: m.Reveal = true; break;
                }
            }
            if (Owns("yoke")) m.Bag += 0.05f;
            if (Owns("tireless")) m.Recovery *= 1.5f;
            return m;
        }

        public int BuyEverything(ref int points)
        {
            for (int guard = 0; guard < 80; guard++)
            {
                bool any = false;
                for (int i = 0; i < Defs.Length; i++)
                {
                    if (_owned[i]) continue;
                    if (TryBuy(Defs[i].Id, ref points)) any = true;
                }
                if (!any) break;
            }
            return _spent;
        }

        static SkillDef D(string id, string branch, string title, int cost, string a, string b, ModKind kind, float amount)
        {
            return new SkillDef
            {
                Id = id,
                Branch = branch,
                Title = title,
                Cost = cost,
                RequiresA = a,
                RequiresB = b,
                Kind = kind,
                Amount = amount
            };
        }

        static SkillDef[] Build()
        {
            return new[]
            {
                D("pull1", "Vacuum", "Stronger Pull I", 1, null, null, ModKind.SuctionAdd, 0.12f),
                D("pull2", "Vacuum", "Stronger Pull II", 1, "pull1", null, ModKind.SuctionAdd, 0.12f),
                D("pull3", "Vacuum", "Stronger Pull III", 1, "pull2", null, ModKind.SuctionAdd, 0.10f),
                D("pull4", "Vacuum", "Stronger Pull IV", 1, "pull3", null, ModKind.SuctionAdd, 0.10f),
                D("wide1", "Vacuum", "Wide Intake I", 1, "pull1", null, ModKind.NozzleAdd, 0.08f),
                D("wide2", "Vacuum", "Wide Intake II", 1, "wide1", null, ModKind.NozzleAdd, 0.08f),
                D("wide3", "Vacuum", "Wide Intake III", 1, "wide2", null, ModKind.NozzleAdd, 0.08f),
                D("wide4", "Vacuum", "Wide Intake IV", 1, "wide3", null, ModKind.NozzleAdd, 0.08f),
                D("deep", "Vacuum", "Deep Draw", 1, "wide1", null, ModKind.DeepAdd, 0.25f),
                D("whiteout", "Vacuum", "Whiteout", 3, "deep", null, ModKind.Burst, 1f),

                D("bag1", "Logistics", "Roomier Bag I", 1, null, null, ModKind.BagAdd, 0.15f),
                D("bag2", "Logistics", "Roomier Bag II", 1, "bag1", null, ModKind.BagAdd, 0.15f),
                D("bag3", "Logistics", "Roomier Bag III", 1, "bag2", null, ModKind.BagAdd, 0.20f),
                D("press", "Logistics", "Press Pack", 3, "bag3", null, ModKind.BagDouble, 2f),
                D("bag4", "Logistics", "Roomier Bag IV", 1, "press", null, ModKind.BagAdd, 0.20f),
                D("dump1", "Logistics", "Quick Dump I", 1, "bag1", null, ModKind.DepositSet, 0.85f),
                D("dump2", "Logistics", "Quick Dump II", 1, "dump1", null, ModKind.DepositSet, 0.70f),
                D("dump3", "Logistics", "Quick Dump III", 1, "dump2", null, ModKind.DepositSet, 0.50f),
                D("step1", "Logistics", "Light Step I", 1, "bag1", null, ModKind.WalkAdd, 0.08f),
                D("step2", "Logistics", "Light Step II", 1, "step1", null, ModKind.WalkAdd, 0.08f),
                D("step3", "Logistics", "Light Step III", 1, "step2", null, ModKind.WalkAdd, 0.08f),
                D("yoke", "Logistics", "Yoke", 1, "bag1", "pull1", ModKind.SuctionAdd, 0.05f),

                D("rate1", "Economy", "Better Rate I", 1, null, null, ModKind.PriceAdd, 0.08f),
                D("rate2", "Economy", "Better Rate II", 1, "rate1", null, ModKind.PriceAdd, 0.10f),
                D("rate3", "Economy", "Better Rate III", 1, "rate2", null, ModKind.PriceAdd, 0.12f),
                D("baron", "Economy", "Dune Baron", 3, "rate3", null, ModKind.PriceAdd, 0.74f),
                D("app1", "Economy", "Appraisal I", 1, "rate1", null, ModKind.FindSet, 0.10f),
                D("app2", "Economy", "Appraisal II", 1, "app1", null, ModKind.FindSet, 0.20f),
                D("app3", "Economy", "Appraisal III", 1, "app2", null, ModKind.FindSet, 0.30f),
                D("full1", "Economy", "Full Load I", 1, "rate1", null, ModKind.FullSet, 0.05f),
                D("full2", "Economy", "Full Load II", 1, "full1", null, ModKind.FullSet, 0.10f),
                D("full3", "Economy", "Full Load III", 1, "full2", null, ModKind.FullSet, 0.15f),
                D("pitch", "Economy", "Pitch", 1, "rate1", "pull1", ModKind.PriceAdd, 0.04f),

                D("ear", "Exploration", "Keen Ear", 1, null, null, ModKind.SenseSet, 7f),
                D("ring", "Exploration", "Luck Ring", 1, "ear", null, ModKind.None, 0f),
                D("ping", "Exploration", "Deep Ping", 1, "ring", null, ModKind.None, 0f),
                D("survey", "Exploration", "Surveyor", 3, "ping", null, ModKind.Reveal, 1f),
                D("wider1", "Exploration", "Wider Ear I", 1, "ring", null, ModKind.SenseAdd, 3f),
                D("wider2", "Exploration", "Wider Ear II", 1, "wider1", null, ModKind.SenseAdd, 3f),
                D("wider3", "Exploration", "Wider Ear III", 1, "wider2", null, ModKind.SenseAdd, 3f),

                D("wind1", "Endurance", "Wind I", 1, null, null, ModKind.StaminaAdd, 0.20f),
                D("wind2", "Endurance", "Wind II", 1, "wind1", null, ModKind.StaminaAdd, 0.20f),
                D("wind3", "Endurance", "Wind III", 1, "wind2", null, ModKind.StaminaAdd, 0.20f),
                D("tireless", "Endurance", "Unflagging", 3, "wind3", null, ModKind.StaminaDouble, 2f),
                D("wind4", "Endurance", "Wind IV", 1, "tireless", null, ModKind.StaminaAdd, 0.20f),
                D("recover1", "Endurance", "Second Wind I", 1, "wind1", null, ModKind.RecoveryAdd, 0.25f),
                D("recover2", "Endurance", "Second Wind II", 1, "recover1", null, ModKind.RecoveryAdd, 0.25f),
                D("stride", "Endurance", "Dune Stride", 1, "wind1", "ear", ModKind.WalkAdd, 0.10f)
            };
        }
    }
}
