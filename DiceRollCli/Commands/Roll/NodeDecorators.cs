using System.Linq;
using System.Text;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Как узел итогового дерева выглядит в дереве броска: его строка и его ветки.</summary>
    internal abstract class NodeDecorator
    {
        public abstract PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter);

        /// <summary>Как узел выглядит внутри строки родителя-оператора.</summary>
        public virtual string ShortValue(ExpressionNode node, ExpressionTreePlotter plotter) =>
            plotter.Values.Of(node.Node);
    }

    /// <summary>Операнд: только значение. «4», «true».</summary>
    internal sealed class ValueDecorator : NodeDecorator
    {
        public static readonly ValueDecorator Instance = new();

        public override PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter) =>
            new(plotter.Values.Of(node.Node));
    }

    /// <summary>
    /// Последовательность: нотация и значения элементов в скобках, элементы — в ветках со своими декораторами.
    /// «4d6 [1, 3, 6, 3]», «d4 : 5 [4, 3, 4, 1, 2]».
    /// </summary>
    internal sealed class SequenceDecorator : NodeDecorator
    {
        public static readonly SequenceDecorator Instance = new();

        public override PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter)
        {
            if (node.Node is not ISequence<INode> sequence)
                return OperatorDecorator.Instance.Decorate(node, plotter);

            SequenceElement[] elements = SequenceElements.Of(node, sequence);
            string line = $"{node.Text} {plotter.Values.ListOf(elements.Select(x => x.Node))}";

            return new PlotNode(line, elements.Select(plotter.Decorate).ToArray());
        }

        public override string ShortValue(ExpressionNode node, ExpressionTreePlotter plotter) =>
            node.Node is ISequence<INode> sequence ? plotter.Values.ListOf(sequence) : base.ShortValue(node, plotter);
    }

    /// <summary>Кость: запись и результат. «d6 = 4».</summary>
    internal sealed class DieDecorator : NodeDecorator
    {
        public static readonly DieDecorator Instance = new();

        public override PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter) =>
            new($"{node.Text} = {plotter.Values.Of(node.Node)}");
    }

    /// <summary>
    /// Составное значение — число из элементов: сумма, запись и элементы, «12 (4d6 = [4, 5, 4, 4])»,
    /// «11 (4d6 highest 3 = [6, 3, 2])». В строке родителя — только сумма: элементы разобраны в ветке.
    /// Ветки — аргументы, из которых оно построено (источник выбора, копии повтора), а у костей — сами кости,
    /// так что каждый бросок виден до листьев.
    /// </summary>
    internal sealed class CompositeDecorator : NodeDecorator
    {
        public static readonly CompositeDecorator Instance = new();

        public override PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter)
        {
            if (node.Node is not IComposite composite)
                return OperatorDecorator.Instance.Decorate(node, plotter);

            string line = plotter.CompositeLine(composite, node.Text.ToString());

            PlotNode[] branches = node.IsOperand
                ? SequenceElements.Of(node, composite).Select(plotter.Decorate).ToArray()
                : node.Arguments.Select(plotter.Decorate).ToArray();

            return new PlotNode(line, branches);
        }
    }

    /// <summary>
    /// Оператор: значение и, в скобках, его собственная запись, где аргументы заменены их значениями.
    /// «15 (4 + 11)» для «d4 + 2d20 lowest»; аргументы — в ветках. Скобки опускаются, если запись совпадает
    /// со значением: «-2», а не «-2 (-2)».
    /// </summary>
    internal sealed class OperatorDecorator : NodeDecorator
    {
        public static readonly OperatorDecorator Instance = new();

        public override PlotNode Decorate(ExpressionNode node, ExpressionTreePlotter plotter)
        {
            string value = plotter.Values.Of(node.Node);
            string substituted = Substitute(node, plotter);

            string line = WithoutWhiteSpace(value) == WithoutWhiteSpace(substituted)
                ? value
                : $"{value} ({substituted})";

            return new PlotNode(line, node.Arguments.Select(plotter.Decorate).ToArray());
        }

        private static string Substitute(ExpressionNode node, ExpressionTreePlotter plotter)
        {
            string input = node.Syntax.Text.Source;
            int cursor = node.Syntax.Position;
            StringBuilder builder = new();

            foreach (ExpressionNode argument in node.Arguments
                         .Where(x => !x.Syntax.IsSynthetic && x.Syntax.Length > 0)
                         .OrderBy(x => x.Syntax.Position))
            {
                builder.Append(input, cursor, argument.Syntax.Position - cursor);
                builder.Append(plotter.ShortValue(argument));
                cursor = argument.Syntax.End;
            }

            builder.Append(input, cursor, node.Syntax.End - cursor);
            return builder.ToString();
        }

        private static string WithoutWhiteSpace(string value) =>
            new(value.Where(c => !char.IsWhiteSpace(c)).ToArray());
    }
}
