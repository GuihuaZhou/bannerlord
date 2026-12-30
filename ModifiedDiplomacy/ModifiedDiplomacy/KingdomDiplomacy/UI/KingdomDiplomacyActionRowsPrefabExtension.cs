// Replace only the native proposal list. The native panel retains its selection and detail bindings.
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs;
using System.IO;
using System.Xml;

namespace ModifiedDiplomacy.KingdomDiplomacy.UI
{
    [PrefabExtension("DiplomacyPanel", "descendant::Widget/Children/ListPanel[@DataSource='{Actions}']")]
    public sealed class KingdomNegotiationButtonExtension : PrefabExtensionReplacePatch
    {
        public override string Id => "ModifiedDiplomacy_NegotiationButton";

        /// <summary>Keep the native bottom anchor and visibility gate around the single negotiation action.</summary>
        public override XmlDocument GetPrefabExtension()
        {
            var document = new XmlDocument();
            document.Load(Path.Combine(Path.GetDirectoryName(typeof(KingdomNegotiationButtonExtension).Assembly.Location),
                "KingdomDiplomacy", "UI", "KingdomNegotiationButton.xml"));
            return document;
        }
    }
}
