// Inserts the fief-specific modal alongside the native kingdom decision widget.
using System;
using System.Collections.Generic;
using ModifiedPolitics.Tool;
using TaleWorlds.Localization;
using System.IO;
using PatchAttribute = Bannerlord.UIExtenderEx.Prefabs2.PrefabExtensionSetAttributePatch.Attribute;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace ModifiedPolitics.SettlementAllocation.UI
{
#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children")]
#endif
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

                var native = new XmlDocument();
                native.Load(Path.Combine(BasePath.Name, "Modules", "SandBox", "GUI", "Prefabs",
                    "KingdomManagement", "Decision", "KingdomDecision.xml"));
                foreach (string xpath in new[] { "/Prefab/Window/Widget", "/Prefab/Window/Widget/Children",
                    "/Prefab/Window/Widget/Children/Widget[1]",
                    "/Prefab/Window/Widget/Children/KingdomDecisionPopupWidget" })
                {
                    if (native.SelectNodes(xpath).Count != 1)
                        throw new InvalidDataException("Expected exactly one native widget at " + xpath);
                }

                if (AccessTools.Field(typeof(KingdomDecisionsVM), "_refreshKingdomManagement")?.FieldType != typeof(Action))
                    throw new MissingFieldException("KingdomDecisionsVM", "_refreshKingdomManagement");

                return document;
            }
            catch (Exception exception)
            {
                var text = new TextObject("{=MP_ElectionPrefabError}[Settlement Allocation] Could not load the election prefab. error={ERROR}");
                text.SetTextVariable("ERROR", exception.Message);
                ModLogger.FileError(text.ToString());
                return null;
            }
        }
    }

#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget")]
#endif
    public sealed class SettlementElectionOverlayVisibilityPatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsElectionOverlayVisible") };
    }

#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children/Widget[1]")]
#endif
    public sealed class SettlementElectionNativeTitlePatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsNativeElectionVisible") };
    }

#if SETTLEMENT_ALLOCATION_PHASE_ONE_TEST
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget/Children/KingdomDecisionPopupWidget")]
#endif
    public sealed class SettlementElectionNativePanelPatch : PrefabExtensionSetAttributePatch
    {
        public override List<PatchAttribute> Attributes =>
            new List<PatchAttribute> { new PatchAttribute("IsVisible", "@IsNativeElectionVisible") };
    }
}
