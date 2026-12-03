using System.Collections.Generic;
using Verse;

namespace VNPEReimaginedProgression
{
    public class CompProperties_NutrientPastePrinter : CompProperties
    {
        public int ticksPerProduction = 150;
        public List<NutrientPastePrinterOption> options;

        public CompProperties_NutrientPastePrinter()
        {
            compClass = typeof(CompNutrientPastePrinter);
        }
    }
}
