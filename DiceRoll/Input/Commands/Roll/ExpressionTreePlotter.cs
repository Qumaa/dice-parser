using System.Collections.Generic;
using System.CommandLine;
using System.Linq;
using DiceRoll.Input.Parsing;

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
                ["times"] = SequenceDecorator.Instance,
                ["range"] = SequenceDecorator.Instance,
                ["highest_n"] = SequenceDecorator.Instance,
                ["lowest_n"] = SequenceDecorator.Instance
            });

        public void Plot(IConsole output, ExpressionTree tree)
        {
            output.WriteLine($"{_strings.InputHeader}: '{tree.Input}'");
            TreeWriter.Write(output, Decorate(tree.Root));
        }

        public PlotNode Decorate(ExpressionNode node) =>
            DecoratorOf(node).Decorate(node, this);

        /// <summary>Как узел выглядит внутри строки своего родителя-оператора (например, «4» или «[1, 3]»).</summary>
        public string ShortValue(ExpressionNode node) =>
            DecoratorOf(node).ShortValue(node, this);

        /// <summary>Элемент последовательности: со своим декоратором, если у него есть узел, иначе по самому значению.</summary>
        public PlotNode Decorate(SequenceElement element) =>
            element.Expression is null ? DecorateValue(element.Node, element.Notation) : Decorate(element.Expression);

        private PlotNode DecorateValue(INode node, string notation)
        {
            if (SequenceElements.IsSingleDie(node, out Die die))
                return new PlotNode($"d{die.Faces} = {Values.Of(node)}");

            if (node is ISequence<INode> sequence)
            {
                SequenceElement[] elements = SequenceElements.Of(null, sequence);

                // a composite is a number made of its elements ("2d6 sum = 8"), a plain sequence is its elements
                string line = node is IComposite
                    ? $"{notation ?? "?"} = {Values.Of(node)}"
                    : $"{notation} {Values.ListOf(elements.Select(x => x.Node))}".TrimStart();

                return new PlotNode(line, elements.Select(Decorate).ToArray());
            }

            string value = Values.Of(node);
            return new PlotNode(notation is null || notation == value ? value : $"{notation} = {value}");
        }

        private NodeDecorator DecoratorOf(ExpressionNode node) =>
            _decorators.TryGetValue(node.Rule, out NodeDecorator decorator) ? decorator :
            node.IsOperand ? ValueDecorator.Instance :
            OperatorDecorator.Instance;
    }
}
