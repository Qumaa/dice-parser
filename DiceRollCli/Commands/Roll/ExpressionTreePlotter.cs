using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>
    /// Дерево броска: каждый узел итогового дерева выводится своим декоратором, выбранным по правилу грамматики;
    /// правила без своего декоратора выводятся как оператор (если у узла есть аргументы) или как значение.
    /// </summary>
    internal sealed class ExpressionTreePlotter
    {
        private readonly IReadOnlyDictionary<string, NodeDecorator> _decorators;
        private readonly RollCommandStrings _strings;

        public NodeValues Values { get; } = new();

        public ExpressionTreePlotter(RollCommandStrings strings, IReadOnlyDictionary<string, NodeDecorator> decorators)
        {
            _strings = strings;
            _decorators = decorators;
        }

        public static ExpressionTreePlotter CreateDefault(RollCommandStrings strings) =>
            new(strings, new Dictionary<string, NodeDecorator>
            {
                ["die"] = DieDecorator.Instance,
                ["sequence"] = SequenceDecorator.Instance,
                ["range"] = SequenceDecorator.Instance
            });

        public Block Plot(ExpressionTree tree) =>
            new StackBlock(
                TextBlock.Of($"{_strings.InputHeader}: '{tree.Input}'", Style.Header),
                new TreeBlock(Decorate(tree.Root)));

        public PlotNode Decorate(ExpressionNode node) =>
            DecoratorOf(node).Decorate(node, this);

        /// <summary>Как узел выглядит внутри строки своего родителя-оператора (например, «4» или «[1, 3]»).</summary>
        public string ShortValue(ExpressionNode node) =>
            DecoratorOf(node).ShortValue(node, this);

        /// <summary>Элемент последовательности: со своим декоратором, если у него есть узел, иначе по самому значению.</summary>
        public PlotNode Decorate(SequenceElement element) =>
            element.Decorate(this);

        /// <summary>Значение без своего узла, описанное записью: «d6 = 4», «8 (2d6 = [3, 5])», «1..2 [1, 2]».</summary>
        public PlotNode DecorateNotated(INode node, string notation)
        {
            if (node is Die die)
                return DecorateDie(die, notation);

            // a composite is a number made of its elements, a plain sequence is its elements
            if (node is IComposite composite)
                return DecorateSequence(composite, CompositeLine(composite, notation));

            if (node is ISequence<INode> sequence)
                return DecorateSequence(sequence, $"{notation} {Values.ListOf(sequence)}");

            string value = Values.Of(node);
            return new PlotNode(notation == value ? value : $"{notation} = {value}");
        }

        /// <summary>Значение без своего узла и без записи: «4», «[1, 2]», «8 (? = [3, 5])».</summary>
        public PlotNode DecorateValue(INode node)
        {
            if (node is Die die)
                return DecorateDie(die, $"d{die.Faces}");

            if (node is IComposite composite)
                return DecorateSequence(composite, CompositeLine(composite, "?"));

            if (node is ISequence<INode> sequence)
                return DecorateSequence(sequence, Values.ListOf(sequence));

            return new PlotNode(Values.Of(node));
        }

        /// <summary>
        /// Строка составного значения: сумма, запись и элементы, «12 (4d6 = [4, 5, 4, 4])». Единственный элемент
        /// совпадает с суммой и не выводится: «18 (2d20 highest)».
        /// </summary>
        public string CompositeLine(IComposite composite, string notation) =>
            composite.Count == 1
                ? $"{Values.Of(composite)} ({notation})"
                : $"{Values.Of(composite)} ({notation} = {Values.ListOf(composite)})";

        private PlotNode DecorateDie(Die die, string notation) =>
            new($"{notation} = {Values.Of(die)}");

        private PlotNode DecorateSequence(ISequence<INode> sequence, string line) =>
            new(line, SequenceElements.Of(sequence).Select(Decorate).ToArray());

        // a composite (dice, repetition, selection, sum) is decorated by what it is, whatever rule built it; a variant
        //  ("paren<seq>") is decorated as its rule ("paren") unless it has its own decorator
        private NodeDecorator DecoratorOf(ExpressionNode node) =>
            node.Node is IComposite ? CompositeDecorator.Instance :
            _decorators.TryGetValue(node.Rule, out NodeDecorator decorator) ? decorator :
            _decorators.TryGetValue(node.Rule.Split('<')[0], out decorator) ? decorator :
            node.IsOperand ? ValueDecorator.Instance :
            OperatorDecorator.Instance;
    }
}
