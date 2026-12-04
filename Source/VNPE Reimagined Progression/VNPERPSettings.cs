using Verse;

namespace VNPEReimaginedProgression
{
    public class VNPERPSettings : ModSettings
    {
        public bool PatchCaravanPaste = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref PatchCaravanPaste, "PatchCaravanPaste", defaultValue: true);
        }
    }
}

