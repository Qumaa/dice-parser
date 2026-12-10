using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>Последовательность независимых чисел: [a, b], d6 : 3, кости из 4d6.</summary>
    public sealed class NumericSequence : Sequence<INumeric>, INumericSequence
    {
        public NumericSequence(IEnumerable<INumeric> nodes) : base(nodes) { }

        public NumericSequence(INumeric node, int repetitionTimes) : base(node, repetitionTimes) { }

        public GenericProbabilityDistribution<TState> Fold<TState>(IReducer<TState> reducer) =>
            reducer.Fold(_nodes.Select(x => x.GetProbabilityDistribution()));

        private bool? _identical;

        public bool TryGetIdenticalElements(out RollProbabilityDistribution element)
        {
            element = _nodes.Length > 0 ? _nodes[0].GetProbabilityDistribution() : null;

            _identical ??= element is not null && _nodes.Skip(1).All(x => SameDistribution(x.GetProbabilityDistribution(),
                _nodes[0].GetProbabilityDistribution()));

            return _identical.Value;
        }

        protected override Sequence<INumeric> Clone(INumeric[] clonedNodes) =>
            new NumericSequence(clonedNodes);

        private static bool SameDistribution(RollProbabilityDistribution left, RollProbabilityDistribution right) =>
            ReferenceEquals(left, right) ||
            left.SequenceEqual(right, RollComparer.Instance);

        private sealed class RollComparer : IEqualityComparer<Roll>
        {
            public static readonly RollComparer Instance = new();

            public bool Equals(Roll left, Roll right) =>
                left.Outcome == right.Outcome && left.Probability == right.Probability;

            public int GetHashCode(Roll roll) =>
                roll.Outcome.GetHashCode();
        }
    }
}
