using CommunityToolkit.HighPerformance;
using HarmonyLib;
using PipeSystem;
using RimWorld;
using RimWorld.Planet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using UnityEngine;
using Verse;
using Verse.Sound;
using VNPE;

namespace VNPEReimaginedProgression
{
    [StaticConstructorOnStartup]
    public class HarmonyPatches
    {
        private static readonly Type patchType;

        static HarmonyPatches()
        {
            patchType = typeof(HarmonyPatches);
            Harmony val = new Harmony("rimworld.mrhydralisk.VNPEReimaginedProgressionPatch");

            List<ThingDef> allDefsListForReading = DefDatabase<ThingDef>.AllDefsListForReading;
            foreach (ThingDef item in allDefsListForReading)
            {
                if (item.defName.StartsWith("VNPERP_NutrientPasteFeedingTube") || item.defName.StartsWith("VNPERP_NutrientPasteDripper"))
                {
                    VNPERPUtility.Defs_Dripper_FeedingTube.Add(item);
                }
                else if (item.defName.StartsWith("VNPERP_NutrientPasteFeeder") || item.defName.StartsWith("VNPERP_NutrientPasteFridgeFeeder"))
                {
                    VNPERPUtility.Defs_Feeder.Add(item);
                }
                else if (item.defName.StartsWith("VNPERP_NutrientPasteTap"))
                {
                    VNPERPUtility.Defs_Tap.Add(item);
                }
            }

            foreach (ThingDef item in allDefsListForReading)
            {
                if (item.building != null && item.building.buildingTags.Contains("Bed") && !item.defName.Contains("Spot"))
                {
                    CompProperties_AffectedByFacilities compProperties = item.GetCompProperties<CompProperties_AffectedByFacilities>();
                    foreach (ThingDef VNPE_NPD in VNPERPUtility.Defs_Dripper_FeedingTube)
                    {
                        if (compProperties != null && !compProperties.linkableFacilities.Contains(VNPE_NPD))
                        {
                            compProperties.linkableFacilities.Add(VNPE_NPD);
                        }
                    }
                }
            }
            foreach (ThingDef VNPE_NPD in VNPERPUtility.Defs_Dripper_FeedingTube)
            {
                VNPE_NPD.GetCompProperties<CompProperties_Facility>().ResolveReferences(VNPE_NPD);
            }

            val.Patch(AccessTools.Method(typeof(Building_NutrientGrinder), "Tick"), transpiler: new HarmonyMethod(patchType, "BNG_Tick_Transpiler"));

            val.Patch(AccessTools.Method(typeof(Room), "Notify_RoomShapeChanged"), postfix: new HarmonyMethod(patchType, "Room_Notify_RoomShapeChanged_Postfix"));

            val.Patch(AccessTools.Method(typeof(ThingListGroupHelper), "Includes"), postfix: new HarmonyMethod(patchType, "TLGH_Includes_Postfix"));
            val.Patch(AccessTools.Property(typeof(Building_NutrientPasteTap), "CanDispenseNowOverride").GetGetMethod(), prefix: new HarmonyMethod(patchType, "BNPT_CanDispenseNowOverride_Prefix"));
            val.Patch(AccessTools.Method(typeof(Building_NutrientPasteTap), "HasEnoughFeedstockInHoppers"), prefix: new HarmonyMethod(patchType, "BNPT_HasEnoughFeedstockInHoppers_Prefix"));
            val.Patch(AccessTools.Method(typeof(Building_NutrientPasteTap), "TryDispenseFoodOverride"), prefix: new HarmonyMethod(patchType, "BNPT_TryDispenseFoodOverride_Prefix"));
            val.Patch(AccessTools.Method(typeof(Building_NutrientPasteTap), "TryDropFood"), prefix: new HarmonyMethod(patchType, "BNPT_TryDropFood_Prefix"));
            val.Patch(AccessTools.Method(typeof(FoodUtility).GetNestedTypes(AccessTools.all).First((Type t) => t.Name.Contains("c__DisplayClass16_0")), "<BestFoodSourceOnMap>b__0"), transpiler: new HarmonyMethod(patchType, "FU_BestFoodSourceOnMap_foodValidator_Transpiler"));
            val.Patch(AccessTools.Property(typeof(Building_NutrientPasteDispenser), "DispensableDef").GetGetMethod(), postfix: new HarmonyMethod(patchType, "BNPD_DispensableDef_Postfix"));

            val.Patch(AccessTools.Method(typeof(Building_Dripper), "TickRare"), prefix: new HarmonyMethod(patchType, "BD_TickRare_Prefix", (Type[])null));

            val.Patch(AccessTools.Method(typeof(PipeNet), "DistributeAmongConverters", (Type[])null, (Type[])null), transpiler: new HarmonyMethod(patchType, "PN_DistributeAmongConverters_Transpiler"));

            val.Patch(AccessTools.Method(typeof(CompRegisterIngredients), "CompTickRare"), transpiler: new HarmonyMethod(patchType, "CRI_CompTickRare_Transpiler"));
            val.Patch(AccessTools.Method(typeof(CompConvertToThing), "OutputResource"), prefix: new HarmonyMethod(patchType, "CCTT_OutputResource_Prefix"));

            if (VNPERPMod.Settings.PatchCaravanPaste)
            {
                val.Patch(AccessTools.Method(typeof(CaravanInventoryUtility), "TryGetBestFood"), postfix: new HarmonyMethod(patchType, "CIU_TryGetBestFood_Postfix"));
                val.Patch(AccessTools.Method(typeof(Caravan), "GetInspectString"), postfix: new HarmonyMethod(typeof(HarmonyPatches), "C_GetInspectString_Postfix"));
                val.Patch(AccessTools.Method(typeof(Caravan_NeedsTracker), "TrySatisfyFoodNeed"), transpiler: new HarmonyMethod(patchType, "CNT_TrySatisfyFoodNeed_Transpiler"));
                val.Patch(AccessTools.Method(typeof(Caravan), "TickInterval"), postfix: new HarmonyMethod(typeof(HarmonyPatches), "C_TickInterval_Postfix"));
            }
        }

