using PipeSystem;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using VNPE;

namespace VNPEReimaginedProgression
{
    public class CompNutrientPastePrinter : ThingComp
    {
        public CompProperties_NutrientPastePrinter Props => (CompProperties_NutrientPastePrinter)props;

        protected CompPowerTrader powerTraderComp;

        public bool isPowerOn => powerTraderComp?.PowerOn ?? true;

        public CompResource ResourceComp => resourceComp ?? (resourceComp = parent.GetComp<CompResource>());
        private CompResource resourceComp;

        private List<ThingDef> IngredientsList = new List<ThingDef>();
        public List<int> ProducedThings => producedThings;
        protected List<int> producedThings = [-1, -1];

        public int targetPercent = 5;
        public static readonly Texture2D less = ContentFinder<Texture2D>.Get("UI/PS_Less");
        public static readonly Texture2D plus = ContentFinder<Texture2D>.Get("UI/PS_Plus");

        public int tickNextProduction = -1;
        public int MaxCapacity => parent.def.building.maxItemsInCell;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerTraderComp = parent.GetComp<CompPowerTrader>();
        }

        public override void CompTick()
        {
            base.CompTick();
            if (Find.TickManager.TicksGame >= tickNextProduction && parent.Spawned)
            {
                if (TryProduce())
                {
                    tickNextProduction = Find.TickManager.TicksGame + Props.ticksPerProduction;
                }
                else
                {
                    tickNextProduction = Find.TickManager.TicksGame + 60;
                }
            }
        }

        public bool TryProduce()
        {
            PipeNet pipeNet;
            if (!isPowerOn || !FlickUtility.WantsToBeOn(parent) || ResourceComp == null || (pipeNet = ResourceComp.PipeNet) == null || !(parent is ISlotGroupParent slotGroupParent))
            {
                return false;
            }
            bool isProduced = false;
            List<Thing> helfThings = slotGroupParent.GetSlotGroup().HeldThings.ToList();
            IngredientsList = new List<ThingDef>();
            for (int i = 0; i < pipeNet.storages.Count; i++)
            {
                CompRegisterIngredients compRegisterIngredients = pipeNet.storages[i].parent.TryGetComp<CompRegisterIngredients>();
                if (compRegisterIngredients != null)
                {
                    IngredientsList.AddRange(compRegisterIngredients.ingredients.Where((ThingDef td1) => !IngredientsList.Any((ThingDef td2) => td2 == td1)));
                }
            }
            foreach ((int value, int count) in producedThings.CountBy(v => v))
            {
                NutrientPastePrinterOption option = Option(value);
                if (option == null)
                {
                    continue;
                }
                int consumed = 0;
                int canProduce = Math.Min(CheckProduce(option, pipeNet), option.maxProduced * count);
                for (int i = 0; i < helfThings.Count && canProduce > 0; i++)
                {
                    Thing heldThing = helfThings[i];
                    int missing = Mathf.RoundToInt(heldThing.def.stackLimit * (targetPercent / 10f)) - heldThing.stackCount;
                    if (heldThing.def == option.thingDef && missing > 0)
                    {
                        Thing thing = ThingMaker.MakeThing(option.thingDef);
                        int canAdd = Math.Min(canProduce, missing);
                        thing.stackCount = canAdd;
                        consumed += canAdd;
                        canProduce -= canAdd;
                        CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
                        if (compIngredients != null && IngredientsList != null)
                        {
                            compIngredients.ingredients = IngredientsList.ToList();
                        }
                        GenPlace.TryPlaceThing(thing, parent.Position, parent.Map, ThingPlaceMode.Near);
                    }
                }
                int freeSlots = Math.Min(MaxCapacity - helfThings.Count, count - helfThings.Count(t => t.def == option.thingDef));
                for (int i = 0; i < freeSlots && canProduce > 0; i++)
                {
                    Thing thing = ThingMaker.MakeThing(option.thingDef);
                    int canAdd = Math.Min(canProduce, Mathf.RoundToInt(thing.def.stackLimit * (targetPercent / 10f)));
                    thing.stackCount = canAdd;
                    consumed += canAdd;
                    canProduce -= canAdd;
                    CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
                    if (compIngredients != null && IngredientsList != null)
                    {
                        compIngredients.ingredients = IngredientsList.ToList();
                    }
                    GenPlace.TryPlaceThing(thing, parent.Position, parent.Map, ThingPlaceMode.Near);
                }
                if (consumed > 0)
                {
                    isProduced = true;
                }
                Consume(consumed, option, pipeNet);
            }
            return isProduced;

        }

