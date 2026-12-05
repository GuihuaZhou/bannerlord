// Inserts the fief-specific modal alongside the native kingdom decision widget.
using System;
using System.Collections.Generic;
using ModifiedPolitics.Tool;
using TaleWorlds.Localization;
using System.IO;
using PatchAttribute = Bannerlord.UIExtenderEx.Prefabs2.PrefabExtensionSetAttributePatch.Attribute;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace ModifiedPolitics.SettlementAllocation.UI
{
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children")]
    public sealed class SettlementElectionPrefabExtension : PrefabExtensionInsertPatch
    {
        private static readonly Lazy<XmlDocument> Fragment = new Lazy<XmlDocument>(LoadFragment);
        internal static bool IsReady => Fragment.Value != null;
        public override InsertType Type => InsertType.Child;
        public override int Index => 2;

        [PrefabExtensionXmlNode(false)]
        public XmlNode Content => Fragment.Value?.DocumentElement?.CloneNode(true);

        private static XmlDocument LoadFragment()
        {
            try
            {
                var document = new XmlDocument();
                document.Load(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                    "SettlementAllocation", "UI", "SettlementElection.xml"));
                if (document.DocumentElement?.Name != "Widget")
                    throw new InvalidDataException("Election prefab root must be a Widget.");

                return document;
            }
            catch (Exception exception)
            {
                var text = new TextObject("{=MP_ElectionPrefabError}[Settlement Allocation] Could not load the election prefab. error={ERROR}");
                text.SetTextVariable("ERROR", exception.GetType().Name);
                ModLogger.FileError(text.ToString());
                return null;
            }
        }
    }

    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget")]
    public sealed class SettlementElectionOverlayVisibilityPatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsElectionOverlayVisible") };
    }

    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children/Widget[1]")]
    public sealed class SettlementElectionNativeTitlePatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsNativeElectionVisible") };
    }

    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children/KingdomDecisionPopupWidget")]
    public sealed class SettlementElectionNativePanelPatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsNativeElectionVisible") };
    }
}
