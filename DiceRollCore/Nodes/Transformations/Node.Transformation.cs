namespace DiceRoll
{
    public static partial class Node
    {
        public static partial class Operator
        {
            public static INumeric Add(INumeric left, INumeric right) =>
                new Combination(left, right, CombinationType.Add);

            public static INumeric Subtract(INumeric left, INumeric right) =>
                new Combination(left, right, CombinationType.Subtract);

            public static INumeric Multiply(INumeric left, INumeric multiplier) =>
                new Combination(left, multiplier, CombinationType.Multiply);

            public static INumeric DivideRoundDown(INumeric dividend, INumeric divisor) =>
                new Combination(dividend, divisor, CombinationType.DivideRoundDownwards);

            public static INumeric DivideRoundUp(INumeric dividend, INumeric divisor) =>
                new Combination(dividend, divisor, CombinationType.DivideRoundUpwards);

            public static INumeric SelectHighest(INumeric left, INumeric right) =>
                Value.Highest(left, right);

            public static INumeric SelectLowest(INumeric left, INumeric right) =>
                Value.Lowest(left, right);

            public static INumeric Negate(INumeric node) =>
                new Negation(node);

            /// <summary>Наименьший возможный исход <paramref name="node"/>: «4d6 sum min» = 4.</summary>
            public static DistributionBound Minimum(INumeric node) =>
                new DistributionMinimum(node);

            /// <summary>Наибольший возможный исход <paramref name="node"/>: «4d6 sum max» = 24.</summary>
            public static DistributionBound Maximum(INumeric node) =>
                new DistributionMaximum(node);

            /// <summary>Наименьший возможный исход среди элементов <paramref name="sequence"/>: «4d6 min» = 1.</summary>
            public static DistributionBound MinimumOfElements(INumericSequence sequence) =>
                new DistributionMinimum(sequence);

            /// <summary>Наибольший возможный исход среди элементов <paramref name="sequence"/>: «4d6 max» = 6.</summary>
            public static DistributionBound MaximumOfElements(INumericSequence sequence) =>
                new DistributionMaximum(sequence);
        }
    }
}
