using PipeSystem;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;
using VNPE;

namespace VNPEReimaginedProgression
{
    public class Building_NutrientGrinderShelf : Building_Storage
    {
        public CompPowerTrader powerComp;

        public CompResource resourceComp;

        public const int produceTicksNeeded = 800;

        private Effecter effecter;

        public int nextTick = -1;

        public bool isPowerOn => powerComp?.PowerOn ?? true;

        public bool isBerriesOnly = true;

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            powerComp = GetComp<CompPowerTrader>();
            resourceComp = GetComp<CompResource>();
            if (!respawningAfterLoad)
            {
                nextTick = Find.TickManager.TicksGame + produceTicksNeeded;
            }
        }

        protected override void Tick()
        {
            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame >= nextTick && Spawned)
            {
                nextTick = ticksGame + produceTicksNeeded;
                if (!isPowerOn || !FlickUtility.WantsToBeOn(this) || slotGroup == null)
                {
                    return;
                }
                if (TryProducePaste())
                {
                    VNPERPDefModExtension VNPERP = def.GetModExtension<VNPERPDefModExtension>();
                    if (VNPERP != null && VNPERP.AdditionalGrind > 0)
                    {
                        for (int i = 0; i < VNPERP.AdditionalGrind; i++)
                        {
                            if (!TryProducePaste())
                            {
                                break;
                            }
                        }
                    }
                    if (effecter == null)
                    {
                        effecter = VThingDefOf.EatVegetarian.Spawn();
                        effecter.Trigger(this, new TargetInfo(Position, Map));
                    }
                }
            }
            else if (ticksGame >= nextTick - 300 && effecter != null)
            {
                effecter?.Cleanup();
                effecter = null;
            }
            effecter?.EffectTick(this, new TargetInfo(Position, Map));
        }

        private Thing FindFeedInAnyHopper()
        {
            List<Thing> thingList = slotGroup.HeldThings.ToList();
            for (int i = 0; i < thingList.Count; i++)
            {
                Thing thing = thingList[i];
                if (Building_NutrientPasteDispenser.IsAcceptableFeedstock(thing.def))
                {
                    return thing;
                }
            }
            return null;
        }

        private bool HasEnoughFeed()
        {
            float num = 0f;
            List<Thing> thingList = slotGroup.HeldThings.ToList();
            for (int i = 0; i < thingList.Count; i++)
            {
                Thing thing = thingList[i];
                if (Building_NutrientPasteDispenser.IsAcceptableFeedstock(thing.def))
                {
                    num += thing.stackCount * thing.GetStatValue(StatDefOf.Nutrition);
                    if (num >= def.building.nutritionCostPerDispense)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool TryProducePaste()
        {
            PipeNet pipeNet = resourceComp.PipeNet;
            if (pipeNet == null || pipeNet.AvailableCapacity < 1f || !HasEnoughFeed())
            {
                return false;
            }
            List<CompRegisterIngredients> list = new List<CompRegisterIngredients>();
            for (int i = 0; i < pipeNet.storages.Count; i++)
            {
                CompResourceStorage val = pipeNet.storages[i];
                CompRegisterIngredients comp = val.parent.GetComp<CompRegisterIngredients>();
                if (comp != null)
                {
                    list.Add(comp);
                }
            }
            int count = list.Count;
            float num = def.building.nutritionCostPerDispense - 1E-05f;
            while (num > 0f)
            {
                Thing thing = FindFeedInAnyHopper();
                if (thing == null)
                {
                    Log.Error("Did not find enough food in hoppers while trying to grind.");
                    return false;
                }
                for (int j = 0; j < count; j++)
                {
                    list[j].RegisterIngredient(thing.def);
                }
                int num2 = Mathf.Min(thing.stackCount, Mathf.CeilToInt(num / thing.GetStatValue(StatDefOf.Nutrition)));
                num -= (float)num2 * thing.GetStatValue(StatDefOf.Nutrition);
                thing.SplitOff(num2);
            }
            pipeNet.DistributeAmongStorage(1f);
            return true;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos())
            {
                yield return gizmo;
            }
            if (def.Minifiable && VNPERPMod.Settings.PatchCaravanPaste)
            {
                Command_Toggle command_TogglePipe = new Command_Toggle();
                command_TogglePipe.defaultLabel = "VNPEReimaginedProgression.NutrientGrinderShelf.Gizmo.isBerriesOnly.Label".Translate();
                command_TogglePipe.defaultDesc = "VNPEReimaginedProgression.NutrientGrinderShelf.Gizmo.isBerriesOnly.Desc".Translate();
                command_TogglePipe.isActive = () => isBerriesOnly;
                command_TogglePipe.toggleAction = delegate
                {
                    isBerriesOnly = !isBerriesOnly;
                };
                command_TogglePipe.activateSound = isBerriesOnly ? SoundDefOf.Tick_Low : SoundDefOf.Tick_High;
                command_TogglePipe.icon = DefOfLocal.RawBerries.uiIcon;
                command_TogglePipe.hotKey = KeyBindingDefOf.Misc6;
                command_TogglePipe.Order = 30;
                yield return command_TogglePipe;
            }
        }

        public override string GetInspectString()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.AppendLine(base.GetInspectString());
            if (!this.IsSociallyProper(null, forPrisoner: false))
            {
                stringBuilder.AppendLine("InPrisonCell".Translate());
            }
            return stringBuilder.ToString().Trim();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref nextTick, "nextTick", 0);
            Scribe_Values.Look(ref isBerriesOnly, "isBerriesOnly", true);
        }
    }
}
