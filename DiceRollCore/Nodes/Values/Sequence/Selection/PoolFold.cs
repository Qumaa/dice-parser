using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Свёртка лучших значений из одинаковых независимых костей, по исходам, а не по костям: исходы перебираются
    /// от лучшего к худшему, и на каждом выбирается, сколько из оставшихся костей им выпало (биномиально, с
    /// вероятностью исхода среди ещё не перебранных). Состояние — «сколько костей осталось, сколько значений уже
    /// взято, состояние следующей свёртки», так что наборы лучших значений целиком не хранятся.
    /// <para>
    /// Следующая свёртка получает взятые значения от лучшего к худшему — в том же порядке, что и при обычной
    /// свёртке выбора.
    /// </para>
    /// </summary>
    internal static class PoolFold
    {
        public static GenericProbabilityDistribution<TState> KeepBest<TState>(RollProbabilityDistribution element,
            int dice, int keep, IComparer<Outcome> bestFirst, IReducer<TState> reducer)
        {
            Roll[] outcomes = element
                .Where(x => x.Probability > Probability.Zero)
                .GroupBy(x => x.Outcome, Outcome.EqualityComparer)
                .Select(x => new Roll(x.Key, x.Aggregate(Probability.Zero, (sum, y) => sum + y.Probability)))
                .OrderBy(x => x.Outcome, bestFirst)
                .ToArray();

            PoolStateComparer<TState> comparer = new(reducer.Comparer);
            Dictionary<PoolState<TState>, double> states = new(comparer)
            {
                [new PoolState<TState>(dice, 0, reducer.Initial)] = 1d
            };

            double unassigned = 1d;

            for (int i = 0; i < outcomes.Length; i++)
            {
                Outcome outcome = outcomes[i].Outcome;
                double probability = outcomes[i].Probability.Value;

                // the chance of this outcome among the ones not yet passed; the last one takes every remaining die
                double share = i == outcomes.Length - 1 ? 1d : Math.Min(1d, probability / unassigned);
                unassigned -= probability;

                Dictionary<PoolState<TState>, double> next = new(comparer);

                foreach ((PoolState<TState> state, double weight) in states)
                {
                    // everything is kept: the other dice only show worse values
                    if (state.Kept == keep || state.Remaining == 0)
                    {
                        Accumulate(next, new PoolState<TState>(0, state.Kept, state.Reduced), weight);
                        continue;
                    }

                    double[] binomial = Binomial(state.Remaining, share);

                    for (int count = 0; count <= state.Remaining; count++)
                    {
                        if (binomial[count] == 0d)
                            continue;

                        int taken = Math.Min(count, keep - state.Kept);
                        TState reduced = state.Reduced;

                        for (int t = 0; t < taken; t++)
                            reduced = reducer.Step(reduced, outcome);

                        Accumulate(next,
                            new PoolState<TState>(state.Remaining - count, state.Kept + taken, reduced),
                            weight * binomial[count]);
                    }
                }

                states = next;
            }

            Dictionary<TState, double> result = new(reducer.Comparer);

            foreach ((PoolState<TState> state, double weight) in states)
                Accumulate(result, state.Reduced, weight);

            return new GenericProbabilityDistribution<TState>(result
                .Select(x => new ProbabilityOf<TState>(x.Key, x.Value))
                .ToArray());
        }

        /// <summary>Вероятности «k из n» для k = 0..n при вероятности <paramref name="share"/>.</summary>
        private static double[] Binomial(int n, double share)
        {
            double[] result = new double[n + 1];

            if (share >= 1d)
            {
                result[n] = 1d;
                return result;
            }

            double coefficient = 1d;

            for (int k = 0; k <= n; k++)
            {
                result[k] = coefficient * Math.Pow(share, k) * Math.Pow(1d - share, n - k);
                coefficient = coefficient * (n - k) / (k + 1);
            }

            return result;
        }

        private static void Accumulate<TKey>(Dictionary<TKey, double> states, TKey key, double weight) =>
            states[key] = states.TryGetValue(key, out double existing) ? existing + weight : weight;

        private readonly struct PoolState<TState>
        {
            public readonly int Remaining;
            public readonly int Kept;
            public readonly TState Reduced;

            public PoolState(int remaining, int kept, TState reduced)
            {
                Remaining = remaining;
                Kept = kept;
                Reduced = reduced;
            }
        }

        private sealed class PoolStateComparer<TState> : IEqualityComparer<PoolState<TState>>
        {
            private readonly IEqualityComparer<TState> _reduced;

            public PoolStateComparer(IEqualityComparer<TState> reduced) =>
                _reduced = reduced;

            public bool Equals(PoolState<TState> left, PoolState<TState> right) =>
                left.Remaining == right.Remaining && left.Kept == right.Kept && _reduced.Equals(left.Reduced, right.Reduced);

            public int GetHashCode(PoolState<TState> state) =>
                HashCode.Combine(state.Remaining, state.Kept, _reduced.GetHashCode(state.Reduced));
        }
    }

    /// <summary>
    /// i-е значение (с нуля) в порядке подачи. Зависит от порядка, поэтому используется только там, где значения
    /// приходят от лучшего к худшему: в свёртке выбора.
    /// </summary>
    internal sealed class NthValueReducer : IReducer<NthValueReducer.State>
    {
        private readonly int _index;

        public NthValueReducer(int index) =>
            _index = index;

        public State Initial => default;

        public IEqualityComparer<State> Comparer => EqualityComparer<State>.Default;

        public State Step(State state, Outcome value) =>
            state.Found ? state :
            state.Seen == _index ? State.Of(value) :
            state.Next();

        public readonly struct State : IEquatable<State>
        {
            public readonly int Seen;
            public readonly bool Found;
            public readonly Outcome Value;

            private State(int seen, bool found, Outcome value)
            {
                Seen = seen;
                Found = found;
                Value = value;
            }

            // once found, the number of values seen no longer matters, so equal values merge
            public static State Of(Outcome value) =>
                new(0, true, value);

            public State Next() =>
                new(Seen + 1, false, default);

            public bool Equals(State other) =>
                Seen == other.Seen && Found == other.Found && Value == other.Value;

            public override bool Equals(object obj) =>
                obj is State other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine(Seen, Found, Value);
        }
    }
}
