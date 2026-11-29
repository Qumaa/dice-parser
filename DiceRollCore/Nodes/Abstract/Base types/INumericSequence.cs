namespace DiceRoll
{
    /// <summary>
    /// Последовательность чисел, которую можно свернуть целиком. Элементы производной последовательности
    /// (например, лучших значений из другой) зависят друг от друга, поэтому агрегаты над ней получают вероятности
    /// не из распределений отдельных элементов, а через <see cref="Fold{TState}"/>.
    /// <para>
    /// Чтобы получить согласованные значения, бросают саму последовательность (<see cref="INode.NextEvaluation"/>)
    /// и читают <see cref="INode{T}.CachedEvaluation"/> её элементов, не бросая их по отдельности.
    /// </para>
    /// </summary>
    public interface INumericSequence : ISequence<INumeric>
    {
        /// <summary>Распределение состояний <paramref name="reducer"/> после свёртки всех элементов.</summary>
        GenericProbabilityDistribution<TState> Fold<TState>(IReducer<TState> reducer);

        /// <summary>
        /// Все элементы независимы и распределены одинаково (как кости из «4d6»): тогда свёртку можно считать по
        /// исходам, а не по элементам. false — если это не так или неизвестно.
        /// </summary>
        bool TryGetIdenticalElements(out RollProbabilityDistribution element);
    }
}
