using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Что проанализировать и как нарисовать: всё, что нужно команде analyze, без привязки к командной строке.</summary>
    internal sealed class AnalyzeRequest
    {
        public IReadOnlyList<string> Expression { get; }

        public BarScale Scale { get; }

        public WidthLimit Width { get; }

        public AnalyzeRequest(IReadOnlyList<string> expression, BarScale scale, WidthLimit width)
        {
            Expression = expression;
            Scale = scale;
            Width = width;
        }
    }

    /// <summary>Строит распределения всех узлов выражения.</summary>
    internal sealed class AnalyzeHandler
    {
        private readonly AnalyzeCommandStrings _strings;
        private readonly AnalyzeBarsBuilder _barsBuilder;

        private readonly ExpressionInput _input;

        public AnalyzeHandler(AnalyzeCommandStrings strings, AnalyzeBarsBuilder barsBuilder, ExpressionInput input)
        {
            _strings = strings;
            _input = input;
            _barsBuilder = barsBuilder;
        }

        public Block Handle(AnalyzeRequest request) =>
            request.Width.Apply(_input.Render(request.Expression, tree => new StackBlock(
                BlankBlock.Instance,
                TextBlock.Of(tree.Input, Style.Header),
                BlankBlock.Instance,
                new Plotter(_strings, _barsBuilder, request.Scale, tree).Plot(),
                BlankBlock.Instance)));

        /// <summary>Распределения узлов выражения: обходит дерево и собирает блоки, раскладкой не занимается.</summary>
        private sealed class Plotter : INodeVisitor
        {
            private readonly AnalyzeCommandStrings _strings;
            private readonly AnalyzeBarsBuilder _barsBuilder;
            private readonly BarScale _scale;
            private readonly ExpressionTree _tree;

            private readonly NodeValues _values = new();
            private readonly List<Block> _blocks = new();

            // null for elements that have no node of their own (e.g. the dice of 4d6)
            private ExpressionNode _currentNode;

            public Plotter(AnalyzeCommandStrings strings, AnalyzeBarsBuilder barsBuilder, BarScale scale,
                ExpressionTree tree)
            {
                _strings = strings;
                _barsBuilder = barsBuilder;
                _scale = scale;
                _tree = tree;
            }

            public Block Plot()
            {
                _currentNode = _tree.Root;
                _tree.Root.Node.Visit(this);
                _currentNode = null;

                return new StackBlock(_blocks.ToArray());
            }

            void INodeVisitor.ForNumeric(INumeric numeric)
            {
                AddRolls(numeric.GetProbabilityDistribution().ToArray());
                _blocks.Add(BlankBlock.Instance);
            }

            void INodeVisitor.ForOperation(IOperation operation)
            {
                OptionalRollProbabilityDistribution distribution = operation.GetProbabilityDistribution();

                AddRolls(distribution.Where(x => x.Outcome.Exists)
                    .Select(x => new Roll(x.Outcome.Value, x.Probability))
                    .ToArray());

                _blocks.Add(BlankBlock.Instance);
                _blocks.Add(new TrueFalseBlock(distribution.False.Inversed(), _barsBuilder));
                _blocks.Add(BlankBlock.Instance);
            }

            void INodeVisitor.ForSequence<T>(ISequence<T> sequence)
            {
                RuleBlock separator = new('=', Style.Muted);

                bool isRoot = ReferenceEquals(_currentNode, _tree.Root);
                // todo: _currentNode is null for a sequence nested in another one; rework with the CLI refactoring
                SequenceElement[] elements = _currentNode is null
                    ? SequenceElements.Of(sequence.Cast<INode>())
                    : SequenceElements.Of(_currentNode, sequence.Cast<INode>());

                _blocks.Add(separator);

                for (int i = 0; i < elements.Length; i++)
                {
                    SequenceElement element = elements[i];

                    _blocks.Add(BlankBlock.Instance);
                    _blocks.Add(TextBlock.Of(element.Label(_values), Style.Header));
                    _blocks.Add(BlankBlock.Instance);

                    ExpressionNode previous = _currentNode;
                    _currentNode = element.TryGetExpression(out ExpressionNode expression) ? expression : null;
                    element.Node.Visit(this);
                    _currentNode = previous;

                    if (i < elements.Length - 1 || isRoot)
                        _blocks.Add(separator);
                }
            }

            void INodeVisitor.ForAssertion(IAssertion assertion) =>
                _blocks.Add(new TrueFalseBlock(assertion.GetProbabilityDistribution().False.Inversed(), _barsBuilder));

            private void AddRolls(Roll[] rolls)
            {
                if (rolls.Length is 0)
                    return;

                _blocks.Add(new StatsBlock(rolls, _strings));
                _blocks.Add(new HistogramBlock(rolls, _scale, _barsBuilder, _strings));
            }
        }
    }
}
