using PipeSystem;
using RimWorld;
using RimWorld.Planet;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace VNPEReimaginedProgression
{
    public class VNPERPCaravanData
    {
        public int ignoreTillTick = -1;
        public int lastTick = -1;
        public List<CompNutrientPastePrinter> Printers = new List<CompNutrientPastePrinter>();
        public List<Building_NutrientGrinderShelf> Grinders = new List<Building_NutrientGrinderShelf>();
        public List<CompResourceStorage> Vats = new List<CompResourceStorage>();

        public List<NutrientPastePrinterOption> availableOptions
        {
            get
            {
                List<NutrientPastePrinterOption> options = [];
                if (Printers.NullOrEmpty())
                {
                    return options;
                }
                HashSet<ThingDef> indexSet = [];
                float paste = availablePaste;
                foreach (CompNutrientPastePrinter printer in Printers)
                {
                    foreach (NutrientPastePrinterOption option in printer.Props.options.Where(npo => npo.isAutoCaravan))
                    {
                        if (indexSet.Add(option.thingDef) && paste >= option.NutrientPasteCost)
                        {
                            options.Add(option);
                        }
                    }
                    foreach (int index in printer.ProducedThings)
                    {
                        NutrientPastePrinterOption option = printer.Option(index);
                        if (option != null)
                        {
                            if (indexSet.Add(option.thingDef) && paste >= option.NutrientPasteCost)
                            {
                                options.Add(option);
                            }
                        }
                    }
                }
                return options;
            }
        }

        public float availablePaste => Vats.Sum(crs => crs.AmountStored);
        public float maximumPaste => Vats.Sum(crs => crs.StorageCapacity);
        public float leftToFillPaste => Vats.Sum(crs => crs.StorageCapacity - crs.AmountStored);

        public bool isCanPrint => availablePaste >= 1 && Printers.Count > 0;

        public void CheckRemovedItems(Caravan caravan)
        {
            for (int i = Printers.Count - 1; i >= 0; i--)
            {
                if (!IsStillInCaravan(Printers[i]?.parent, caravan))
                {
                    Printers.RemoveAt(i);
                }
            }
            for (int i = Grinders.Count - 1; i >= 0; i--)
            {
                if (!IsStillInCaravan(Grinders[i], caravan))
                {
                    Grinders.RemoveAt(i);
                }
            }
            for (int i = Vats.Count - 1; i >= 0; i--)
            {
                if (!IsStillInCaravan(Vats[i]?.parent, caravan))
                {
                    Vats.RemoveAt(i);
                }
            }
        }

        public static bool IsStillInCaravan(Thing innerThing, Caravan caravan)
        {
            if (innerThing == null || innerThing.Destroyed)
            {
                return false;
            }
            IThingHolder holder = innerThing.ParentHolder is MinifiedThing minified ? minified.ParentHolder : innerThing.ParentHolder;
            return holder is Pawn_InventoryTracker inv && inv.pawn?.GetCaravan() == caravan;
        }
    }
}
