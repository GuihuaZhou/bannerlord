// ModifiedPolitics global preferences belong to MCM. Campaign membership remains in the bloc ledger.
using MCM.Abstractions.Attributes;
using MCM.Abstractions.Attributes.v2;
using MCM.Abstractions.Base.Global;
using MCM.Common;
using ModifiedPolitics.Tool;
using TaleWorlds.Localization;

namespace ModifiedPolitics.Utils
{
    /// <summary>
    /// Player-facing settings owned exclusively by ModifiedPolitics.
    /// </summary>
    public sealed class Settings : AttributeGlobalSettings<Settings>
    {
        public override string Id => "ModifiedPoliticsSettings";
        public override string DisplayName => new TextObject(
            "{=MP_Settings_DisplayName}Modified Politics").ToString();
        public override string FolderName => "ModifiedPolitics";
        public override string FormatType => "json2";

        /// <summary>
        /// Controls only messages emitted by ModifiedPolitics. The setting is
        /// read for every message and therefore does not require a restart.
        /// </summary>
        [SettingPropertyGroup(
            "{=MP_Logging_Group}Logging",
            GroupOrder = 0)]
        [SettingPropertyDropdown(
            "{=MP_MinLogLevel}Minimum log level",
            Order = 0,
            RequireRestart = false,
            HintText =
                "{=MP_MinLogLevel_Desc}Only messages at or above this level are displayed. Disabled hides every ModifiedPolitics message.")]
        public Dropdown<LogLevel> MinLogLevel { get; set; } =
            new Dropdown<LogLevel>(
                new[]
                {
                    LogLevel.Debug,
                    LogLevel.Info,
                    LogLevel.Notice,
                    LogLevel.Warn,
                    LogLevel.Error,
                    LogLevel.Disabled
                },
                selectedIndex: 2);

        /// <summary>
        /// Enables or disables persistent file output independently from the
        /// in-game message threshold. This setting is applied immediately.
        /// </summary>
        [SettingPropertyGroup(
            "{=MP_Logging_Group}Logging",
            GroupOrder = 0)]
        [SettingPropertyBool(
            "{=MP_EnableFileLogging}Write logs to file",
            Order = 1,
            RequireRestart = false,
            HintText =
                "{=MP_EnableFileLogging_Desc}When enabled, ModifiedPolitics writes diagnostic messages to its log file in Documents.")]
        public bool EnableFileLogging { get; set; } = true;

        /// <summary>
        /// Controls the independent persistent ModifiedPolitics log. Keeping
        /// this below the display threshold permits detailed diagnostics
        /// without flooding the in-game message feed.
        /// </summary>
        [SettingPropertyGroup(
            "{=MP_Logging_Group}Logging",
            GroupOrder = 0)]
        [SettingPropertyDropdown(
            "{=MP_FileMinLogLevel}File log level",
            Order = 2,
            RequireRestart = false,
            HintText =
                "{=MP_FileMinLogLevel_Desc}Messages at or above this level are written to the ModifiedPolitics log file. Disabled turns off file logging.")]
        public Dropdown<LogLevel> FileMinLogLevel { get; set; } =
            new Dropdown<LogLevel>(
                new[]
                {
                    LogLevel.Debug,
                    LogLevel.Info,
                    LogLevel.Notice,
                    LogLevel.Warn,
                    LogLevel.Error,
                    LogLevel.Disabled
                },
                selectedIndex: 1);

        /// <summary>Extends fief diagnostics to foreign kingdoms without changing in-game notifications.</summary>
        [SettingPropertyGroup(
            "{=MP_Logging_Group}Logging",
            GroupOrder = 0)]
        [SettingPropertyBool(
            "{=MP_LogAllKingdomFiefs}Log fief allocations for all kingdoms",
            Order = 3,
            RequireRestart = false,
            HintText =
                "{=MP_LogAllKingdomFiefs_Desc}Write all kingdoms' fief allocations to the log file, even when you have no kingdom. Turn off to record only your kingdom. Set the file log level to Debug for individual ballots. In-game notices are unchanged.")]
        public bool LogAllKingdomFiefs { get; set; } = true;

        [SettingPropertyGroup("{=MP_Logging_Group}Logging", GroupOrder = 0)]
        [SettingPropertyBool("{=MP_BlocAll}Log political blocs in all kingdoms", Order = 4,
            RequireRestart = false, HintText = "{=MP_BlocAllHint}Include foreign blocs and their fief meetings in the file even when you have no kingdom. Disable to log only your kingdom.")]
        public bool LogAllKingdomBlocs { get; set; } = true;

        [SettingPropertyGroup("{=MP_Logging_Group}Logging", GroupOrder = 0)]
        [SettingPropertyBool("{=MP_BlocDetail}Log political bloc decisions", Order = 5,
            RequireRestart = false, HintText = "{=MP_BlocDetailHint}Enable Debug file logging to see power, diplomacy, point adjustments and admissions. Logging all realms produces large files.")]
        public bool LogBlocDecisionDetails { get; set; }

        [SettingPropertyGroup("{=MP_Logging_Group}Logging", GroupOrder = 0)]
        [SettingPropertyBool("{=MP_BlocFormula}Log detailed bloc calculations", Order = 6,
            RequireRestart = false, HintText = "{=MP_BlocFormulaHint}With Debug file logging and bloc decisions enabled, include individual clan and kingdom comparisons. This increases file size.")]
        public bool LogBlocCalculations { get; set; }

        /// <summary>Record bargaining independently of weekly bloc evaluation, only in Debug files.</summary>
        [SettingPropertyGroup("{=MP_Logging_Group}Logging", GroupOrder = 0)]
        [SettingPropertyBool("{=MP_BlocCouncilDetails}Log fief council details", Order = 7,
            RequireRestart = false, HintText = "{=MP_BlocCouncilDetailsHint}Debug file logs show fief stances in the player's kingdom. Enable to include stance calculations, correlated offer evaluations, factor scores, alternatives and package comparisons. Disabling retains stance results, Info summaries, warnings and errors.")]
        public bool LogFiefCouncilDetails { get; set; } = true;

        /// <summary>Sample only at session launch so changing the preference never mutates a running campaign.</summary>
        [SettingPropertyGroup("{=MP_BlocSettingsGroup}Political blocs", GroupOrder = 1)]
        [SettingPropertyBool("{=MP_BlocStartupReset}Reset all political blocs on campaign start or load", Order = 0,
            RequireRestart = false, HintText = "{=MP_BlocStartupResetHint}While enabled, every new or loaded campaign dissolves all kingdoms' blocs and rebuilds royal blocs under confirmed rulers. Saving records the reset. Turning this off cannot restore lost memberships.")]
        public bool DissolveAllBlocsOnStartup { get; set; } = false;
    }
}
