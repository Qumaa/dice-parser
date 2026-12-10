using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Число, сведённое из последовательности одним узлом: «4d6» — сумма четырёх костей, «2d20 highest» —
    /// единственное лучшее значение. Остаётся и последовательностью — своими элементами.
    /// </summary>
    public sealed class Composite : IComposite
    {
        private RollProbabilityDistribution _cachedDistribution;

        public INumericSequence Source { get; }

        public Aggregator Aggregator { get; }

        public Outcome CachedEvaluation { get; private set; }

        public int Count => Source.Count;

        public INumeric this[int index] => Source[index];

        public Composite(Aggregator aggregator, INumericSequence source)
        {
            ArgumentNullException.ThrowIfNull(aggregator);
            ArgumentNullException.ThrowIfNull(source);

            aggregator.Validate(source);

            Aggregator = aggregator;
            Source = source;
            CachedEvaluation = Aggregate();
        }

        public void NextEvaluation()
        {
            Source.NextEvaluation();
            CachedEvaluation = Aggregate();
        }

        public RollProbabilityDistribution GetProbabilityDistribution() =>
            _cachedDistribution ??= Aggregator.Distribute(Source);

        /// <summary>Как последовательность — элементы источника, свёрнутые с учётом его зависимостей.</summary>
        public GenericProbabilityDistribution<TState> Fold<TState>(IReducer<TState> reducer) =>
            Source.Fold(reducer);

        public bool TryGetIdenticalElements(out RollProbabilityDistribution element) =>
            Source.TryGetIdenticalElements(out element);

        public void Visit<TVisitor>(TVisitor visitor) where TVisitor : INodeVisitor =>
            visitor.ForNumeric(this);

        public object Clone() =>
            new Composite(Aggregator, Source.CloneTyped());

        public IEnumerator<INumeric> GetEnumerator() =>
            Source.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() =>
            GetEnumerator();

        private Outcome Aggregate() =>
            Aggregator.Aggregate(Source.Select(x => x.CachedEvaluation));
    }
}
