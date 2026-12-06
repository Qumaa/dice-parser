using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Строка с последним вычисленным значением узла: число, true/false или [значения] для последовательности.</summary>
    internal sealed class NodeValues : INodeVisitor
    {
        private string _output;

        public string Of(INode node)
        {
            node.Visit(this);
            return _output;
        }

        /// <summary>
        /// Значения элементов в квадратных скобках. В последовательности последовательностей элемент — список, даже
        /// если сам по себе он читается и числом: «[[1, 2], [1, 1]]» для «[[1, 2], 2d1]».
        /// </summary>
        public string ListOf<T>(ISequence<T> sequence) where T : INode =>
            $"[{string.Join(", ", sequence.Select(x => ElementOf(sequence, x)))}]";

        private string ElementOf<T>(ISequence<T> sequence, T element) where T : INode =>
            sequence is ISequence<ISequence> && element is ISequence<INode> inner ? ListOf(inner) : Of(element);

        void INodeVisitor.ForNumeric(INumeric numeric) =>
            _output = numeric.CachedEvaluation.ToString();

        void INodeVisitor.ForAssertion(IAssertion assertion) =>
            _output = BooleanLiterals.Of(assertion.CachedEvaluation);

        // a comparison reads as its result; "condition ? value" — as the value, or as the failed condition
        void INodeVisitor.ForOperation(IOperation operation) =>
            _output = operation is Conditional && operation.CachedEvaluation.GetIfExists(out Outcome outcome)
                ? outcome.ToString()
                : Of(operation.AsAssertion);

        void INodeVisitor.ForSequence<T>(ISequence<T> sequence) =>
            _output = ListOf(sequence);
    }

    /// <summary>Элемент последовательности и то, как его назвать и нарисовать в выводе.</summary>
    internal abstract class SequenceElement
    {
        public INode Node { get; }

        private protected SequenceElement(INode node) =>
            Node = node;

        /// <summary>Как назвать элемент: его запись или, если её нет, значение.</summary>
        public abstract string Label(NodeValues values);

        public abstract PlotNode Decorate(ExpressionTreePlotter plotter);

        /// <summary>Узел итогового дерева, если элемент был аргументом обработчика.</summary>
        public virtual bool TryGetExpression(out ExpressionNode expression)
        {
            expression = null;
            return false;
        }
    }

    /// <summary>Элемент, который был аргументом обработчика (например, элемент [a, b]): у него есть свой узел.</summary>
    internal sealed class ArgumentElement : SequenceElement
    {
        public ExpressionNode Expression { get; }

        public ArgumentElement(ExpressionNode expression) : base(expression.Node) =>
            Expression = expression;

        public override string Label(NodeValues values) =>
            Expression.Text.ToString();

        public override PlotNode Decorate(ExpressionTreePlotter plotter) =>
            plotter.Decorate(Expression);

        public override bool TryGetExpression(out ExpressionNode expression)
        {
            expression = Expression;
            return true;
        }
    }

    /// <summary>Элемент без своего узла, но с записью: «d6» для кости из 4d6.</summary>
    internal sealed class NotatedElement : SequenceElement
    {
        public string Notation { get; }

        public NotatedElement(INode node, string notation) : base(node) =>
            Notation = notation;

        public override string Label(NodeValues values) =>
            Notation;

        public override PlotNode Decorate(ExpressionTreePlotter plotter) =>
            plotter.DecorateNotated(Node, Notation);
    }

    /// <summary>Элемент, который описывается только значением: число из 1..6.</summary>
    internal sealed class ValueElement : SequenceElement
    {
        public ValueElement(INode node) : base(node) { }

        public override string Label(NodeValues values) =>
            values.Of(Node);

        public override PlotNode Decorate(ExpressionTreePlotter plotter) =>
            plotter.DecorateValue(Node);
    }

    internal static class SequenceElements
    {
        /// <summary>Элементы последовательности <paramref name="sequence"/>, построенной узлом <paramref name="owner"/>.</summary>
        public static SequenceElement[] Of(ExpressionNode owner, IEnumerable<INode> sequence)
        {
            INode[] nodes = sequence.ToArray();

            // [a, b]: the elements are the arguments themselves
            if (nodes.Length > 0 && nodes.All(x => owner.Arguments.Any(a => ReferenceEquals(a.Node, x))))
                return nodes
                    .Select(x => new ArgumentElement(owner.Arguments.First(a => ReferenceEquals(a.Node, x))))
                    .ToArray<SequenceElement>();

            return Of(nodes);
        }

        /// <summary>Элементы последовательности без своего узла (например, элемента другой последовательности).</summary>
        public static SequenceElement[] Of(IEnumerable<INode> sequence) =>
            sequence.Select(DescribeUnowned).ToArray();

        // 4d6: separate dice; 1..6: plain numbers
        private static SequenceElement DescribeUnowned(INode element) =>
            element is Die die
                ? new NotatedElement(element, $"d{die.Faces}")
                : new ValueElement(element);
    }
}
