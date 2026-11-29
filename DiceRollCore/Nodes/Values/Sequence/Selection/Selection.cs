using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Лучшие <see cref="Requested"/> значений последовательности <see cref="Source"/> — тоже последовательность,
    /// отсортированная от лучшего к худшему: «4d6 highest 3» = [6, 5, 3].
    /// <para>
    /// Элементы — проекции «i-е лучшее значение»: их значения берутся из последнего броска выбора, а вероятности —
    /// из распределения наборов лучших значений, поэтому зависимость между ними учитывается. Длина источника может
    /// меняться от броска к броску (условные ветви), и тогда выбрано меньше значений.
    /// </para>
    /// </summary>
    public abstract class Selection : INumericSequence
    {
        private readonly List<SelectedNumeric> _elements = new();
        private readonly List<RollProbabilityDistribution> _elementDistributions = new();
        private int[] _selected = Array.Empty<int>();
        private readonly IComparer<Outcome> _order;
        private GenericProbabilityDistribution<OutcomeSet> _joint;

        public INumericSequence Source { get; }

        /// <summary>Сколько значений выбрать; если в источнике меньше, выбираются все.</summary>
        public int Requested { get; }

        /// <summary>Сколько значений выбрано в последнем броске: длина источника может меняться (условные ветви).</summary>
        public int Count => _selected.Length;

        public INumeric this[int index] =>
            index >= 0 && index < Count ? ElementAt(index) : throw new ArgumentOutOfRangeException(nameof(index));

        protected Selection(INumericSequence source, int count)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

            Source = source;
            Requested = count;
            _order = Comparer<Outcome>.Create(Compare);

            Select();
        }

        /// <summary>Идёт ли <paramref name="value"/> раньше <paramref name="other"/>, то есть лучше ли оно.</summary>
        protected abstract bool Precedes(Outcome value, Outcome other);

        /// <summary>Такой же выбор над другим источником (для клонирования).</summary>
        protected abstract Selection Clone(INumericSequence source);

        public void NextEvaluation()
        {
            Source.NextEvaluation();
            Select();
        }

        /// <summary>
        /// Свёртка выбранных значений, поданных от лучшего к худшему. Для одинаковых независимых костей — по исходам
        /// (<see cref="PoolFold"/>), иначе — через распределение наборов лучших значений.
        /// </summary>
        public GenericProbabilityDistribution<TState> Fold<TState>(IReducer<TState> reducer) =>
            Source.TryGetIdenticalElements(out RollProbabilityDistribution element)
                ? PoolFold.KeepBest(element, Source.Count, Requested, _order, reducer)
                : reducer.FoldEach(Joint, static set => set.Values);

        /// <summary>Выбранные значения зависят друг от друга.</summary>
        public bool TryGetIdenticalElements(out RollProbabilityDistribution element)
        {
            element = null;
            return false;
        }

        public void Visit<TVisitor>(TVisitor visitor) where TVisitor : INodeVisitor =>
            visitor.ForSequence(this);

        public object Clone() =>
            Clone(Source.CloneTyped());

        public IEnumerator<INumeric> GetEnumerator() =>
            Enumerable.Range(0, Count).Select(ElementAt).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() =>
            GetEnumerator();

        /// <summary>Распределение наборов лучших значений (каждый отсортирован от лучшего к худшему).</summary>
        private GenericProbabilityDistribution<OutcomeSet> Joint =>
            _joint ??= Source.Fold(new KeepReducer(Requested, Precedes));

        private int Compare(Outcome value, Outcome other) =>
            Precedes(value, other) ? -1 :
            Precedes(other, value) ? 1 :
            0;

        // OrderBy is stable: among equal values the earlier element of the source is selected
        private void Select()
        {
            _selected = Enumerable.Range(0, Source.Count)
                .OrderBy(i => Source[i].CachedEvaluation, _order)
                .Take(Requested)
                .ToArray();
        }

        private INumeric ElementAt(int index)
        {
            while (_elements.Count <= index)
            {
                _elements.Add(new SelectedNumeric(this, _elements.Count));
                _elementDistributions.Add(null);
            }

            return _elements[index];
        }

        /// <summary>
        /// Распределение i-го лучшего значения. Если источник бывает короче (условные ветви), элемента в части
        /// бросков нет, и вероятности в сумме дают шанс того, что он есть.
        /// </summary>
        private RollProbabilityDistribution ElementDistribution(int index) =>
            _elementDistributions[index] ??= Fold(new NthValueReducer(index))
                .Where(x => x.Value.Found)
                .GroupBy(x => x.Value.Value, Outcome.EqualityComparer)
                .OrderBy(x => x.Key, Outcome.RelationalComparer)
                .Select(x => new Roll(x.Key, x.Aggregate(Probability.Zero, (sum, y) => sum + y.Probability)))
                .ToRollProbabilityDistribution();

        /// <summary>i-е лучшее значение и его распределение (i-я порядковая статистика источника).</summary>
        private sealed class SelectedNumeric : INumeric
        {
            private readonly Selection _owner;
            private readonly int _index;

            public SelectedNumeric(Selection owner, int index)
            {
                _owner = owner;
                _index = index;
            }

            public Outcome CachedEvaluation => _owner.Source[_owner._selected[_index]].CachedEvaluation;

            /// <summary>Бросает весь выбор: значение элемента зависит от всех элементов источника.</summary>
            public void NextEvaluation() =>
                _owner.NextEvaluation();

            public RollProbabilityDistribution GetProbabilityDistribution() =>
                _owner.ElementDistribution(_index);

            public void Visit<T>(T visitor) where T : INodeVisitor =>
                visitor.ForNumeric(this);

            /// <summary>Тот же элемент независимой копии выбора: без своего выбора у элемента нет значения.</summary>
            public object Clone() =>
                ((Selection)_owner.Clone())[_index];
        }
    }

    /// <summary>Лучшие — наибольшие: «4d6 highest 3».</summary>
    public sealed class KeepHighest : Selection
    {
        public KeepHighest(INumericSequence source, int count) : base(source, count) { }

        protected override bool Precedes(Outcome value, Outcome other) =>
            value > other;

        protected override Selection Clone(INumericSequence source) =>
            new KeepHighest(source, Requested);
    }

    /// <summary>Лучшие — наименьшие: «4d6 lowest 3».</summary>
    public sealed class KeepLowest : Selection
    {
        public KeepLowest(INumericSequence source, int count) : base(source, count) { }

        protected override bool Precedes(Outcome value, Outcome other) =>
            value < other;

        protected override Selection Clone(INumericSequence source) =>
            new KeepLowest(source, Requested);
    }
}
