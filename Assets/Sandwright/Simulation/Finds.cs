using System;

namespace Sandwright.Sim
{
    public sealed class FindDef
    {
        public string Id;
        public string Name;
        public string Rarity;
        public float Value;
        public string Blurb;
    }

    public sealed class BuriedFind
    {
        public FindDef Def;
        public float X;
        public float Z;
        public float DepthY;
        public bool Found;
        public bool Sold;
    }

    public static class FindCatalog
    {
        public static FindDef[] All()
        {
            return new[]
            {
                F("nail", "Bent Nail", "Common", 2f, "Crooked, still warm from the dune."),
                F("nail2", "Spare Nail", "Common", 2f, "A second one. Someone was building."),
                F("stub", "Parking Stub", "Common", 3f, "The date has bleached out."),
                F("stub2", "Torn Stub", "Common", 3f, "Half a ticket. The lot kept the rest."),
                F("bottle", "Warm Bottle", "Common", 5f, "Glass, empty, full of heat."),
                F("cloth", "Striped Cloth", "Common", 6f, "A scrap of awning, still bright."),
                F("lens", "Cracked Lens", "Common", 8f, "One curve of a pair of glasses."),
                F("glove", "Work Glove", "Common", 15f, "Left hand. The stitching held."),
                F("floatie", "Pink Float", "Common", 20f, "A pool toy that outlasted the pool."),
                F("fish", "Dry Fish", "Uncommon", 40f, "Bones of something that swam here once."),
                F("compass", "Brass Compass", "Rare", 1500f, "The needle still hunts north."),
                F("tin", "Sealed Tin", "Rare", 2000f, "Heavy, shut, and not for opening here."),
                F("anchor", "Anchor Weight", "Rare", 3500f, "Too much iron for a parking lot."),
                F("flag", "Survey Flag", "Legendary", 3000f, "The last crew planted this and left the spoon.")
            };
        }

        static FindDef F(string id, string name, string rarity, float value, string blurb)
        {
            return new FindDef { Id = id, Name = name, Rarity = rarity, Value = value, Blurb = blurb };
        }
    }

    public sealed class FindField
    {
        public readonly BuriedFind[] Items;

        public FindField(SandField sand, float depotX, float depotZ, int seed)
        {
            FindDef[] defs = FindCatalog.All();
            Array.Sort(defs, delegate (FindDef a, FindDef b)
            {
                int byValue = a.Value.CompareTo(b.Value);
                if (byValue != 0) return byValue;
                return string.CompareOrdinal(a.Id, b.Id);
            });
            Items = new BuriedFind[defs.Length];
            float minR = 3.2f;
            float maxR = sand.WorldSize * 0.42f;
            for (int i = 0; i < defs.Length; i++)
            {
                float t = defs.Length == 1 ? 0f : i / (float)(defs.Length - 1);
                float dist = minR + (maxR - minR) * t;
                float depthFrac = 0.12f + 0.73f * t;
                bool placed = false;
                for (int attempt = 0; attempt < 64; attempt++)
                {
                    double ang = i * 2.399963 + attempt * 0.41 + seed * 0.17;
                    float x = depotX + (float)Math.Cos(ang) * dist;
                    float z = depotZ + (float)Math.Sin(ang) * dist;
                    if (x < 1.2f || z < 1.2f || x > sand.WorldSize - 1.2f || z > sand.WorldSize - 1.2f) continue;
                    bool overlap = false;
                    for (int j = 0; j < i; j++)
                    {
                        float dx = Items[j].X - x;
                        float dz = Items[j].Z - z;
                        if (dx * dx + dz * dz < 2.25f)
                        {
                            overlap = true;
                            break;
                        }
                    }
                    if (overlap) continue;
                    int cx, cz;
                    if (!sand.TryCell(x, z, out cx, out cz)) continue;
                    int idx = cz * sand.Resolution + cx;
                    float bed = sand.BedrockAt(idx);
                    float ini = sand.InitialAt(idx);
                    float column = ini - bed;
                    if (column < 0.25f) continue;
                    float y = ini - column * depthFrac;
                    if (y < bed + 0.03f) y = bed + 0.03f;
                    Items[i] = new BuriedFind { Def = defs[i], X = x, Z = z, DepthY = y };
                    placed = true;
                    break;
                }
                if (!placed) throw new InvalidOperationException("could not place " + defs[i].Id);
            }
        }

        public int TryCollect(SandField sand, float playerX, float playerZ, float reach)
        {
            int n = 0;
            float reach2 = reach * reach;
            for (int i = 0; i < Items.Length; i++)
            {
                BuriedFind item = Items[i];
                if (item.Found) continue;
                float dx = item.X - playerX;
                float dz = item.Z - playerZ;
                if (dx * dx + dz * dz > reach2) continue;
                if (sand.Sample(item.X, item.Z) > item.DepthY + 0.2f) continue;
                item.Found = true;
                n++;
            }
            return n;
        }

        public float SellFound(Economy economy, float findMul)
        {
            float pay = 0f;
            for (int i = 0; i < Items.Length; i++)
            {
                BuriedFind item = Items[i];
                if (!item.Found || item.Sold) continue;
                float value = item.Def.Value * (1f + findMul);
                economy.Money += value;
                item.Sold = true;
                pay += value;
            }
            return pay;
        }

        public BuriedFind ById(string id)
        {
            for (int i = 0; i < Items.Length; i++)
                if (Items[i].Def.Id == id) return Items[i];
            return null;
        }
    }
}
