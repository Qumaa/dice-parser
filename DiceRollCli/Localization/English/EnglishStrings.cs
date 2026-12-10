using DiceRoll.Interactive;

namespace DiceRoll.Localization
{
    public sealed class EnglishDiceCommandStrings : DiceCommandStrings
    {
        public override AnalyzeCommandStrings Analyze { get; } = new EnglishAnalyzeCommandStrings();

        public override RollCommandStrings Roll { get; } = new EnglishRollCommandStrings();

        public override AliasCommandStrings Alias { get; } = new EnglishAliasCommandStrings();

        public override ParseDebugCommandStrings ParseDebug { get; } = new EnglishParseDebugCommandStrings();

        public override InteractiveStrings Interactive { get; } = new EnglishInteractiveStrings();

        public override ExpressionStrings Expression { get; } = new EnglishExpressionStrings();

        public override string Description => "Start the interactive mode, or run one of the commands once";

        public override string DiceExpressionName => "Dice expression";

        public override string DiceExpressionDescription => "The expression to be evaluated";

        public override string UnderDevelopment => "This functionality is under development.";
    }

    public sealed class EnglishAnalyzeCommandStrings : AnalyzeCommandStrings
    {
        public override string Description =>
            "Evaluate the passed expression to all possible results and specify their probabilities";

        public override string MaxWidthOptionDescription =>
            "Limit the width of plots. 0, empty or negative stretches to fill the entire terminal";

        public override string NormalizeOptionDescription =>
            "Whether or not to scale the upper limit of plotted bars to the largest value or keep it fixed at 100 percent";

        public override string Average => "Average";

        public override string StandardDeviation => "Deviation";

        public override string RollResultColumnHeader => "#";

        public override string ProbabilityColumnHeader => "%";
    }

    public sealed class EnglishRollCommandStrings : RollCommandStrings
    {
        public override string Description => "Evaluate the passed expression to one result";

        public override string FailedToPass => "Failed to pass";

        public override string InputHeader => "Input";

        public override string TreeOptionDescription => "Display every step of the evaluation process as a tree";

        public override string TimesOptionDescription => "Roll the passed expression specified amount of times";

        public override string TimesOutOfRange(int times, int maxTimes) =>
            $"The roll may not be repeated {times} times. The valid range is from 1 to {maxTimes}.";
    }

    public sealed class EnglishAliasCommandStrings : AliasCommandStrings
    {
        public override string Description => "Create an alias that takes place in dice expressions";
    }

    public sealed class EnglishParseDebugCommandStrings : ParseDebugCommandStrings
    {
        public override string Description =>
            "Parse the passed expression with the grammar engine and display the syntax tree";

        public override string InputHeader => "Input";

        public override string AmbiguousHeader => "Ambiguous input, possible readings";

        public override string ReadingHeader => "Reading";

        public override string Missing => "(missing)";

        public override string Default => "(default)";

        public override string List => "list";

        public override string Sequence => "sequence";
    }

    public sealed class EnglishInteractiveStrings : InteractiveStrings
    {
        public override string Prompt => "> ";

        public override string Welcome =>
            "Type a command without 'dice' in front: 'roll 2d6', 'analyze 4d6 highest 3'. " +
            "'--help' lists the commands, 'exit' leaves.";

        public override string KeysHint =>
            "Enter — run · Tab — complete · ↑/↓ — previous input · PgUp/PgDn — scroll · Esc — clear · " +
            "Ctrl+C or 'exit' — quit";

        public override string ExitDescription => "Leave the interactive mode";

        public override string MoreHints(int count) =>
            $"… and {count} more";

        public override string Unavailable =>
            "The interactive mode needs a terminal: the input or output is redirected, " +
            "or the console doesn't support ANSI sequences. Pass a command instead, e.g. 'dice roll 2d6'.";
    }
}
