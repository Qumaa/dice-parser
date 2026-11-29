using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Крайний возможный исход: берётся из распределения, а не из броска, поэтому всегда одно и то же число.
    /// <list type="bullet">
    /// <item>у числа — его крайний исход: «4d6 sum max» = 24, «10d6 max» — всегда 60;</item>
    /// <item>у последовательности — крайний исход среди всех её элементов: «4d6 max» = 6.</item>
    /// </list>
    /// Исходы с нулевой вероятностью не считаются возможными. Условное значение без запасного узла как число
    /// может быть 0, так что 0 — и его наименьший исход.
    /// </summary>
    public abstract class DistributionBound : Numeric
    {
        private readonly BoundSource _source;
        private Outcome? _bound;
        private Probability? _chance;

        private protected DistributionBound(BoundSource source) =>
            _source = source;

        /// <summary>Число или последовательность, чей крайний исход берётся.</summary>
        public INode Source => _source.Node;

        /// <summary>Сам крайний исход.</summary>
        /// <remarks>Если возможных исходов нет (последовательность пуста при любом броске), — 0.</remarks>
        public Outcome Bound => _bound ??= _source.Possible.Any() ? Select(_source.Possible) : 0;

        /// <summary>
        /// Шанс выпасть этим исходом: у числа — шанс, что оно равно ему («10d6 max» — шанс выбросить 60),
        /// у последовательности — шанс, что им выпадет хотя бы один элемент.
        /// </summary>
        public Probability Chance => _chance ??= _source.ChanceOf(Bound);

        /// <summary>Бросает и источник, чтобы у него было текущее значение; на результат бросок не влияет.</summary>
        public override void NextEvaluation()
        {
            _source.Node.NextEvaluation();
            CacheEvaluation(Bound);
        }

        public override object Clone() =>
            Clone(_source.Clone());

        /// <summary>Крайний из возможных исходов.</summary>
        protected abstract Outcome Select(IEnumerable<Outcome> possible);

        private protected abstract DistributionBound Clone(BoundSource source);

        /// <summary>Значение не случайно: единственный исход со 100%.</summary>
        protected sealed override RollProbabilityDistribution CreateProbabilityDistribution() =>
            new(Bound);

        /// <summary>Откуда берутся возможные исходы и как считается шанс крайнего.</summary>
        private protected abstract class BoundSource
        {
            public abstract INode Node { get; }

            public abstract IEnumerable<Outcome> Possible { get; }

            public abstract Probability ChanceOf(Outcome outcome);

            public abstract BoundSource Clone();

            protected static IEnumerable<Outcome> PossibleOf(RollProbabilityDistribution distribution) =>
                distribution.Where(x => x.Probability > Probability.Zero).Select(x => x.Outcome);
        }

        private protected sealed class NumericSource : BoundSource
        {
            private readonly INumeric _numeric;

            public NumericSource(INumeric numeric) =>
                _numeric = numeric ?? throw new ArgumentNullException(nameof(numeric));

            public override INode Node => _numeric;

            public override IEnumerable<Outcome> Possible => PossibleOf(_numeric.GetProbabilityDistribution());

            public override Probability ChanceOf(Outcome outcome) =>
                _numeric.GetProbabilityDistribution()
                    .Where(x => x.Outcome == outcome)
                    .Aggregate(Probability.Zero, (sum, x) => sum + x.Probability);

            public override BoundSource Clone() =>
                new NumericSource(_numeric.CloneTyped());
        }

        private protected sealed class SequenceSource : BoundSource
        {
            private readonly INumericSequence _sequence;

            public SequenceSource(INumericSequence sequence)
            {
                ArgumentNullException.ThrowIfNull(sequence);

                _sequence = sequence;
            }

            public override INode Node => _sequence;

            // the smallest and the largest value of every possible roll: the bound is the extreme of these, and folding
            // the whole sequence keeps it right for dependent elements and for a length that changes between rolls;
            // rolls without elements (an empty conditional branch) have no extremes and don't count
            public override IEnumerable<Outcome> Possible =>
                _sequence.Fold(ExtremesReducer.Instance)
                    .Where(x => x.Probability > Probability.Zero && x.Value.Exists)
                    .SelectMany(x => new[] { x.Value.Min, x.Value.Max });

            // the elements may depend on each other, so the whole sequence is folded
            public override Probability ChanceOf(Outcome outcome) =>
                _sequence.Fold(new ContainsReducer(outcome))
                    .Where(x => x.Value)
                    .Aggregate(Probability.Zero, (sum, x) => sum + x.Probability);

            public override BoundSource Clone() =>
                new SequenceSource(_sequence.CloneTyped());
        }

        /// <summary>Наименьшее и наибольшее значение одного броска последовательности.</summary>
        private readonly struct Extremes : IEquatable<Extremes>
        {
            public static readonly Extremes None = default;

            public readonly bool Exists;
            public readonly Outcome Min;
            public readonly Outcome Max;

            private Extremes(Outcome min, Outcome max)
            {
                Exists = true;
                Min = min;
                Max = max;
            }

            public Extremes With(Outcome value) =>
                Exists
                    ? new Extremes(value < Min ? value : Min, value > Max ? value : Max)
                    : new Extremes(value, value);

            public bool Equals(Extremes other) =>
                Exists == other.Exists && Min == other.Min && Max == other.Max;

            public override bool Equals(object obj) =>
                obj is Extremes other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine(Exists, Min, Max);
        }

        private sealed class ExtremesReducer : IReducer<Extremes>
        {
            public static readonly ExtremesReducer Instance = new();

            public Extremes Initial => Extremes.None;

            public IEqualityComparer<Extremes> Comparer => EqualityComparer<Extremes>.Default;

            public Extremes Step(Extremes state, Outcome value) =>
                state.With(value);
        }

        /// <summary>Выпал ли хотя бы раз заданный исход.</summary>
        private sealed class ContainsReducer : IReducer<bool>
        {
            private readonly Outcome _outcome;

            public ContainsReducer(Outcome outcome) =>
                _outcome = outcome;

            public bool Initial => false;

            public IEqualityComparer<bool> Comparer => EqualityComparer<bool>.Default;

            public bool Step(bool state, Outcome value) =>
                state || value == _outcome;
        }
    }

    /// <summary>Наименьший возможный исход: «4d6 sum min» = 4, «4d6 min» = 1.</summary>
    public sealed class DistributionMinimum : DistributionBound
    {
        /// <summary>Наименьший исход числа.</summary>
        public DistributionMinimum(INumeric source) : base(new NumericSource(source)) { }

        /// <summary>Наименьший исход среди элементов последовательности.</summary>
        public DistributionMinimum(INumericSequence source) : base(new SequenceSource(source)) { }

        private DistributionMinimum(BoundSource source) : base(source) { }

        protected override Outcome Select(IEnumerable<Outcome> possible) =>
            possible.Min();

        private protected override DistributionBound Clone(BoundSource source) =>
            new DistributionMinimum(source);
    }

    /// <summary>Наибольший возможный исход: «4d6 sum max» = 24, «4d6 max» = 6.</summary>
    public sealed class DistributionMaximum : DistributionBound
    {
        /// <summary>Наибольший исход числа.</summary>
        public DistributionMaximum(INumeric source) : base(new NumericSource(source)) { }

        /// <summary>Наибольший исход среди элементов последовательности.</summary>
        public DistributionMaximum(INumericSequence source) : base(new SequenceSource(source)) { }

        private DistributionMaximum(BoundSource source) : base(source) { }

        protected override Outcome Select(IEnumerable<Outcome> possible) =>
            possible.Max();

        private protected override DistributionBound Clone(BoundSource source) =>
            new DistributionMaximum(source);
    }
}
