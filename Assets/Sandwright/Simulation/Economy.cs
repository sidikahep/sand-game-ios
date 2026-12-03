namespace Sandwright.Sim
{
    public enum ToolId
    {
        Teaspoon = 0,
        HandSpade = 1,
        FieldShovel = 2,
        DustPuller = 3,
        TwinTank = 4,
        StormTurbine = 5
    }

    public enum UpgradeLine
    {
        Motor,
        Nozzle,
        Buyer,
        Bag
    }

    public enum BuyCode
    {
        Ok,
        Locked,
        Broke,
        Maxed
    }

    public sealed class Economy
    {
        public static readonly float[] MotorKg = { 2f, 3.5f, 6f, 10f, 16f, 25f };
        public static readonly float[] MotorPrice = { 0f, 30f, 200f, 2000f, 15000f, 90000f };
        public static readonly float[] NozzleRadius = { 0.35f, 0.5f, 0.75f, 1.1f, 1.6f, 2.3f };
        public static readonly float[] NozzlePrice = { 0f, 60f, 400f, 3000f, 20000f, 100000f };
        public static readonly float[] BuyerPerKg = { 1f, 1.25f, 1.6f, 2f, 2.75f, 4f };
        public static readonly float[] BuyerPrice = { 0f, 90f, 600f, 5000f, 30000f, 120000f };
        public static readonly float[] BagCap = { 0.5f, 5f, 25f, 75f, 150f, 400f, 800f };
        public static readonly float[] BagPrice = { 0f, 8f, 35f, 150f, 1500f, 12000f, 60000f };
        public static readonly float[] ToolPower = { 1f, 2f, 4f, 8f, 8f, 16f };
        public static readonly float[] ToolPrice = { 0f, 15f, 150f, 900f, 600f, 15000f };
        public static readonly float[] ToolUnlock = { 0f, 0f, 0f, 0.05f, 0.25f, 0.75f };
        public static readonly string[] ToolName = { "Teaspoon", "Hand Spade", "Field Shovel", "Dust Puller", "Twin Tank", "Storm Turbine" };

        public float Money;
        public float BagKg;
        public int Tool;
        public int Motor;
        public int Nozzle;
        public int Buyer;
        public int Bag;
        public bool TwinOwned;

        public float Capacity(float bagMul)
        {
            if (bagMul < 0.01f) bagMul = 0.01f;
            float cap = BagCap[Bag] * bagMul;
            if (TwinOwned) cap *= 2f;
            return cap;
        }

        public float TopSpeed(float suction, float nozzleAdd, float burstSuction, float burstNozzle)
        {
            float motor = MotorKg[Motor];
            float need = NozzleRadius[Motor];
            if (need < 0.01f) need = 0.01f;
            float have = NozzleRadius[Nozzle] + nozzleAdd;
            if (have < 0.05f) have = 0.05f;
            have *= burstNozzle;
            float cap = have / need;
            if (cap > 1f) cap = 1f;
            if (cap < 0f) cap = 0f;
            return motor * ToolPower[Tool] * suction * burstSuction * cap;
        }

        public float AddSand(float kg, float capacity)
        {
            if (kg <= 0f) return 0f;
            float room = capacity - BagKg;
            if (room < 0f) room = 0f;
            if (kg > room) kg = room;
            BagKg += kg;
            return kg;
        }

        public float SellSand(float priceMul, float fullBonus, float capacity)
        {
            if (BagKg <= 0.00001f) return 0f;
            bool full = BagKg >= capacity - 0.0001f;
            float pay = BagKg * BuyerPerKg[Buyer] * priceMul;
            if (full && fullBonus > 0f) pay *= 1f + fullBonus;
            Money += pay;
            BagKg = 0f;
            return pay;
        }

        public BuyCode BuyTool(ToolId id, float progress)
        {
            int index = (int)id;
            if (progress + 0.0000001f < ToolUnlock[index]) return BuyCode.Locked;
            if (id == ToolId.TwinTank && TwinOwned) return BuyCode.Maxed;
            float price = ToolPrice[index];
            if (Money + 0.0001f < price) return BuyCode.Broke;
            Money -= price;
            if (id == ToolId.TwinTank)
            {
                TwinOwned = true;
                if (ToolPower[Tool] < ToolPower[index]) Tool = index;
            }
            else
            {
                Tool = index;
            }
            return BuyCode.Ok;
        }

        public BuyCode BuyUpgrade(UpgradeLine line)
        {
            int level;
            float[] prices;
            int max;
            if (line == UpgradeLine.Motor) { level = Motor; prices = MotorPrice; max = MotorKg.Length - 1; }
            else if (line == UpgradeLine.Nozzle) { level = Nozzle; prices = NozzlePrice; max = NozzleRadius.Length - 1; }
            else if (line == UpgradeLine.Buyer) { level = Buyer; prices = BuyerPrice; max = BuyerPerKg.Length - 1; }
            else { level = Bag; prices = BagPrice; max = BagCap.Length - 1; }
            if (level >= max) return BuyCode.Maxed;
            float price = prices[level + 1];
            if (Money + 0.0001f < price) return BuyCode.Broke;
            Money -= price;
            if (line == UpgradeLine.Motor) Motor = level + 1;
            else if (line == UpgradeLine.Nozzle) Nozzle = level + 1;
            else if (line == UpgradeLine.Buyer) Buyer = level + 1;
            else Bag = level + 1;
            return BuyCode.Ok;
        }
    }
}
