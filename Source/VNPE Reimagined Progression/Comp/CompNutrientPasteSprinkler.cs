using PipeSystem;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VNPEReimaginedProgression
{
    public class CompNutrientPasteSprinkler : ThingComp
    {
        private static readonly Dictionary<int, int> roomLastMessageTick = [];
        private static readonly Dictionary<IntVec2, int> zoneLastMessageTick = [];
        private const int MessageCooldownTicks = 10000;
        private const int GridSize = 20;

        private CompResource compResource;
        private CompPowerTrader compPower;
        public bool isPowered => compPower?.PowerOn ?? true;
        public bool IsActive
        {
            get
            {
                return isActive;
            }
            set
            {
                if (isActive != value)
                {
                    isActive = value;
                    if (compPower != null)
                    {
                        compPower.PowerOutput = isActive ? -compPower.Props.PowerConsumption : -compPower.Props.idlePowerDraw;
                    }
                    if (isActive && VNPERPMod.Settings.SprinklerActivated)
                    {
                        int currentTick = Find.TickManager.TicksGame;
                        IntVec3 pos = parent.Position;
                        bool isShouldSend = false;
                        Room room = pos.GetRoom(parent.Map);
                        if (room == null || room.TouchesMapEdge || room.CellCount > 400)
                        {
                            IntVec2 zoneKey = new(pos.x / GridSize, pos.z / GridSize);
                            if (!zoneLastMessageTick.TryGetValue(zoneKey, out int lastTick) || currentTick - lastTick >= MessageCooldownTicks)
                            {
                                zoneLastMessageTick[zoneKey] = currentTick;
                                isShouldSend = true;
                            }
                        }
                        else
                        {
                            if (roomLastMessageTick.TryGetValue(room.ID, out int lastTick) && currentTick - lastTick < MessageCooldownTicks)
                            {
                                roomLastMessageTick[room.ID] = currentTick;
                                isShouldSend = true;
                            }
                        }
                        if (isShouldSend)
                        {
                            Messages.Message("VNPEReimaginedProgression.Sprinkler.Message.Activated".Translate(), parent, MessageTypeDefOf.NeutralEvent, historical: false);
                        }
                    }
                }
            }
        }
        private bool isActive;

        private static readonly Dictionary<int, Dictionary<LocalTargetInfo, int>> mapTargetHistory = [];
        private Dictionary<LocalTargetInfo, int> targetHistory
        {
            get
            {
                if (!mapTargetHistory.TryGetValue(parent.Map.uniqueID, out var dict))
                {
                    dict = [];
                    mapTargetHistory[parent.Map.uniqueID] = dict;
                }
                return dict;
            }
        }

        private static readonly HashSet<IntVec3> reachableCellsSet = [];
        private static readonly List<IntVec3> visibleCells = [];
        public List<IntVec3> ReachableCells()
        {
            if (reachableCacheDirty)
            {
                CollectReachableCells(parent.Position, parent.Map, reachableCellsSet);
                reachableCellsCached.Clear();
                reachableCellsCached.AddRange(reachableCellsSet);
                reachableCacheDirty = false;
            }
            return reachableCellsCached;
        }
        private readonly List<IntVec3> reachableCellsCached = [];
        private bool reachableCacheDirty = true;

        public CompProperties_NutrientPasteSprinkler Props => (CompProperties_NutrientPasteSprinkler)props;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            compResource = parent.TryGetComp<CompResource>();
            compPower = parent.TryGetComp<CompPowerTrader>();
            if (compPower != null)
            {
                compPower.PowerOutput = isActive ? -compPower.Props.PowerConsumption : -compPower.Props.idlePowerDraw;
            }
            reachableCacheDirty = true;
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            if (map != null && map.listerBuildings.allBuildingsColonist.All(b => b.TryGetComp<CompNutrientPasteSprinkler>() == null))
            {
                mapTargetHistory.Remove(map.uniqueID);
            }
            reachableCellsCached.Clear();
        }

        public override void CompTickInterval(int delta)
        {
            base.CompTickInterval(delta);
            int interval = IsActive ? Props.ticksBetweenShots : Props.ticksBetweenScan;
            if (!parent.IsHashIntervalTick(interval, delta) || !parent.Spawned)
            {
                return;
            }
            Map map = parent.Map;
            if (map.listerThings.ThingsOfDef(ThingDefOf.Fire).Count == 0)
            {
                IsActive = false;
                targetHistory.Clear();
                return;
            }
            if (!isPowered || compResource?.PipeNet == null || compResource.PipeNet.Stored < Props.pastePerShot)
            {
                IsActive = false;
                return;
            }
            IntVec3 pos = parent.Position;
            if (!pos.InBounds(map))
            {
                pos = parent.Position;
            }
            Fire fire = FindNearestFire(pos, map);
            if (fire == null)
            {
                IsActive = false;
                return;
            }
            IsActive = true;
            compResource.PipeNet.DrawAmongStorage(Props.pastePerShot, compResource.PipeNet.storages);
            LocalTargetInfo targetInfo = fire.parent is Pawn burningPawn ? new LocalTargetInfo(burningPawn) : new LocalTargetInfo(fire.Position);
            Projectile proj = (Projectile)GenSpawn.Spawn(Props.projectile, pos, map);
            Vector3 nozzlePos = pos.ToVector3Shifted() + parent.Rotation.FacingCell.ToVector3() * 0.5f;
            proj.Launch(parent, nozzlePos, targetInfo, targetInfo, ProjectileHitFlags.IntendedTarget);
            if (parent.def.building.soundDispense != null)
            {
                parent.def.building.soundDispense?.PlayOneShot(new TargetInfo(pos, map));
            }
            int travelTicks = Mathf.CeilToInt((nozzlePos - targetInfo.CenterVector3).magnitude / proj.def.projectile.SpeedTilesPerTick) + 5;
            targetHistory[targetInfo] = Find.TickManager.TicksGame + travelTicks;
        }

        public Fire FindNearestFire(IntVec3 origin, Map map)
        {
            Fire closestFire = null;
            float minDistSq = float.MaxValue;
            int currentTick = Find.TickManager.TicksGame;
            foreach (IntVec3 cell in ReachableCells())
            {
                List<Thing> things = cell.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    if (things[i] is Fire fire && !fire.Destroyed)
                    {
                        LocalTargetInfo target;
                        if (fire.parent is Pawn p)
                        {
                            if (p.HostileTo(parent))
                            {
                                continue;
                            }
                            target = p;
                        }
                        else
                        {
                            target = cell;
                        }
                        if (targetHistory.TryGetValue(target, out int untilTick) && currentTick < untilTick)
                        {
                            continue;
                        }
                        float distSq = origin.DistanceToSquared(cell);
                        if (distSq < minDistSq)
                        {
                            minDistSq = distSq;
                            closestFire = fire;
                        }
                    }
                }
            }
            return closestFire;
        }

        private void CollectReachableCells(IntVec3 origin, Map map, HashSet<IntVec3> result)
        {
            result.Clear();
            visibleCells.Clear();
            float radiusSq = Props.radius * Props.radius;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(origin, Props.radius, useCenter: true))
            {
                if (!cell.InBounds(map))
                {
                    continue;
                }
                Building edifice = cell.GetEdifice(map);
                if (edifice != null && IsWallOrClosedDoor(edifice))
                {
                    continue;
                }
                if (HasWallDoorLineOfSight(origin, cell, map))
                {
                    result.Add(cell);
                    visibleCells.Add(cell);
                }
            }
            for (int i = 0; i < visibleCells.Count; i++)
            {
                IntVec3 visibleCell = visibleCells[i];
                for (int dir = 0; dir < 4; dir++)
                {
                    IntVec3 adjCell = visibleCell + GenAdj.CardinalDirections[dir];
                    if (!adjCell.InBounds(map) || result.Contains(adjCell))
                    {
                        continue;
                    }
                    if (origin.DistanceToSquared(adjCell) > radiusSq)
                    {
                        continue;
                    }
                    Building adjEdifice = adjCell.GetEdifice(map);
                    if (adjEdifice != null && IsWallOrClosedDoor(adjEdifice))
                    {
                        result.Add(adjCell);
                    }
                }
            }
        }

        private static bool HasWallDoorLineOfSight(IntVec3 origin, IntVec3 targetCell, Map map)
        {
            foreach (IntVec3 step in GenSight.PointsOnLineOfSight(origin, targetCell))
            {
                if (step == origin || step == targetCell)
                {
                    continue;
                }
                Building edifice = step.GetEdifice(map);
                if (edifice != null && IsWallOrClosedDoor(edifice))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsWallOrClosedDoor(Building b)
        {
            if (b is Building_Door door)
            {
                return !door.Open;
            }
            return b.def.IsWall;
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            base.PostDrawExtraSelectionOverlays();
            if (!parent.Spawned)
            {
                return;
            }
            GenDraw.DrawFieldEdges(ReachableCells(), new Color(0.55f, 0.75f, 0.45f, 0.85f));
        }

        public void Notify_RoomShapeChanged()
        {
            reachableCacheDirty = true;
        }

        public override string CompInspectStringExtra()
        {
            List<string> inspectStrings = [];
            string str = base.CompInspectStringExtra();
            if (IsActive)
            {
                inspectStrings.Add("VNPEReimaginedProgression.Sprinkler.InspectString.Active".Translate());
            }
            else
            {
                inspectStrings.Add("VNPEReimaginedProgression.Sprinkler.InspectString.Scan".Translate());
            }
            if (compResource?.PipeNet == null || compResource.PipeNet.Stored < Props.pastePerShot)
            {
                inspectStrings.Add("VNPEReimaginedProgression.Sprinkler.InspectString.Empty".Translate(Props.pastePerShot.ToStringDecimalIfSmall()));
            }
            if (!str.NullOrEmpty())
            {
                inspectStrings.Add(str);
            }
            return string.Join("\n", inspectStrings);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref isActive, "isActive", false);
        }
    }
}
