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
                ["dice"] = DieDecorator.Instance,
                ["sequence"] = SequenceDecorator.Instance,
                ["times"] = SequenceDecorator.Instance,
                ["range"] = SequenceDecorator.Instance,
                ["highest_n"] = SequenceDecorator.Instance,
                ["lowest_n"] = SequenceDecorator.Instance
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

        /// <summary>Значение без своего узла, описанное записью: «d6 = 4», «2d6 = 8», «d6 : 2 [3, 5]».</summary>
        public PlotNode DecorateNotated(INode node, string notation)
        {
            if (TryDecorateSingleDie(node, out PlotNode die))
                return die;

            // a composite is a number made of its elements ("2d6 = 8"), a plain sequence is its elements
            if (node is ISequence<INode> sequence)
                return DecorateSequence(sequence, node is IComposite
                    ? $"{notation} = {Values.Of(node)}"
                    : $"{notation} {Values.ListOf(sequence)}");

            string value = Values.Of(node);
            return new PlotNode(notation == value ? value : $"{notation} = {value}");
        }

        /// <summary>Значение без своего узла и без записи: «4», «[1, 2]», «? = 8».</summary>
        public PlotNode DecorateValue(INode node)
        {
            if (TryDecorateSingleDie(node, out PlotNode die))
                return die;

            if (node is ISequence<INode> sequence)
                return DecorateSequence(sequence, node is IComposite ? $"? = {Values.Of(node)}" : Values.ListOf(sequence));

            return new PlotNode(Values.Of(node));
        }

        private bool TryDecorateSingleDie(INode node, out PlotNode plot)
        {
            plot = SequenceElements.IsSingleDie(node, out Die die)
                ? new PlotNode($"d{die.Faces} = {Values.Of(node)}")
                : null;

            return plot is not null;
        }

        private PlotNode DecorateSequence(ISequence<INode> sequence, string line) =>
            new(line, SequenceElements.Of(sequence).Select(Decorate).ToArray());

        // a variant ("times<colon>") is decorated as its rule ("times") unless it has its own decorator
        private NodeDecorator DecoratorOf(ExpressionNode node) =>
            _decorators.TryGetValue(node.Rule, out NodeDecorator decorator) ? decorator :
            _decorators.TryGetValue(node.Rule.Split('<')[0], out decorator) ? decorator :
            node.IsOperand ? ValueDecorator.Instance :
            OperatorDecorator.Instance;
    }
}
