using RimWorld;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VNPEReimaginedProgression
{
    public class Projectile_PasteSpurt : Projectile
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            IntVec3 pos = Position;
            DamageDef damageDef = def.projectile.damageDef;
            base.Impact(hitThing, blockedByShield);
            if (map == null || !pos.InBounds(map))
            {
                return;
            }
            if (damageDef == null)
            {
                damageDef = DamageDefOf.Extinguish;
            }
            if (hitThing != null && !hitThing.Destroyed)
            {
                if (hitThing.GetAttachment(ThingDefOf.Fire) is Fire attachedFire && !attachedFire.Destroyed)
                {
                    attachedFire.TakeDamage(new DamageInfo(damageDef, DamageAmount, instigator: launcher));
                }
            }
            List<Thing> things = pos.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                if (things[i] is Fire fire && !fire.Destroyed)
                {
                    fire.TakeDamage(new DamageInfo(damageDef, DamageAmount, instigator: launcher));
                }
                else if (things[i] is Pawn cellPawn && cellPawn.GetAttachment(ThingDefOf.Fire) is Fire pawnFire && !pawnFire.Destroyed)
                {
                    pawnFire.TakeDamage(new DamageInfo(damageDef, DamageAmount, instigator: launcher));
                }
            }
            FleckMaker.ThrowDustPuffThick(pos.ToVector3Shifted(), map, 1.4f, new Color(0.549f, 0.619f, 0.45f));
            def.projectile.soundImpact?.PlayOneShot(new TargetInfo(pos, map));
            if (def.projectile.postExplosionSpawnThingDef != null)
            {
                FilthMaker.TryMakeFilth(pos, map, def.projectile.postExplosionSpawnThingDef);
            }
        }
    }
}
