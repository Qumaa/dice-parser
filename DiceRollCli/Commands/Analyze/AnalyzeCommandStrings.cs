namespace DiceRoll
{
    public abstract class AnalyzeCommandStrings
    {
        public abstract string Description { get; }

        public abstract string MaxWidthOptionDescription { get; }

        public abstract string NormalizeOptionDescription { get; }

        public abstract string Average { get; }

        public abstract string StandardDeviation { get; }

        public abstract string RollResultColumnHeader { get; }

        public abstract string ProbabilityColumnHeader { get; }
    }
}
