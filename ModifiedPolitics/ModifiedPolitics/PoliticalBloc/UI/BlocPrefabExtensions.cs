// Kingdom navigation only. UIExtenderEx reads both fragments beside the module DLL.
using System.IO;
using System.Xml;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs;

namespace ModifiedPolitics.PoliticalBloc.UI
{
    [PrefabExtension("KingdomManagement", "descendant::ButtonWidget[@Id='DiplomacyTabButton']")]
    public sealed class BlocTabExtension : PrefabExtensionInsertAsSiblingPatch
    {
        public override string Id => "ModifiedPolitics_BlocTab";
        public override InsertType Type => InsertType.Prepend;

        /// <summary>Insert the tab alongside Offices before Diplomacy.</summary>
        public override XmlDocument GetPrefabExtension() => Load("BlocTab.xml");

        /// <summary>Resolve the packaged UI without depending on the game's working directory.</summary>
        internal static XmlDocument Load(string file)
        {
            var document = new XmlDocument();
            document.Load(Path.Combine(Path.GetDirectoryName(typeof(BlocTabExtension).Assembly.Location),
                "PoliticalBloc", "UI", file));
            return document;
        }
    }

    [PrefabExtension("KingdomManagement", "descendant::DiplomacyPanel[@Id='DiplomacyPanel']")]
    public sealed class BlocPanelExtension : PrefabExtensionInsertAsSiblingPatch
    {
        public override string Id => "ModifiedPolitics_BlocPanel";
        public override InsertType Type => InsertType.Append;

        /// <summary>Keep bottom controls outside the custom panel.</summary>
        public override XmlDocument GetPrefabExtension() => BlocTabExtension.Load("BlocPanel.xml");
    }
}
