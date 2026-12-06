using Verse;

namespace VNPEReimaginedProgression
{
    public class CompProperties_NutrientPasteSprinkler : CompProperties
    {
        public float radius = 9.9f;
        public float pastePerShot = 1f;
        public int ticksBetweenShots = 20;
        public int ticksBetweenScan = 120;
        public ThingDef projectile;

        public CompProperties_NutrientPasteSprinkler()
        {
            compClass = typeof(CompNutrientPasteSprinkler);
        }
    }
}