        public static IEnumerable<CodeInstruction> BNG_Tick_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator il)
        {
            int targetIndex = -1;
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            targetIndex = codes.FindIndex(ins => ins.Calls(AccessTools.Method(typeof(Building_NutrientGrinder), "TryProducePaste")));
            if (targetIndex > -1)
            {
                List<CodeInstruction> instructionsToInsert = new List<CodeInstruction>();
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Ldarg_0));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HarmonyPatches), "BNG_Tick_AdditionalPaste")));
                codes.InsertRange(targetIndex + 2, instructionsToInsert);
            }
            else
            {
                Log.Error("[VNPERP] BNG_Tick_Transpiler failed");
            }
            return codes.AsEnumerable();
        }

        public static void BNG_Tick_AdditionalPaste(Building_NutrientGrinder __instance)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null && VNPERP.AdditionalGrind > 0)
            {
                for (int i = 0; i < VNPERP.AdditionalGrind; i++)
                {
                    if (!__instance.TryProducePaste())
                    {
                        break;
                    }
                }
            }
        }

        public static void Room_Notify_RoomShapeChanged_Postfix(Room __instance)
        {
            if (!__instance.Dereferenced)
            {
                Map map = __instance.Map;
                List<ThingDef> VNPERP_NutrientPasteDefs = VNPERPUtility.Defs_Dripper_FeedingTube.ToList();
                VNPERP_NutrientPasteDefs.AddRange(VNPERPUtility.Defs_Feeder);
                VNPERP_NutrientPasteDefs.AddRange(VNPERPUtility.Defs_Tap);
                foreach (ThingDef VNPERP_NutrientPasteDef in VNPERP_NutrientPasteDefs)
                {
                    List<Thing> list = map.listerThings.ThingsOfDef(VNPERP_NutrientPasteDef);
                    for (int i = 0; i < list.Count; i++)
                    {
                        list[i].Notify_ColorChanged();
                    }
                }
                foreach (Thing thing in map.listerThings.ThingsOfDef(DefOfLocal.VNPERP_WallNutrientPasteSprinkler))
                {
                    thing.TryGetComp<CompNutrientPasteSprinkler>()?.Notify_RoomShapeChanged();
                }
            }
        }

        public static void TLGH_Includes_Postfix(ThingDef def, ThingRequestGroup group, ref bool __result)
        {
            if ((group == ThingRequestGroup.FoodSourceNotPlantOrTree || group == ThingRequestGroup.FoodSource) && VNPERPUtility.Defs_Tap.Contains(def))
            {
                __result = true;
            }
        }

        public static bool BNPT_CanDispenseNowOverride_Prefix(ref bool __result, Building_NutrientPasteTap __instance)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null)
            {
                if (__instance.powerComp.PowerOn)
                {
                    PipeNet pipeNet = __instance.resourceComp.PipeNet;
                    if (pipeNet != null)
                    {
                        __result = (pipeNet.Stored >= VNPERP.storageCost);
                        return false;
                    }
                }
                __result = false;
                return false;
            }
            return true;
        }

        public static bool BNPT_HasEnoughFeedstockInHoppers_Prefix(ref bool __result, Building_NutrientPasteTap __instance)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null)
            {
                PipeNet pipeNet = __instance.resourceComp.PipeNet;
                __result = pipeNet != null && pipeNet.Stored >= VNPERP.storageCost;
                return false;
            }
            return true;
        }

        public static bool BNPT_TryDispenseFoodOverride_Prefix(Building_NutrientPasteTap __instance, ref Thing __result)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null)
            {
                PipeNet pipeNet = __instance.resourceComp.PipeNet;
                __instance.def.building.soundDispense.PlayOneShot(new TargetInfo(__instance.Position, __instance.Map));
                pipeNet.DrawAmongStorage(VNPERP.storageCost, pipeNet.storages);
                Thing thing = ThingMaker.MakeThing(VNPERP.customMeal);
                CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
                if (compIngredients != null)
                {
                    for (int i = 0; i < pipeNet.storages.Count; i++)
                    {
                        ThingWithComps parent = pipeNet.storages[i].parent;
                        CompRegisterIngredients compRegisterIngredients = parent.TryGetComp<CompRegisterIngredients>();
                        if (compRegisterIngredients != null)
                        {
                            for (int j = 0; j < compRegisterIngredients.ingredients.Count; j++)
                            {
                                compIngredients.RegisterIngredient(compRegisterIngredients.ingredients[j]);
                            }
                        }
                    }
                }
                __result = thing;
                return false;
            }
            return true;
        }

        public static bool BNPT_TryDropFood_Prefix(int amount, Building_NutrientPasteTap __instance)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null)
            {
                if (!__instance.powerComp.PowerOn || amount <= 0 || Find.TickManager.Paused)
                {
                    return false;
                }
                PipeNet pipeNet = __instance.resourceComp.PipeNet;
                float stored = pipeNet.Stored;
                if (stored < VNPERP.storageCost)
                {
                    return false;
                }
                Map map = __instance.Map;
                IntVec3 interactionCell = __instance.InteractionCell;
                int available = (int)(stored / VNPERP.storageCost);
                int num = Mathf.Clamp(amount, 0, available);
                float storageCost = (float)num * VNPERP.storageCost;
                if (storageCost > stored)
                {
                    storageCost = stored;
                }
                pipeNet.DrawAmongStorage(storageCost, pipeNet.storages);
                __instance.def.building.soundDispense.PlayOneShot(new TargetInfo(interactionCell, map));
                List<CompRegisterIngredients> list = new List<CompRegisterIngredients>();
                for (int i = 0; i < pipeNet.storages.Count; i++)
                {
                    CompRegisterIngredients compRegisterIngredients = pipeNet.storages[i].parent.TryGetComp<CompRegisterIngredients>();
                    if (compRegisterIngredients != null)
                    {
                        list.Add(compRegisterIngredients);
                    }
                }
                while (num > 0)
                {
                    Thing thing = ThingMaker.MakeThing(VNPERP.customMeal);
                    CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
                    if (compIngredients != null)
                    {
                        for (int j = 0; j < list.Count; j++)
                        {
                            CompRegisterIngredients compRegisterIngredients2 = list[j];
                            for (int k = 0; k < compRegisterIngredients2.ingredients.Count; k++)
                            {
                                compIngredients.RegisterIngredient(compRegisterIngredients2.ingredients[k]);
                            }
                        }
                    }
                    num -= (thing.stackCount = ((num > thing.def.stackLimit) ? thing.def.stackLimit : num));
                    GenPlace.TryPlaceThing(thing, interactionCell, map, ThingPlaceMode.Near);
                }
                return false;
            }
            return true;
        }

        public static IEnumerable<CodeInstruction> FU_BestFoodSourceOnMap_foodValidator_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator il)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count(); i++)
            {
                if (codes[i].ToString().Contains("MealNutrientPaste"))
                {
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(VNPERPUtility), "MealNutrientPasteDef")));
                    codes.Insert(i, new CodeInstruction(OpCodes.Ldloc_1));
                    i += 2;
                }
            }
            return codes.AsEnumerable();
        }

        public static void BNPD_DispensableDef_Postfix(Building_NutrientPasteDispenser __instance, ref ThingDef __result)
        {
            __result = VNPERPUtility.MealNutrientPasteDef(__instance, __result);
        }

        public static bool BD_TickRare_Prefix(Building_Dripper __instance)
        {
            VNPERPDefModExtension VNPERP = __instance.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP != null)
            {
                PipeNet pipeNet = __instance.resourceComp.PipeNet;
                if (!__instance.powerComp.PowerOn || pipeNet.Stored < VNPERP.storageCost)
                {
                    return false;
                }
                IntVec3 position = __instance.Position;
                List<Thing> linkedBuildings = __instance.facilityComp.LinkedBuildings;
                for (int i = 0; i < linkedBuildings.Count; i++)
                {
                    Thing thing = linkedBuildings[i];
                    if (!(thing is Building_Bed building_Bed))
                    {
                        continue;
                    }
                    List<Pawn> list = building_Bed.CurOccupants.ToList();
                    for (int j = 0; j < list.Count; j++)
                    {
                        Pawn pawn = list[j];
                        if (!pawn.Position.AdjacentToCardinal(position) || pawn.needs?.food == null || !(pawn.needs.food.CurLevelPercentage <= NutrientPasteMod_Settings.nutrientPasteDripperThreshold))
                        {
                            continue;
                        }
                        pipeNet.DrawAmongStorage(VNPERP.storageCost, pipeNet.storages);
                        Thing thing2 = ThingMaker.MakeThing(VNPERP.customMeal);
                        CompIngredients compIngredients = thing2.TryGetComp<CompIngredients>();
                        if (compIngredients != null)
                        {
                            for (int k = 0; k < pipeNet.storages.Count; k++)
                            {
                                ThingWithComps parent = pipeNet.storages[k].parent;
                                CompRegisterIngredients compRegisterIngredients = parent.TryGetComp<CompRegisterIngredients>();
                                if (compRegisterIngredients != null)
                                {
                                    for (int l = 0; l < compRegisterIngredients.ingredients.Count; l++)
                                    {
                                        compIngredients.RegisterIngredient(compRegisterIngredients.ingredients[l]);
                                    }
                                }
                            }
                        }
                        float num = thing2.Ingested(pawn, pawn.needs.food.NutritionWanted);
                        pawn.needs.food.CurLevel += num;
                        pawn.records.AddTo(RecordDefOf.NutritionEaten, num);
                    }
                }
                if (__instance.AllComps != null)
                {
                    int i = 0;
                    for (int count = __instance.AllComps.Count; i < count; i++)
                    {
                        __instance.AllComps[i].CompTickRare();
                    }
                }
                return false;
            }
            return true;
        }
        public static IEnumerable<CodeInstruction> PN_DistributeAmongConverters_Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator il)
        {
            int startCount = 0;
            int startIndex = -1;
            int endIndex = -1;
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count - 1; i++)
            {
                if (codes[i].opcode == OpCodes.Callvirt && codes[i].ToString().Contains("get_CanOutputNow"))
                {
                    startCount++;
                    if (startCount == 2)
                    {
                        startIndex = i;
                    }
                }
                if (codes[i].opcode == OpCodes.Callvirt && codes[i].ToString().Contains("get_Count") && startCount == 2)
                {
                    endIndex = i;
                    break;
                }
            }
            if (startIndex > -1 && endIndex > -1)
            {
                Label labelSkip = il.DefineLabel();
                codes[endIndex - 6].labels.Add(labelSkip);
                List<CodeInstruction> instructionsToInsert = new List<CodeInstruction>();
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Ldloc_S, 5));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Ldarga_S, 1));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Ldloca_S, 0));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HarmonyPatches), "DistributeAmongConvertersFloat")));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Brtrue_S, labelSkip));
                codes.InsertRange(startIndex - 1, instructionsToInsert);
            }
            else
            {
                Log.Error("[VNPERP] PN_DistributeAmongConverters_Transpiler failed");
            }
            return codes.AsEnumerable();
        }

        public static bool DistributeAmongConvertersFloat(CompConvertToThing compConvertToThing, ref float available, ref float num)
        {
            VNPERPDefModExtension VNPERP = compConvertToThing.parent.def.GetModExtension<VNPERPDefModExtension>();
            if (VNPERP == null)
            {
                return false;
            }
            if (compConvertToThing.CanOutputNow)
            {
                int amount = (int)(available / VNPERP.storageCost);
                int num3 = Mathf.Min(amount, compConvertToThing.MaxCanOutput);
                if (num3 <= 0)
                {
                    return true;
                }
                compConvertToThing.OutputResource(num3);
                float storageCost = (float)num3 * VNPERP.storageCost;
                num += storageCost;
                available -= storageCost;
            }
            return true;
        }

        public static IEnumerable<CodeInstruction> CRI_CompTickRare_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int startIndex = -1;
            int endIndex = -1;
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            for (int i = 0; i < codes.Count - 5; i++)
            {
                if (codes[i].opcode == OpCodes.Callvirt && codes[i].ToString().Contains("get_AmountStored()"))
                {
                    startIndex = i;
                }
                if (codes[i].opcode == OpCodes.Brfalse_S)
                {
                    endIndex = i;
                }
            }
            if (startIndex > -1 && endIndex > -1)
            {
                codes.RemoveRange(startIndex, endIndex - startIndex);
                List<CodeInstruction> instructionsToInsert = new List<CodeInstruction>();
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Ldarg_0));
                instructionsToInsert.Add(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HarmonyPatches), "CompRegisterIngredientsEmpty")));
                codes.InsertRange(startIndex, instructionsToInsert);
            }
            else
            {
                Log.Error("[VNPERP] CRI_CompTickRare_Transpiler failed");
            }
            return codes.AsEnumerable();
        }

        public static bool CompRegisterIngredientsEmpty(CompResourceStorage compResourceStorage, CompRegisterIngredients compRegisterIngredients)
        {
            return compRegisterIngredients.parent.Spawned && (compResourceStorage?.AmountStored ?? 1f) == 0f;
        }

        public static bool CCTT_OutputResource_Prefix(int amount, CompConvertToThing __instance)
        {
            ThingWithComps parent = __instance.parent;
            if (VNPERPUtility.Defs_Feeder.Contains(parent.def))
            {
                PipeNet pipeNet = __instance.PipeNet;
                VNPERPDefModExtension VNPERP = parent.def.GetModExtension<VNPERPDefModExtension>();
                ThingDef mealDef = ThingDefOf.MealNutrientPaste;
                if (VNPERP != null)
                {
                    mealDef = VNPERP.customMeal;
                }
                Thing thing = ThingMaker.MakeThing(mealDef);
                CompIngredients compIngredients = thing.TryGetComp<CompIngredients>();
                if (compIngredients != null)
                {
                    for (int i = 0; i < pipeNet.storages.Count; i++)
                    {
                        ThingWithComps parent2 = pipeNet.storages[i].parent;
                        CompRegisterIngredients compRegisterIngredients = parent2.TryGetComp<CompRegisterIngredients>();
                        if (compRegisterIngredients != null)
                        {
                            for (int j = 0; j < compRegisterIngredients.ingredients.Count; j++)
                            {
                                compIngredients.RegisterIngredient(compRegisterIngredients.ingredients[j]);
                            }
                        }
                    }
                }
                thing.stackCount = amount;
                GenPlace.TryPlaceThing(thing, parent.Position, parent.Map, ThingPlaceMode.Near);
                return false;
            }
            return true;
        }

        public static void CIU_TryGetBestFood_Postfix(Caravan caravan, Pawn forPawn, ref Thing food, ref Pawn owner, ref bool __result)
        {
            VNPERPCaravanData data = VNPERPUtility.GetCaravanData(caravan);
            if (data == null || data.Printers.Count == 0)
            {
                return;
            }
            float bestScore = float.MinValue;
            if (__result && food != null)
            {
                bestScore = CaravanPawnsNeedsUtility.GetFoodScore(food, forPawn);
            }
            NutrientPastePrinterOption bestOption = null;
            foreach (NutrientPastePrinterOption option in data.availableOptions)
            {
                ThingDef candidateDef = option.thingDef;
                if (CaravanPawnsNeedsUtility.CanEatForNutritionNow(candidateDef, forPawn))
                {
                    float foodScore = CaravanPawnsNeedsUtility.GetFoodScore(candidateDef, forPawn, candidateDef.GetStatValueAbstract(StatDefOf.Nutrition));
                    if (bestOption == null || foodScore > bestScore)
                    {
                        bestOption = option;
                        bestScore = foodScore;
                    }
                }
            }
            if (bestOption != null)
            {
                Thing printedFood = CompNutrientPastePrinter.TryFeed(forPawn, bestOption, data);
                if (printedFood != null)
                {
                    food = printedFood;
                    Thing printer = data.Printers.FirstOrDefault().parent;
                    if (printer.ParentHolder is MinifiedThing minified)
                    {
                        printer = minified;
                    }
                    owner = CaravanInventoryUtility.GetOwnerOf(caravan, printer);
                    __result = true;
                }
            }
        }

        public static void C_GetInspectString_Postfix(Caravan __instance, ref string __result)
        {
            VNPERPCaravanData data = VNPERPUtility.GetCaravanData(__instance);
            if (data == null || data.Vats.Count == 0)
            {
                return;
            }
            List<string> inspectStrings = new List<string>();
            if (!__result.NullOrEmpty())
            {
                inspectStrings.Add(__result);
            }
            inspectStrings.Add($"VNPEReimaginedProgression.Caravan.InspectString.StoredVat".Translate(data.availablePaste.ToStringDecimalIfSmall(), data.maximumPaste.ToStringDecimalIfSmall()));
            __result = string.Join("\n", inspectStrings);
        }

        public static IEnumerable<CodeInstruction> CNT_TrySatisfyFoodNeed_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            CodeMatcher matcher = new CodeMatcher(instructions);
            matcher.MatchStartForward(
                new CodeMatch(OpCodes.Stfld, AccessTools.Field(typeof(Caravan), nameof(Caravan.notifiedOutOfFood)))
            );
            if (matcher.IsInvalid)
            {
                Log.Error("[VNPERP] CNT_TrySatisfyFoodNeed_Transpiler failed to find notifiedOutOfFood!");
                return instructions;
            }
            matcher.MatchStartBackwards(
                new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(CaravanInventoryUtility), nameof(CaravanInventoryUtility.TryGetBestFood)))
            );
            if (matcher.IsInvalid)
            {
                Log.Error("[VNPERP] CNT_TrySatisfyFoodNeed_Transpiler failed to find TryGetBestFood!");
                return instructions;
            }
            matcher.Advance(1).Insert
            (
                new CodeInstruction(matcher.Instruction),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Caravan_NeedsTracker), "caravan")),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HarmonyPatches), "IsCanPrint"))
            );
            return matcher.InstructionEnumeration();
        }

        public static bool IsCanPrint(Caravan caravan)
        {
            return VNPERPUtility.GetCaravanData(caravan)?.isCanPrint ?? false;
        }

        public static void C_TickInterval_Postfix(Caravan __instance, int delta)
        {
            VNPERPCaravanData data = VNPERPUtility.GetCaravanData(__instance);
            if (data == null || data.Grinders.Count == 0)
            {
                return;
            }
            Building_NutrientGrinderShelf grinderTicker = data.Grinders.FirstOrDefault();
            int ticksGame = Find.TickManager.TicksGame;
            if (ticksGame < grinderTicker.nextTick)
            {
                return;
            }
            grinderTicker.nextTick = ticksGame + Building_NutrientGrinderShelf.produceTicksNeeded;
            float space = data.leftToFillPaste;
            if (space < 1)
            {
                return;
            }
            List<Thing> invItems = CaravanInventoryUtility.AllInventoryItems(__instance);
            bool inventoryChanged = false;
            foreach (Building_NutrientGrinderShelf grinder in data.Grinders)
            {
                float costPerPaste = grinder.def.building.nutritionCostPerDispense;
                float maxNutritionNeeded = Mathf.Min(costPerPaste, space * costPerPaste);
                if (maxNutritionNeeded <= 0f)
                {
                    break;
                }
                float nutrition = 0f;
                List<ThingCount> thingToGrind = [];
                for (int i = invItems.Count - 1; i >= 0; i--)
                {
                    Thing thing = invItems[i];
                    if (grinder.isBerriesOnly ? thing.def == DefOfLocal.RawBerries : Building_NutrientPasteDispenser.IsAcceptableFeedstock(thing.def) && grinder.GetStoreSettings().AllowedToAccept(thing))
                    {
                        float singleNutrition = thing.GetStatValue(StatDefOf.Nutrition);
                        int countToTake = Mathf.Min(thing.stackCount, Mathf.CeilToInt((maxNutritionNeeded - nutrition) / singleNutrition));
                        if (countToTake > 0)
                        {
                            nutrition += countToTake * singleNutrition;
                            thingToGrind.Add(new ThingCount(thing, countToTake));
                            if (nutrition >= maxNutritionNeeded)
                            {
                                break;
                            }
                        }
                    }
                }
                if (nutrition < maxNutritionNeeded || thingToGrind.NullOrEmpty())
                {
                    continue;
                }
                float paste = Mathf.Min(space, nutrition / costPerPaste);
                IEnumerable<ThingDef> ingredients = thingToGrind.Select(tc => tc.Thing.def).Distinct();
                foreach (CompResourceStorage vat in data.Vats)
                {
                    float availableSpace = vat.StorageCapacity - vat.AmountStored;
                    if (availableSpace <= 0f)
                    {
                        continue;
                    }
                    float toAdd = Mathf.Min(paste, availableSpace);
                    vat.AddResource(toAdd);
                    CompRegisterIngredients registerIngredientsComp = vat.parent.TryGetComp<CompRegisterIngredients>();
                    if (registerIngredientsComp != null)
                    {
                        foreach (ThingDef ingredient in ingredients)
                        {
                            registerIngredientsComp.RegisterIngredient(ingredient);
                        }
                    }
                    paste -= toAdd;
                    space -= toAdd;
                    if (paste <= 0)
                    {
                        break;
                    }
                }
                for (int c = 0; c < thingToGrind.Count; c++)
                {
                    ThingCount thingCount = thingToGrind[c];
                    if (thingCount.Count >= thingCount.Thing.stackCount)
                    {
                        invItems.Remove(thingCount.Thing);
                        thingCount.Thing.Destroy();
                        inventoryChanged = true;
                    }
                    else
                    {
                        thingCount.Thing.SplitOff(thingCount.Count).Destroy();
                    }
                }
                grinder.nextTick = ticksGame + Building_NutrientGrinderShelf.produceTicksNeeded;
                inventoryChanged = true;
                if (space <= 1)
                {
                    break;
                }
            }
            if (inventoryChanged)
            {
                __instance.RecacheInventory();
            }
        }
    }
}
