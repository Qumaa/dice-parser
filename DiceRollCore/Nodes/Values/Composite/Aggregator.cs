using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>Как <see cref="Composite"/> сводит последовательность к одному числу.</summary>
    public abstract class Aggregator
    {
        /// <summary>Итог по выпавшим значениям элементов.</summary>
        public abstract Outcome Aggregate(IEnumerable<Outcome> values);

        /// <summary>Распределение итога по всей последовательности (с учётом зависимостей между её элементами).</summary>
        public abstract RollProbabilityDistribution Distribute(INumericSequence source);

        /// <summary>Проверяет, что последовательность подходит агрегатору (например, по длине).</summary>
        public virtual void Validate(INumericSequence source) { }
    }

    /// <summary>Агрегатор как свёртка: итог — функция от состояния после всех элементов.</summary>
    public abstract class Aggregator<TState> : Aggregator, IReducer<TState>
    {
        public abstract TState Initial { get; }

        public abstract IEqualityComparer<TState> Comparer { get; }

        public abstract TState Step(TState state, Outcome value);

        protected abstract Outcome Result(TState state);

        public sealed override Outcome Aggregate(IEnumerable<Outcome> values) =>
            Result(this.Reduce(values));

        public sealed override RollProbabilityDistribution Distribute(INumericSequence source) =>
            source.Fold(this).ToRollProbabilityDistribution(Result);
    }

    /// <summary>Сумма элементов: «4d6», «[1, d4] sum».</summary>
    public sealed class Total : Aggregator<Outcome>
    {
        public override Outcome Initial => 0;

        public override IEqualityComparer<Outcome> Comparer => Outcome.EqualityComparer;

        public override Outcome Step(Outcome state, Outcome value) =>
            state + value;

        protected override Outcome Result(Outcome state) =>
            state;
    }

    /// <summary>
    /// Единственный элемент последовательности как число: так читается выбор одного значения
    /// («2d20 highest» — это «2d20 highest 1»). Если элементов нет (условная ветвь без запасной), — 0, как у
    /// условного числа без запасного узла.
    /// </summary>
    public sealed class OnlyElement : Aggregator<Outcome>
    {
        public override Outcome Initial => 0;

        public override IEqualityComparer<Outcome> Comparer => Outcome.EqualityComparer;

        public override Outcome Step(Outcome state, Outcome value) =>
            value;

        protected override Outcome Result(Outcome state) =>
            state;

        public override void Validate(INumericSequence source)
        {
            if (source.Count > 1)
                throw new ArgumentException($"The sequence must have at most one element, but it has {source.Count}.",
                    nameof(source));
        }
    }
}
