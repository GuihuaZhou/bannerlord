// Election presentation owns only composed XML; native VM bindings and settlement election state remain authoritative.
using System;
using System.IO;
using System.Collections.Generic;
using ModifiedPolitics.SettlementAllocation.Presentation;
using ModifiedPolitics.SettlementAllocation.Diagnostics;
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
                string nativeTitleXml = title.OuterXml;
                string nativePopupXml = popup.OuterXml;
                string nativeRootEnabled = root.GetAttribute("IsEnabled");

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
                var branch = WrapNativeElectionBranch(children, title, popup);
                var managed = (XmlElement)document.ImportNode(election, true);
                children.AppendChild(managed);
                ValidateComposedElectionBindings(root, branch, managed);
                if (title.OuterXml != nativeTitleXml || popup.OuterXml != nativePopupXml ||
                    root.GetAttribute("IsEnabled") != nativeRootEnabled)
                    throw new InvalidDataException("Native election subtree or root enable binding changed during composition.");
                ModLogger.FileInfo(new TextObject("{=MP_ElectionUiCompositionReady}[Decision UI] Found one native decision panel and the custom container. Runtime binding is not yet verified.").ToString());
                return (document, true);
            }
            catch (Exception exception)
            {
                var text = new TextObject("{=MP_ElectionPrefabError}[Settlement Allocation] Could not load the election prefab. {ERROR}. Native panel available: {FALLBACK}.");
                text.SetTextVariable("ERROR", SettlementLogText.Failure(exception));
                text.SetTextVariable("FALLBACK", new TextObject(fallback != null
                ? "{=MP_FiefFlagNativeYes}Native view available" : "{=MP_FiefFlagNativeNo}Native view unavailable"));
                ModLogger.FileError(text.ToString());
                return (fallback, false);
            }
        }

        private const string NativeBranchId = "ModifiedPoliticsNativeElectionBranch";

        /// <summary>Moves unchanged native nodes under a parent VM scope without intercepting child input.</summary>
        internal static XmlElement WrapNativeElectionBranch(XmlElement children, XmlElement title, XmlElement popup)
        {
            if (children == null || title == null || popup == null ||
                !ReferenceEquals(title.ParentNode, children) || !ReferenceEquals(popup.ParentNode, children) ||
                title.HasAttribute("DataSource") || popup.Name != "KingdomDecisionPopupWidget" ||
                popup.GetAttribute("DataSource") != "{CurrentDecision}")
                throw new InvalidDataException("Unexpected native election data source or ownership.");
            var elements = children.SelectNodes("*");
            if (elements.Count != 2 || !ReferenceEquals(elements[0], title) || !ReferenceEquals(elements[1], popup) ||
                children.OwnerDocument.SelectNodes("//*[@Id='" + NativeBranchId + "']").Count != 0)
                throw new InvalidDataException("Unexpected native election branch layout.");
            var branch = children.OwnerDocument.CreateElement("Widget");
            branch.SetAttribute("Id", NativeBranchId);
            branch.SetAttribute("WidthSizePolicy", "StretchToParent");
            branch.SetAttribute("HeightSizePolicy", "StretchToParent");
            branch.SetAttribute("IsVisible", "@IsNativeElectionVisible");
            branch.SetAttribute("IsEnabled", "@IsNativeElectionVisible");
            branch.SetAttribute("DoNotAcceptEvents", "true");
            var content = children.OwnerDocument.CreateElement("Children");
            branch.AppendChild(content);
            children.InsertBefore(branch, title);
            content.AppendChild(title);
            content.AppendChild(popup);
            return branch;
        }

        /// <summary>Rejects cross-scope visibility and misplaced branches before publishing replacement XML.</summary>
        internal static void ValidateComposedElectionBindings(XmlElement root, XmlElement branch, XmlElement managed)
        {
            var children = RequiredElement(root, "./Children");
            if (root.HasAttribute("DataSource") || root.GetAttribute("IsVisible") != "@IsElectionOverlayVisible" ||
                root.OwnerDocument.SelectNodes("/Prefab/Window/Widget").Count != 1 ||
                children.SelectNodes("*").Count != 2 ||
                !ReferenceEquals(children.SelectNodes("*")[0], branch) ||
                !ReferenceEquals(children.SelectNodes("*")[1], managed) ||
                root.OwnerDocument.SelectNodes("//*[@Id='" + NativeBranchId + "']").Count != 1 ||
                branch.GetAttribute("Id") != NativeBranchId || branch.HasAttribute("DataSource") ||
                branch.GetAttribute("IsVisible") != "@IsNativeElectionVisible" ||
                branch.GetAttribute("IsEnabled") != "@IsNativeElectionVisible")
                throw new InvalidDataException("Election root or native visibility scope mismatch.");
            var content = RequiredElement(branch, "./Children");
            var title = RequiredElement(content, "./Widget");
            var popup = RequiredElement(content, "./KingdomDecisionPopupWidget[@DataSource='{CurrentDecision}']");
            if (content.SelectNodes("*").Count != 2 || !ReferenceEquals(content.SelectNodes("*")[0], title) ||
                title.HasAttribute("DataSource") || popup.GetAttribute("Command.FinalDone") != "ExecuteDone" ||
                popup.GetAttribute("IsKingsDecisionDone") != "@IsKingsDecisionOver" ||
                root.SelectNodes(".//KingdomDecisionPopupWidget[@DataSource='{CurrentDecision}']").Count != 1 ||
                root.SelectNodes(".//KingdomDecisionPopupWidget[@DataSource='{SettlementElection}']").Count != 1 ||
                managed.Name != "KingdomDecisionPopupWidget" || managed.GetAttribute("DataSource") != "{SettlementElection}" ||
                managed.GetAttribute("IsVisible") != "@IsOpen" || managed.GetAttribute("IsEnabled") != "@IsOpen" ||
                managed.GetAttribute("IsKingsDecisionDone") != "@IsResult" || managed.GetAttribute("Command.FinalDone") != "ExecuteDone")
                throw new InvalidDataException("Election popup structure or completion binding mismatch.");
            int nativeReferences = 0, overlayReferences = 0;
            foreach (XmlAttribute attribute in root.SelectNodes(".//@*"))
            {
                if (attribute.Value.Contains("@IsNativeElectionVisible"))
                {
                    if (!ReferenceEquals(attribute.OwnerElement, branch) ||
                        (attribute.Name != "IsVisible" && attribute.Name != "IsEnabled"))
                        throw new InvalidDataException("Native election visibility crossed DataSource scope.");
                    nativeReferences++;
                }
                if (attribute.Value.Contains("@IsElectionOverlayVisible"))
                {
                    if (!ReferenceEquals(attribute.OwnerElement, root) || attribute.Name != "IsVisible")
                        throw new InvalidDataException("Election overlay visibility crossed DataSource scope.");
                    overlayReferences++;
                }
            }
            if (nativeReferences != 2 || overlayReferences != 1)
                throw new InvalidDataException("Election visibility reference count mismatch.");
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
            RequiredElement(election, ".//TextWidget[@Text='@VoteWeightText']");
            RequireTextProperties(typeof(SettlementElectionSupporterVM), "VoteWeightText");
        }

        /// <summary>Rejects numeric VM values bound to text before publishing the managed prefab; Gauntlet does not convert them.</summary>
        private static void RequireTextProperties(Type type, params string[] names)
        {
            RequireProperties(type, names);
            foreach (string name in names)
                if (type.GetProperty(name).PropertyType != typeof(string))
                    throw new InvalidDataException("Election text binding requires System.String: " + type.FullName + "." + name);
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
