// Composes imported decision widgets beneath the native kingdom overlay.
using System;
using System.IO;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.UI
{
    [PrefabExtension("KingdomDecision", "/Prefab/Window/Widget")]
    public sealed class SettlementElectionPrefabExtension : PrefabExtensionReplacePatch
    {
        private static readonly Lazy<(XmlDocument Document, bool Ready)> Fragment =
            new Lazy<(XmlDocument, bool)>(LoadFragment);

        internal static bool IsReady => Fragment.Value.Ready;
        public override string Id => "ModifiedPolitics_SettlementElection";

        public override XmlDocument GetPrefabExtension() =>
            (XmlDocument)Fragment.Value.Document?.CloneNode(true);

        /// <summary>Preserves the native root as a fallback if any managed fragment fails preflight.</summary>
        private static (XmlDocument, bool) LoadFragment()
        {
            XmlDocument fallback = null;
            try
            {
                var native = new XmlDocument();
                native.Load(Path.Combine(BasePath.Name, "Modules", "SandBox", "GUI", "Prefabs",
                    "KingdomManagement", "Decision", "KingdomDecision.xml"));
                SettlementElectionConstantsPatch.Compose(native);
                var originalRoot = RequiredElement(native, "/Prefab/Window/Widget");
                fallback = new XmlDocument();
                fallback.AppendChild(fallback.ImportNode(originalRoot, true));
                var document = (XmlDocument)fallback.CloneNode(true);
                var root = document.DocumentElement;
                var children = RequiredElement(root, "./Children");
                var title = RequiredElement(children, "./Widget[1]");
                var popup = RequiredElement(children, "./KingdomDecisionPopupWidget");

                var election = ReadWindow("SettlementElection.xml");
                Inline(election, "SettlementElectionInfoPanel", "SettlementElectionInfoPanel.xml");
                Inline(election, "SettlementElectionOptionItem", "SettlementElectionOptionItem.xml");
                RequiredElement(election, ".//ScrollablePanel/Children/*[@Id='ClipRect']");
                RequiredElement(election, ".//NavigatableListPanel[@Id='ElectionCards']//KingdomDecisionOptionWidget");
                RequiredElement(election, ".//KingdomDecisionOptionWidget//*[@Id='SealVisualWidget']");
                RequiredElement(election, ".//KingdomDecisionOptionWidget//*[@Id='StrengthWidget']");
                if (AccessTools.Field(typeof(KingdomDecisionsVM), "_refreshKingdomManagement")?.FieldType != typeof(Action))
                    throw new MissingFieldException("KingdomDecisionsVM", "_refreshKingdomManagement");

                root.SetAttribute("IsVisible", "@IsElectionOverlayVisible");
                foreach (var branch in new[] { title, popup })
                {
                    branch.SetAttribute("IsVisible", "@IsNativeElectionVisible");
                    branch.SetAttribute("IsEnabled", "@IsNativeElectionVisible");
                }

                children.AppendChild(document.ImportNode(election, true));
                return (document, true);
            }
            catch (Exception exception)
            {
                var text = new TextObject("{=MP_ElectionPrefabError}[Settlement Allocation] Could not load the election prefab. error={ERROR}");
                text.SetTextVariable("ERROR", exception.Message);
                ModLogger.FileError(text.ToString());
                return (fallback, false);
            }
        }

        private static XmlElement RequiredElement(XmlNode owner, string xpath)
        {
            var nodes = owner.SelectNodes(xpath);
            if (nodes.Count != 1 || !(nodes[0] is XmlElement element))
                throw new InvalidDataException("Expected one prefab node at " + xpath);

            return element;
        }

        internal static XmlElement ReadWindow(string name)
        {
            return RequiredElement(ReadResource(name), "/Prefab/Window/*");
        }

        internal static XmlDocument ReadResource(string name)
        {
            var document = new XmlDocument();
            document.Load(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                "SettlementAllocation", "UI", name));
            return document;
        }

        private static void Inline(XmlElement election, string placeholder, string file)
        {
            var target = RequiredElement(election, ".//" + placeholder);
            target.ParentNode.ReplaceChild(election.OwnerDocument.ImportNode(ReadWindow(file), true), target);
        }
    }

    /// <summary>Preserves native constants and supplies the namespaced constants used by inline fragments.</summary>
    [PrefabExtension("KingdomDecision", "/Prefab/Constants")]
    public sealed class SettlementElectionConstantsPatch : PrefabExtensionReplacePatch
    {
        public override string Id => "ModifiedPolitics_SettlementElectionConstants";

        public override XmlDocument GetPrefabExtension()
        {
            var native = new XmlDocument();
            native.Load(Path.Combine(BasePath.Name, "Modules", "SandBox", "GUI", "Prefabs",
                "KingdomManagement", "Decision", "KingdomDecision.xml"));
            var resource = new XmlDocument();
            resource.AppendChild(resource.ImportNode(Compose(native), true));
            return resource;
        }

        internal static XmlElement Compose(XmlDocument native)
        {
            var constants = (XmlElement)native.SelectSingleNode("/Prefab/Constants");
            var definitions = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlElement node in constants.SelectNodes("Constant"))
                definitions.Add(node.GetAttribute("Name"), node.OuterXml);

            foreach (var file in new[] { "SettlementElectionInfoPanel.xml", "SettlementElectionOptionItem.xml" })
            {
                foreach (XmlElement node in SettlementElectionPrefabExtension.ReadResource(file).SelectNodes("/Prefab/Constants/Constant"))
                {
                    var name = node.GetAttribute("Name");
                    if (definitions.TryGetValue(name, out var existing))
                    {
                        if (existing != node.OuterXml)
                            throw new InvalidDataException("Conflicting election constant " + name);
                        continue;
                    }
                    definitions.Add(name, node.OuterXml);
                    constants.AppendChild(native.ImportNode(node, true));
                }
            }
            return constants;
        }
    }
}
