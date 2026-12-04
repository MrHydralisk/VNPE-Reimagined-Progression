using PipeSystem;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using Verse;

namespace VNPEReimaginedProgression
{
    public static class VNPERPUtility
    {
        public static List<ThingDef> Defs_Dripper_FeedingTube = new List<ThingDef>();
        public static List<ThingDef> Defs_Feeder = new List<ThingDef>();
        public static List<ThingDef> Defs_Tap = new List<ThingDef>();

        private static readonly Dictionary<int, VNPERPCaravanData> VNPERPCaravanDataCached = new Dictionary<int, VNPERPCaravanData>();

        public static float DrawAmongStorage(Building building, float amount = 1f)
        {
            VNPERPDefModExtension ext = building.def.GetModExtension<VNPERPDefModExtension>();
            if (ext != null && ext.storageCost != 1f)
            {
                return ext.storageCost;
            }
            return amount;
        }

        public static ThingDef MealNutrientPasteDef(Building building, ThingDef meal)
        {
            VNPERPDefModExtension ext = building.def.GetModExtension<VNPERPDefModExtension>();
            if (ext != null && ext.customMeal != null)
            {
                return ext.customMeal;
            }
            return meal;
        }

        public static VNPERPCaravanData GetCaravanData(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed)
            {
                return null;
            }
            int ticksGame = Find.TickManager.TicksGame;
            if (!VNPERPCaravanDataCached.TryGetValue(caravan.ID, out VNPERPCaravanData data))
            {
                data = new VNPERPCaravanData();
                VNPERPCaravanDataCached[caravan.ID] = data;
            }
            if (ticksGame >= data.ignoreTillTick)
            {
                data.Printers.Clear();
                data.Grinders.Clear();
                data.Vats.Clear();
                List<Thing> items = CaravanInventoryUtility.AllInventoryItems(caravan);
                for (int i = 0; i < items.Count; i++)
                {
                    Thing inner = items[i].GetInnerIfMinified();
                    if (inner == null)
                    {
                        continue;
                    }
                    if (inner is Building_NutrientGrinderShelf grinder)
                    {
                        data.Grinders.Add(grinder);
                    }
                    if (inner.TryGetComp<CompNutrientPastePrinter>() is CompNutrientPastePrinter printer)
                    {
                        data.Printers.Add(printer);
                    }
                    if (inner.TryGetComp<CompResourceStorage>() is CompResourceStorage vat && vat.Props.pipeNet == DefOfLocal.VNPE_NutrientPasteNet)
                    {
                        data.Vats.Add(vat);
                    }
                }
                data.ignoreTillTick = ticksGame + 2500 + (caravan.ID % 250);
            }
            else if (ticksGame >= data.lastTick + 60)
            {
                data.CheckRemovedItems(caravan);
                data.lastTick = ticksGame;
            }
            return data;
        }
    }
}
