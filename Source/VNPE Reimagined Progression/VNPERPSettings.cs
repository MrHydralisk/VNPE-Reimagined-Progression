using Verse;

namespace VNPEReimaginedProgression
{
    public class VNPERPSettings : ModSettings
    {
        public bool PatchCaravanPaste = true;
        public bool SprinklerActivated = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref PatchCaravanPaste, "PatchCaravanPaste", defaultValue: true);
            Scribe_Values.Look(ref SprinklerActivated, "SprinklerActivated", defaultValue: true);
        }
    }
}

