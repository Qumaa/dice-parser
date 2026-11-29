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

        protected override Sequence<INumeric> Clone(INumeric[] clonedNodes) =>
            new NumericSequence(clonedNodes);
    }
}
