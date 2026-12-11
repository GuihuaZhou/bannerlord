// Composes imported decision widgets beneath the native kingdom overlay.
using System;
using System.IO;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Presentation;
using TaleWorlds.Library;
using System.Reflection;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs;
using HarmonyLib;
using ModifiedPolitics.Tool;
using TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.Decisions;
using TaleWorlds.Localization;

namespace ModifiedPolitics.SettlementAllocation.UI
{
    [PrefabExtension("KingdomDecision", "/Prefab")]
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
                RequiredElement(native, "/Prefab/Window/Widget");
                RequiredElement(native, "/Prefab/Constants");
                fallback = new XmlDocument();
                fallback.AppendChild(fallback.ImportNode(native.DocumentElement, true));
                var document = (XmlDocument)fallback.CloneNode(true);
                var root = RequiredElement(document, "/Prefab/Window/Widget");
                var children = RequiredElement(root, "./Children");
                var title = RequiredElement(children, "./Widget[1]");
                var popup = RequiredElement(children, "./KingdomDecisionPopupWidget");

                var main = ReadResource("SettlementElection.xml");
                var info = ReadResource("SettlementElectionInfoPanel.xml");
                var cards = ReadResource("SettlementElectionOptionItem.xml");
                var election = RequiredElement(main, "/Prefab/Window/*");
                Inline(election, "SettlementElectionInfoPanel", info);
                Inline(election, "SettlementElectionOptionItem", cards);
                ComposeConstants(document, main, info, cards);
                ValidateBindings(election);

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

        internal static XmlDocument ReadResource(string name)
        {
            var document = new XmlDocument();
            document.Load(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                "SettlementAllocation", "UI", name));
            return document;
        }

        private static void Inline(XmlElement election, string placeholder, XmlDocument fragment)
        {
            var target = RequiredElement(election, ".//" + placeholder);
            target.ParentNode.ReplaceChild(election.OwnerDocument.ImportNode(RequiredElement(fragment, "/Prefab/Window/*"), true), target);
        }

        /// <summary>Validates the inline fragments before the combined replacement can be published.</summary>
        private static void ComposeConstants(XmlDocument document, params XmlDocument[] fragments)
        {
            var constants = RequiredElement(document, "/Prefab/Constants");
            var definitions = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
            foreach (XmlElement node in constants.SelectNodes("Constant"))
                definitions.Add(node.GetAttribute("Name"), node);

            foreach (var fragment in fragments)
            {
                foreach (XmlElement node in fragment.SelectNodes("/Prefab/Constants/Constant"))
                {
                    string name = node.GetAttribute("Name");
                    if (string.IsNullOrWhiteSpace(name))
                        throw new InvalidDataException("Election constant has no name.");
                    if (definitions.TryGetValue(name, out var existing))
                    {
                        if (existing.OuterXml != node.OuterXml)
                            throw new InvalidDataException("Conflicting election constant " + name);
                        continue;
                    }
                    definitions.Add(name, node);
                    constants.AppendChild(document.ImportNode(node, true));
                }
            }

            foreach (var fragment in fragments)
            {
                foreach (XmlAttribute attribute in fragment.SelectNodes("/Prefab/Window//@* | /Prefab/Constants//@*"))
                {
                    string value = attribute.Value;
                    if (value.StartsWith("*", StringComparison.Ordinal) ||
                        (value.StartsWith("!", StringComparison.Ordinal) && !definitions.ContainsKey(value.Substring(1))))
                        throw new InvalidDataException("Unresolved election resource reference " + value);
                }
            }
        }

        private static void ValidateBindings(XmlElement election)
        {
            var scroll = RequiredElement(election, @".//ScrollablePanel[@InnerPanel='ClipRect\ElectionCards']");
            RequiredElement(scroll, "./Children/*[@Id='ClipRect']/Children/*[@Id='ElectionCards']");
            RequiredElement(scroll, "./Children/*[@Id='HorizontalScrollbar']");
            var option = RequiredElement(scroll, ".//KingdomDecisionOptionWidget");
            RequiredElement(option, "./Children/*[@Id='VerticalLayoutPanel']/Children/*[@Id='SupportAndSealWidget']/Children/*[@Id='SealVisualWidget']");
            RequiredElement(option, ".//DecisionSupportStrengthListPanel[@Id='StrengthWidget' and @CurrentIndex='@CurrentSupportWeightIndex']");
            RequiredElement(option, ".//ButtonWidget[@Id='FourthStrength' and @Command.Click='ExecuteFourth' and @IsSelected='@SelectedFourth']");

            var mixin = typeof(SettlementElectionVMMixin);
            if (mixin.GetCustomAttribute<ViewModelMixinAttribute>() == null ||
                mixin.GetConstructor(new[] { typeof(KingdomDecisionsVM) }) == null)
                throw new InvalidDataException("Missing election VM mixin registration contract.");

            RequireProperties(mixin, "SettlementElection", "IsElectionOverlayVisible", "IsNativeElectionVisible");
            RequireProperties(typeof(SettlementElectionVM), "IsOpen", "IsResult", "SettlementInfo",
                "DecisionOptionsList", "DoneInputKey", "EndDecisionHint", "CanEndDecision", "RelationChangeText");
            RequireProperties(typeof(SettlementElectionOptionVM), "HasSponsor", "SponsorWeightImagePath",
                "SupportersOfThisOption", "CardBrush", "IsKingsOutcome", "Fourth", "CanFourth", "SelectedFourth", "CurrentSupportWeightIndex", "SponsorVoteWeight");
            RequireCommands(typeof(SettlementElectionVM), "ExecuteFinalSelection", "ExecuteDone");
            RequireCommands(typeof(SettlementElectionOptionVM), "ExecuteSelection", "ExecuteLight", "ExecuteStrong", "ExecuteFull", "ExecuteFourth");
            RequireCommands(typeof(SettlementElectionSupporterVM), "ExecuteBeginHint", "ExecuteEndHint");
        }

        private static void RequireProperties(Type type, params string[] names)
        {
            foreach (string name in names)
            {
                if (type.GetProperty(name)?.GetCustomAttribute<DataSourceProperty>() == null)
                    throw new MissingMemberException(type.FullName, name);
            }
        }

        private static void RequireCommands(Type type, params string[] names)
        {
            foreach (string name in names)
            {
                if (type.GetMethod(name, Type.EmptyTypes)?.ReturnType != typeof(void))
                    throw new MissingMethodException(type.FullName, name);
            }
        }
    }
}
