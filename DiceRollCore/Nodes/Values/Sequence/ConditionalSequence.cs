using System;
using System.Collections;
using System.Collections.Generic;

namespace DiceRoll
{
    /// <summary>
    /// «condition ? whenTrue : whenFalse» для последовательностей: «(bool ? 4d6 : 2d6) highest». Без запасной ветви
    /// при провале условия последовательность пуста.
    /// <para>
    /// Элементы — элементы выбранной в последнем броске ветви, поэтому длина может меняться от броска к броску.
    /// Свёртка — смесь свёрток ветвей с весами P(condition) и P(¬condition).
    /// </para>
    /// </summary>
    public sealed class ConditionalSequence : INumericSequence
    {
        public IAssertion Condition { get; }

        public INumericSequence WhenTrue { get; }

        public INumericSequence WhenFalse { get; }

        private INumericSequence _current;

        /// <summary>«condition ? whenTrue» без запасной ветви: при провале условия последовательность пуста.</summary>
        public ConditionalSequence(IAssertion condition, INumericSequence whenTrue) :
            this(condition, whenTrue, new NumericSequence(Array.Empty<INumeric>())) { }

        public ConditionalSequence(IAssertion condition, INumericSequence whenTrue, INumericSequence whenFalse)
        {
            ArgumentNullException.ThrowIfNull(condition);
            ArgumentNullException.ThrowIfNull(whenTrue);
            ArgumentNullException.ThrowIfNull(whenFalse);

            Condition = condition;
            WhenTrue = whenTrue;
            WhenFalse = whenFalse;
            _current = Choose();
        }

        /// <summary>Сколько элементов в ветви, выбранной в последнем броске.</summary>
        public int Count => _current.Count;

        public INumeric this[int index] => _current[index];

        /// <summary>Бросаются обе ветви, чтобы у каждой было текущее значение; элементы — из выбранной.</summary>
        public void NextEvaluation()
        {
            Condition.NextEvaluation();
            WhenTrue.NextEvaluation();
            WhenFalse.NextEvaluation();

            _current = Choose();
        }

        public GenericProbabilityDistribution<TState> Fold<TState>(IReducer<TState> reducer)
        {
            Probability condition = Condition.True;
            Dictionary<TState, Probability> states = new(reducer.Comparer);

            Add(states, WhenTrue.Fold(reducer), condition);
            Add(states, WhenFalse.Fold(reducer), condition.Inversed());

            List<ProbabilityOf<TState>> result = new();

            foreach ((TState state, Probability probability) in states)
                result.Add(new ProbabilityOf<TState>(state, probability));

            return new GenericProbabilityDistribution<TState>(result);
        }

        /// <summary>Ветви разные, и длина зависит от условия.</summary>
        public bool TryGetIdenticalElements(out RollProbabilityDistribution element)
        {
            element = null;
            return false;
        }

        public void Visit<TVisitor>(TVisitor visitor) where TVisitor : INodeVisitor =>
            visitor.ForSequence(this);

        public object Clone() =>
            new ConditionalSequence(Condition.CloneTyped(), WhenTrue.CloneTyped(), WhenFalse.CloneTyped());

        public IEnumerator<INumeric> GetEnumerator() =>
            _current.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() =>
            GetEnumerator();

        private INumericSequence Choose() =>
            Condition.CachedEvaluation ? WhenTrue : WhenFalse;

        private static void Add<TState>(Dictionary<TState, Probability> states,
            GenericProbabilityDistribution<TState> branch, Probability weight)
        {
            if (weight == Probability.Zero)
                return;

            foreach (ProbabilityOf<TState> state in branch)
            {
                Probability probability = state.Probability * weight;

                states[state.Value] = states.TryGetValue(state.Value, out Probability existing)
                    ? existing + probability
                    : probability;
            }
        }
    }
}
