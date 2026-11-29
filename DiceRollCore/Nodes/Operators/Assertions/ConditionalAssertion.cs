using System;

namespace DiceRoll
{
    /// <summary>
    /// «condition ? whenTrue : whenFalse» для условий: при выполненном условии — первая ветвь, иначе вторая.
    /// Вероятность истины — P(condition)·P(whenTrue) + P(¬condition)·P(whenFalse).
    /// </summary>
    public sealed class ConditionalAssertion : Assertion
    {
        public IAssertion Condition { get; }

        public IAssertion WhenTrue { get; }

        public IAssertion WhenFalse { get; }

        /// <summary>«condition ? whenTrue» без запасной ветви: при провале условия — false.</summary>
        public ConditionalAssertion(IAssertion condition, IAssertion whenTrue) :
            this(condition, whenTrue, new BinaryConstant(false)) { }

        public ConditionalAssertion(IAssertion condition, IAssertion whenTrue, IAssertion whenFalse)
        {
            ArgumentNullException.ThrowIfNull(condition);
            ArgumentNullException.ThrowIfNull(whenTrue);
            ArgumentNullException.ThrowIfNull(whenFalse);

            Condition = condition;
            WhenTrue = whenTrue;
            WhenFalse = whenFalse;
        }

        /// <summary>Бросаются обе ветви, чтобы у каждой было текущее значение; результат — из выбранной.</summary>
        public override void NextEvaluation()
        {
            Condition.NextEvaluation();
            WhenTrue.NextEvaluation();
            WhenFalse.NextEvaluation();

            CacheEvaluation(Condition.CachedEvaluation ? WhenTrue.CachedEvaluation : WhenFalse.CachedEvaluation);
        }

        public override object Clone() =>
            new ConditionalAssertion(Condition.CloneTyped(), WhenTrue.CloneTyped(), WhenFalse.CloneTyped());

        protected override LogicalProbabilityDistribution CreateProbabilityDistribution()
        {
            Probability condition = Condition.True;

            return new LogicalProbabilityDistribution(
                condition * WhenTrue.True + condition.Inversed() * WhenFalse.True);
        }
    }
}
