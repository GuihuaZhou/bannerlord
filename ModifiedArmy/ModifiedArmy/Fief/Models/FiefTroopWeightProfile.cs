// Feudal troop XML presets are immutable and never saved; settlement instances copy their effective weights.
using System;
using TaleWorlds.CampaignSystem;

namespace ModifiedArmy.Models.Fief
{
    public sealed class FiefTroopWeightProfile
    {
        public FiefTroopWeightProfile(CharacterObject troop, int defaultWeight,
            int qualityWeight, int quantityWeight)
        {
            Troop = troop;
            DefaultWeight = defaultWeight;
            QualityWeight = qualityWeight;
            QuantityWeight = quantityWeight;
        }

        public CharacterObject Troop { get; }
        public int DefaultWeight { get; }
        public int QualityWeight { get; }
        public int QuantityWeight { get; }

        public int GetWeight(FiefWeightMode mode) => mode switch
        {
            FiefWeightMode.Default => DefaultWeight,
            FiefWeightMode.Quality => QualityWeight,
            FiefWeightMode.Quantity => QuantityWeight,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }
}
