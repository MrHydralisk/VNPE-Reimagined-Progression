using RimWorld;
using UnityEngine;
using Verse;

namespace VNPEReimaginedProgression
{
    public class VNPERPMod : Mod
    {
        public static VNPERPSettings Settings { get; private set; }

        private float prevHeight = float.MaxValue;
        private Vector2 scrollPos;

        public VNPERPMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<VNPERPSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            base.DoSettingsWindowContents(inRect);
            Rect rect = new Rect(0f, 0f, inRect.width - 20f, prevHeight);
            Widgets.BeginScrollView(inRect, ref scrollPos, rect);
            Listing_Standard options = new Listing_Standard();
            options.maxOneColumn = true;
            options.Begin(rect);
            options.CheckboxLabeled("VNPEReimaginedProgression.Settings.PatchCaravanPaste".Translate().RawText, ref Settings.PatchCaravanPaste);
            options.CheckboxLabeled("VNPEReimaginedProgression.Settings.SprinklerActivated".Translate().RawText, ref Settings.SprinklerActivated);
            prevHeight = options.CurHeight;
            options.End();
            Widgets.EndScrollView();
        }

        public override string SettingsCategory()
        {
            return "VNPEReimaginedProgression.Settings.Title".Translate().RawText;
        }
    }
}
