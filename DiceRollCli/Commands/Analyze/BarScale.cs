using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>Какой вероятности соответствует полный столбец гистограммы.</summary>
    internal abstract class BarScale
    {
        public abstract Probability MaxOf(IReadOnlyList<Roll> rolls);
    }

    /// <summary>Полный столбец — всегда 100%.</summary>
    internal sealed class FixedBarScale : BarScale
    {
        public static readonly FixedBarScale Instance = new();

        private FixedBarScale() { }

        public override Probability MaxOf(IReadOnlyList<Roll> rolls) =>
            Probability.Hundred;
    }

    /// <summary>
    /// Полный столбец — самый вероятный результат. Равномерное распределение так растянулось бы в сплошной
    /// прямоугольник, поэтому для него остаётся 100%.
    /// </summary>
    internal sealed class NormalizedBarScale : BarScale
    {
        public static readonly NormalizedBarScale Instance = new();

        private NormalizedBarScale() { }

        public override Probability MaxOf(IReadOnlyList<Roll> rolls) =>
            IsUniform(rolls) ? Probability.Hundred : Highest(rolls);

        private static Probability Highest(IReadOnlyList<Roll> rolls)
        {
            Probability max = rolls[0].Probability;

            for (int i = 1; i < rolls.Count; i++)
                if (rolls[i].Probability > max)
                    max = rolls[i].Probability;

            return max;
        }

        private static bool IsUniform(IReadOnlyList<Roll> rolls) =>
            rolls.All(x => x.Probability == rolls[0].Probability);
    }
}