        public void Consume(int consumed, NutrientPastePrinterOption option, PipeNet pipeNet)
        {
            float toConsume = consumed * option.NutrientPasteCost;
            if (toConsume > pipeNet.Stored)
            {
                Log.Error($"[VNPERP] Consumed more than stored: {toConsume} > {pipeNet.Stored}");
                toConsume = pipeNet.Stored;
            }
            pipeNet.DrawAmongStorage(toConsume, pipeNet.storages);
        }

        public int CheckProduce(NutrientPastePrinterOption option, PipeNet pipeNet)
        {
            if (pipeNet.Stored < option.NutrientPasteCost)
            {
                return 0;
            }
            return Mathf.FloorToInt(pipeNet.Stored / option.NutrientPasteCost);
        }

        public NutrientPastePrinterOption Option(int index)
        {
            return Props.options.ElementAtOrDefault(index);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
            {
                yield return gizmo;
            }
            yield return new Command_Action
            {
                action = () =>
                {
                    targetPercent = Math.Max(0, targetPercent - 1);
                },
                defaultLabel = "PipeSystem_DecreaseStack".Translate(),
                defaultDesc = "PipeSystem_DecreaseStackDesc".Translate(),
                icon = less
            };
            yield return new Command_Action
            {
                action = () =>
                {
                    targetPercent = Math.Min(10, targetPercent + 1);
                },
                defaultLabel = "PipeSystem_AugmentStack".Translate(),
                defaultDesc = "PipeSystem_AugmentStackDesc".Translate(),
                icon = plus
            };
            yield return new Command_Action
            {
                action = delegate
                {
                    List<FloatMenuOption> floatMenuOptions = new List<FloatMenuOption>();
                    for (int i = 0; i < producedThings.Count; i++)
                    {
                        int indexSel = i;
                        NutrientPastePrinterOption option = Option(producedThings[indexSel]);
                        if (option == null)
                        {
                            floatMenuOptions.Add(new FloatMenuOption("VNPEReimaginedProgression.Printer.Gizmo.SetSlots.Slot".Translate(indexSel), delegate
                            {
                                SelectProduct(-1, indexSel);
                            }));
                        }
                        else
                        {
                            floatMenuOptions.Add(new FloatMenuOption(option.thingDef.LabelCap, delegate
                            {
                                SelectProduct(producedThings[indexSel], indexSel);
                            },
                            option.thingDef));
                        }
                    }
                    Find.WindowStack.Add(new FloatMenu(floatMenuOptions));
                },
                defaultLabel = "VNPEReimaginedProgression.Printer.Gizmo.SetSlots.Label".Translate(),
                defaultDesc = "VNPEReimaginedProgression.Printer.Gizmo.SetSlots.Desc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/NutrientPastePrinter")
            };
        }

        public void SelectProduct(int indexOld, int slot)
        {
            List<FloatMenuOption> floatMenuOptions = new List<FloatMenuOption>();
            for (int i = 0; i < Props.options.Count; i++)
            {
                int indexSel = i;
                NutrientPastePrinterOption option = Props.options[indexSel];
                if (indexOld == indexSel)
                {
                    floatMenuOptions.Add(new FloatMenuOption($"{option.thingDef.LabelCap}: x{option.NutrientPasteCost:F2}", null, option.thingDef, mouseoverGuiAction: rect => TooltipHandler.TipRegion(rect, "ActiveQuests".Translate())));
                    continue;
                }
                if (option.researchPrerequisite?.IsFinished ?? true)
                {
                    floatMenuOptions.Add(new FloatMenuOption($"{option.thingDef.LabelCap}: x{option.NutrientPasteCost:F2}", delegate
                    {
                        producedThings[slot] = indexSel;
                    },
                    option.thingDef));
                }
                else
                {
                    floatMenuOptions.Add(new FloatMenuOption($"{option.thingDef.LabelCap}: x{option.NutrientPasteCost:F2}", null, option.thingDef, mouseoverGuiAction: rect => TooltipHandler.TipRegion(rect, "UnlockedWith".Translate() + $" {option.researchPrerequisite.LabelCap}")));
                }
            }
            floatMenuOptions.Add(new FloatMenuOption("DisabledCommand".Translate(), delegate
            {
                producedThings[slot] = -1;
            }));
            Find.WindowStack.Add(new FloatMenu(floatMenuOptions));
        }

        public override string CompInspectStringExtra()
        {
            List<string> inspectStrings = new List<string>();
            string str = base.CompInspectStringExtra();
            List<string> slots = new List<string>();
            foreach ((int value, int count) in producedThings.CountBy(v => v))
            {
                NutrientPastePrinterOption option = Option(value);
                if (option == null)
                {
                    continue;
                }
                slots.Add($"{option.thingDef.label} x{count}");
            }
            if (slots.NullOrEmpty())
            {
                slots.Add("DisabledCommand".Translate());
            }
            inspectStrings.Add("VNPEReimaginedProgression.Printer.InspectString.Setting".Translate(string.Join(", ", slots)));
            inspectStrings.Add("PipeSystem_AmountOut".Translate((targetPercent / 10f).ToStringPercent()));
            if (!str.NullOrEmpty())
            {
                inspectStrings.Add(str);
            }
            return string.Join("\n", inspectStrings);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Collections.Look(ref producedThings, "producedThings", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && producedThings == null)
            {
                producedThings = [-1, -1];
            }
            Scribe_Values.Look(ref tickNextProduction, "tickNextProduction", -1);
            Scribe_Values.Look(ref targetPercent, "targetPercent", 5);
        }

        public static Thing TryFeed(Pawn pawn, NutrientPastePrinterOption option, VNPERPCaravanData data)
        {
            int canAdd = Mathf.Min(Mathf.FloorToInt(data.availablePaste / option.NutrientPasteCost), option.thingDef.stackLimit, option.maxProduced, Mathf.CeilToInt(pawn.needs.food.NutritionWanted / option.thingDef.GetStatValueAbstract(StatDefOf.Nutrition)));
            if (canAdd <= 0)
            {
                return null;
            }
            Thing thing = ThingMaker.MakeThing(option.thingDef);
            float consumed = option.NutrientPasteCost * canAdd;
            List<ThingDef> ingredientsList = [];
            foreach (CompResourceStorage vat in data.Vats)
            {
                float amount = Mathf.Min(consumed, vat.AmountStored);
                if (amount > 0)
                {
                    CompRegisterIngredients compRegisterIngredients = vat.parent.TryGetComp<CompRegisterIngredients>();
                    if (compRegisterIngredients != null)
                    {
                        ingredientsList.AddRange(compRegisterIngredients.ingredients.Where((ThingDef td1) => !ingredientsList.Any((ThingDef td2) => td2 == td1)));
                    }
                    vat.DrawResource(amount);
                    consumed -= amount;
                    if (consumed <= 0)
                    {
                        break;
                    }
                }
            }
            thing.stackCount = canAdd;
            CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
            if (compIngredients != null && ingredientsList != null)
            {
                compIngredients.ingredients = ingredientsList.ToList();
            }
            return thing;
        }
    }
}
