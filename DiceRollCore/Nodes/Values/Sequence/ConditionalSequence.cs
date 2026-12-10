using System;
using System.Collections;
using System.Collections.Generic;

namespace DiceRoll
{
    /// <summary>
    /// «condition ? whenTrue : whenFalse» для последовательностей. Без запасной ветви при провале условия
    /// последовательность пуста.
    /// <para>
    /// Элементы — элементы выбранной в последнем броске ветви, поэтому длина может меняться от броска к броску.
    /// </para>
    /// </summary>
    /// <typeparam name="T">Тип элементов.</typeparam>
    /// <typeparam name="TBranch">Тип ветвей: последовательность элементов или её уточнение (числовая).</typeparam>
    public abstract class ConditionalSequence<T, TBranch> : ISequence<T>
        where T : INode where TBranch : ISequence<T>
    {
        public IAssertion Condition { get; }

        public TBranch WhenTrue { get; }

        public TBranch WhenFalse { get; }

        private TBranch _current;

        private protected ConditionalSequence(IAssertion condition, TBranch whenTrue, TBranch whenFalse)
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

        public T this[int index] => _current[index];

        /// <summary>Бросаются обе ветви, чтобы у каждой было текущее значение; элементы — из выбранной.</summary>
        public void NextEvaluation()
        {
            Condition.NextEvaluation();
            WhenTrue.NextEvaluation();
            WhenFalse.NextEvaluation();

            _current = Choose();
        }

        public void Visit<TVisitor>(TVisitor visitor) where TVisitor : INodeVisitor =>
            visitor.ForSequence(this);

        public object Clone() =>
            Clone(Condition.CloneTyped(), WhenTrue.CloneTyped(), WhenFalse.CloneTyped());

        /// <summary>Такая же последовательность над другими узлами (для клонирования).</summary>
        protected abstract ConditionalSequence<T, TBranch> Clone(IAssertion condition, TBranch whenTrue,
            TBranch whenFalse);

        public IEnumerator<T> GetEnumerator() =>
            _current.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() =>
            GetEnumerator();

        private TBranch Choose() =>
            Condition.CachedEvaluation ? WhenTrue : WhenFalse;
    }

    /// <summary>
    /// «condition ? whenTrue : whenFalse» для последовательностей любых элементов: «c ? [true] : [false]».
    /// </summary>
    public sealed class ConditionalSequence<T> : ConditionalSequence<T, ISequence<T>> where T : INode
    {
        /// <summary>«condition ? whenTrue» без запасной ветви: при провале условия последовательность пуста.</summary>
        public ConditionalSequence(IAssertion condition, ISequence<T> whenTrue) :
            this(condition, whenTrue, new Sequence<T>(Array.Empty<T>())) { }

        public ConditionalSequence(IAssertion condition, ISequence<T> whenTrue, ISequence<T> whenFalse) :
            base(condition, whenTrue, whenFalse) { }

        protected override ConditionalSequence<T, ISequence<T>> Clone(IAssertion condition, ISequence<T> whenTrue,
            ISequence<T> whenFalse) =>
            new ConditionalSequence<T>(condition, whenTrue, whenFalse);
    }

    /// <summary>
    /// «condition ? whenTrue : whenFalse» для чисел: «(bool ? 4d6 : 2d6) highest». Свёртка — смесь свёрток ветвей
    /// с весами P(condition) и P(¬condition).
    /// </summary>
    public sealed class ConditionalSequence : ConditionalSequence<INumeric, INumericSequence>, INumericSequence
    {
        /// <summary>«condition ? whenTrue» без запасной ветви: при провале условия последовательность пуста.</summary>
        public ConditionalSequence(IAssertion condition, INumericSequence whenTrue) :
            this(condition, whenTrue, new NumericSequence(Array.Empty<INumeric>())) { }

        public ConditionalSequence(IAssertion condition, INumericSequence whenTrue, INumericSequence whenFalse) :
            base(condition, whenTrue, whenFalse) { }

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

        protected override ConditionalSequence<INumeric, INumericSequence> Clone(IAssertion condition,
            INumericSequence whenTrue, INumericSequence whenFalse) =>
            new ConditionalSequence(condition, whenTrue, whenFalse);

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
