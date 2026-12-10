using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>Набор значений, отсортированный от лучшего к худшему; равны наборы с одинаковыми значениями.</summary>
    internal sealed class OutcomeSet
    {
        public static readonly OutcomeSet Empty = new(Array.Empty<Outcome>());

        public static IEqualityComparer<OutcomeSet> EqualityComparer { get; } = new SetEqualityComparer();

        private readonly Outcome[] _values;

        public OutcomeSet(Outcome[] values) =>
            _values = values;

        public int Count => _values.Length;

        public Outcome this[int index] => _values[index];

        public IEnumerable<Outcome> Values => _values;

        private sealed class SetEqualityComparer : IEqualityComparer<OutcomeSet>
        {
            public bool Equals(OutcomeSet left, OutcomeSet right) =>
                ReferenceEquals(left, right) ||
                left is not null && right is not null && left._values.SequenceEqual(right._values);

            public int GetHashCode(OutcomeSet set)
            {
                HashCode hash = new();

                foreach (Outcome value in set._values)
                    hash.Add(value);

                return hash.ToHashCode();
            }
        }
    }

    /// <summary>Свёртка в набор из не более чем <c>count</c> лучших значений.</summary>
    internal sealed class KeepReducer : IReducer<OutcomeSet>
    {
        public delegate bool PrecedenceDelegate(Outcome value, Outcome other);

        private readonly int _count;
        private readonly PrecedenceDelegate _precedes;

        public KeepReducer(int count, PrecedenceDelegate precedes)
        {
            _count = count;
            _precedes = precedes;
        }

        public OutcomeSet Initial => OutcomeSet.Empty;

        public IEqualityComparer<OutcomeSet> Comparer => OutcomeSet.EqualityComparer;

        public OutcomeSet Step(OutcomeSet state, Outcome value)
        {
            int position = 0;

            while (position < state.Count && !_precedes(value, state[position]))
                position++;

            // worse than every kept value of a full set
            if (position == _count)
                return state;

            Outcome[] values = new Outcome[Math.Min(state.Count + 1, _count)];

            for (int i = 0, source = 0; i < values.Length; i++)
                values[i] = i == position ? value : state[source++];

            return new OutcomeSet(values);
        }
    }
}
