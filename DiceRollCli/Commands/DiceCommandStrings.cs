using DiceRoll.Interactive;

namespace DiceRoll
{
    public sealed class DiceCommandStrings
    {
        public const string WIP = "This functionality is under development.";

        public readonly AnalyzeCommandStrings Analyze = new();
        public readonly RollCommandStrings Roll = new();
        public readonly AliasCommandStrings Alias = new();
        public readonly ParseDebugCommandStrings ParseDebug = new();
        public readonly InteractiveStrings Interactive = new();

        public readonly string Description = "Start the interactive mode, or run one of the commands once";
        public readonly string DiceExpressionName = "Dice expression";
        public readonly string DiceExpressionDescription = "The expression to be evaluated";
    }
}
