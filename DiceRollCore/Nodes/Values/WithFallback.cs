using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>
    /// Значение операции, а если его нет — значение запасного узла: «condition ? value : fallback».
    /// Без явного запасного узла условное значение читается как число с запасным 0.
    /// <para>
    /// Распределение — смесь: исходы операции с их вероятностями и исходы запасного узла с весом вероятности того,
    /// что у операции значения нет (например, кости, которые добрасываются при провале условия).
    /// </para>
    /// </summary>
    public sealed class WithFallback : Numeric
    {
        public IOperation Operation { get; }

        public INumeric Fallback { get; }

        public WithFallback(IOperation operation, INumeric fallback)
        {
            ArgumentNullException.ThrowIfNull(operation);
            ArgumentNullException.ThrowIfNull(fallback);

            Operation = operation;
            Fallback = fallback;
        }

        /// <summary>
        /// Бросаются обе ветви, чтобы у каждой было текущее значение; результат берётся из запасной,
        /// только если у операции значения нет.
        /// </summary>
        public override void NextEvaluation()
        {
            Operation.NextEvaluation();
            Fallback.NextEvaluation();

            CacheEvaluation(Operation.CachedEvaluation.GetIfExists(out Outcome value) ? value : Fallback.CachedEvaluation);
        }

        public override object Clone() =>
            new WithFallback(Operation.CloneTyped(), Fallback.CloneTyped());

        protected override RollProbabilityDistribution CreateProbabilityDistribution()
        {
            SortedDictionary<Outcome, Probability> rolls = new(Outcome.RelationalComparer);
            Probability missing = Probability.Zero;

            foreach (OptionalRoll roll in Operation.GetProbabilityDistribution())
            {
                if (roll.Outcome.GetIfExists(out Outcome outcome))
                    Accumulate(rolls, outcome, roll.Probability);
                else
                    missing += roll.Probability;
            }

            if (missing > Probability.Zero)
                foreach (Roll roll in Fallback.GetProbabilityDistribution())
                    Accumulate(rolls, roll.Outcome, missing * roll.Probability);

            return rolls.Select(x => new Roll(x.Key, x.Value)).ToRollProbabilityDistribution();
        }

        private static void Accumulate(IDictionary<Outcome, Probability> rolls, Outcome outcome,
            Probability probability) =>
            rolls[outcome] = rolls.TryGetValue(outcome, out Probability existing) ? existing + probability : probability;
    }
}
