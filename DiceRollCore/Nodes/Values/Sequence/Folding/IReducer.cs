using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Свёртка значений последовательности в состояние: одна и та же для броска (по значениям) и для вероятностей
    /// (по распределениям), поэтому они всегда согласованы.
    /// <para>
    /// Результат не должен зависеть от порядка элементов: при расчёте вероятностей одинаковые состояния
    /// объединяются, и порядок, в котором были получены значения, теряется.
    /// </para>
    /// </summary>
    public interface IReducer<TState>
    {
        /// <summary>Состояние до первого элемента.</summary>
        TState Initial { get; }

        /// <summary>Сравнение состояний: равные состояния объединяются при расчёте вероятностей.</summary>
        IEqualityComparer<TState> Comparer { get; }

        TState Step(TState state, Outcome value);
    }

    public static class ReducerExtensions
    {
        /// <summary>Свёртка выпавших значений.</summary>
        public static TState Reduce<TState>(this IReducer<TState> reducer, IEnumerable<Outcome> values) =>
            values.Aggregate(reducer.Initial, reducer.Step);

        /// <summary>
        /// Распределение состояний после свёртки независимых элементов с распределениями
        /// <paramref name="elements"/>: один проход по элементам, равные состояния объединяются на каждом шаге.
        /// </summary>
        public static GenericProbabilityDistribution<TState> Fold<TState>(this IReducer<TState> reducer,
            IEnumerable<RollProbabilityDistribution> elements)
        {
            Dictionary<TState, Probability> states = new(reducer.Comparer) { [reducer.Initial] = Probability.Hundred };

            foreach (RollProbabilityDistribution element in elements)
            {
                Dictionary<TState, Probability> next = new(reducer.Comparer);

                foreach ((TState state, Probability probability) in states)
                foreach (Roll roll in element)
                    next.Accumulate(reducer.Step(state, roll.Outcome), probability * roll.Probability);

                states = next;
            }

            return states.ToGenericProbabilityDistribution();
        }

        /// <summary>
        /// Распределение состояний <paramref name="reducer"/>, когда каждое состояние <paramref name="source"/>
        /// сворачивается заново: так последовательность, построенная из другой, передаёт свои наборы значений дальше.
        /// </summary>
        public static GenericProbabilityDistribution<TState> FoldEach<TSource, TState>(this IReducer<TState> reducer,
            GenericProbabilityDistribution<TSource> source, System.Func<TSource, IEnumerable<Outcome>> values)
        {
            Dictionary<TState, Probability> states = new(reducer.Comparer);

            foreach (ProbabilityOf<TSource> state in source)
                states.Accumulate(reducer.Reduce(values(state.Value)), state.Probability);

            return states.ToGenericProbabilityDistribution();
        }

        /// <summary>Распределение итоговых чисел: равные объединяются, по возрастанию.</summary>
        public static RollProbabilityDistribution ToRollProbabilityDistribution<TState>(
            this GenericProbabilityDistribution<TState> states, System.Func<TState, Outcome> result)
        {
            SortedDictionary<Outcome, Probability> rolls = new(Outcome.RelationalComparer);

            foreach (ProbabilityOf<TState> state in states)
                rolls.Accumulate(result(state.Value), state.Probability);

            return rolls.Select(x => new Roll(x.Key, x.Value)).ToRollProbabilityDistribution();
        }

        private static void Accumulate<TKey>(this IDictionary<TKey, Probability> probabilities, TKey key,
            Probability probability)
        {
            probabilities[key] = probabilities.TryGetValue(key, out Probability existing)
                ? existing + probability
                : probability;
        }

        private static GenericProbabilityDistribution<TState> ToGenericProbabilityDistribution<TState>(
            this Dictionary<TState, Probability> states) =>
            new(states.Select(x => new ProbabilityOf<TState>(x.Key, x.Value)).ToArray());
    }
}
