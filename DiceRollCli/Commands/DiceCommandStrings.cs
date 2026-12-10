using DiceRoll.Interactive;

namespace DiceRoll
{
    /// <summary>Все строки интерфейса одного языка: общие и по командам.</summary>
    public abstract class DiceCommandStrings
    {
        public abstract AnalyzeCommandStrings Analyze { get; }

        public abstract RollCommandStrings Roll { get; }

        public abstract AliasCommandStrings Alias { get; }

        public abstract ParseDebugCommandStrings ParseDebug { get; }

        public abstract InteractiveStrings Interactive { get; }

        public abstract ExpressionStrings Expression { get; }

        public abstract string Description { get; }

        public abstract string DiceExpressionName { get; }

        public abstract string DiceExpressionDescription { get; }

        public abstract string UnderDevelopment { get; }
    }
}
