using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Насколько широким может быть вывод.</summary>
    internal abstract class WidthLimit
    {
        public abstract Block Apply(Block block);
    }

    /// <summary>Во всю доступную ширину.</summary>
    internal sealed class NoWidthLimit : WidthLimit
    {
        public static readonly NoWidthLimit Instance = new();

        private NoWidthLimit() { }

        public override Block Apply(Block block) =>
            block;
    }

    /// <summary>Не шире заданного числа символов.</summary>
    internal sealed class MaxWidthLimit : WidthLimit
    {
        private readonly int _maxWidth;

        public MaxWidthLimit(int maxWidth) =>
            _maxWidth = maxWidth;

        public override Block Apply(Block block) =>
            new MaxWidthBlock(block, _maxWidth);
    }
}
