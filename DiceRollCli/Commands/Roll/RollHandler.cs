using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Что бросить и как показать: всё, что нужно команде roll, без привязки к командной строке.</summary>
    internal sealed class RollRequest
    {
        public IReadOnlyList<string> Expression { get; }

        public int Times { get; }

        public RollPresentation Presentation { get; }

        public RollRequest(IReadOnlyList<string> expression, int times, RollPresentation presentation)
        {
            Expression = expression;
            Times = times;
            Presentation = presentation;
        }
    }

    /// <summary>Бросает выражение нужное число раз.</summary>
    internal sealed class RollHandler
    {
        /// <summary>Только итог: «14».</summary>
        public RollPresentation Results { get; }

        /// <summary>Итог и каждый шаг вычисления деревом.</summary>
        public RollPresentation Trees { get; }

        private readonly ExpressionInput _input;

        public RollHandler(RollCommandStrings strings, ExpressionInput input)
        {
            _input = input;
            Results = new ResultPresentation(new RollResultVisitor(strings.FailedToPass));
            Trees = new TreePresentation(ExpressionTreePlotter.CreateDefault(strings));
        }

        public Block Handle(RollRequest request) =>
            _input.Render(request.Expression, tree => Roll(tree, request));

        private static Block Roll(ExpressionTree tree, RollRequest request)
        {
            Block[] rolls = new Block[request.Times];

            for (int i = 0; i < rolls.Length; i++)
            {
                tree.Root.Node.NextEvaluation();
                rolls[i] = request.Presentation.Present(tree);
            }

            return new StackBlock(rolls);
        }
    }

    /// <summary>
    /// Вывод одного броска. Значения узлов меняются при следующем броске, поэтому блок фиксирует их сразу,
    /// а не при раскладке.
    /// </summary>
    internal abstract class RollPresentation
    {
        public abstract Block Present(ExpressionTree tree);
    }

    internal sealed class ResultPresentation : RollPresentation
    {
        private readonly RollResultVisitor _visitor;

        public ResultPresentation(RollResultVisitor visitor) =>
            _visitor = visitor;

        public override Block Present(ExpressionTree tree) =>
            TextBlock.Of(_visitor.VisitForString(tree.Root.Node), Style.Value);
    }

    internal sealed class TreePresentation : RollPresentation
    {
        private readonly ExpressionTreePlotter _plotter;

        public TreePresentation(ExpressionTreePlotter plotter) =>
            _plotter = plotter;

        public override Block Present(ExpressionTree tree) =>
            _plotter.Plot(tree);
    }

    /// <summary>Итог броска строкой: число, true/false, «Failed to pass» или [значения].</summary>
    internal sealed class RollResultVisitor : INodeVisitor
    {
        private readonly string _failedToPass;
        private string _visitResult;

        public RollResultVisitor(string failedToPass) =>
            _failedToPass = failedToPass;

        public void ForNumeric(INumeric numeric) =>
            _visitResult = numeric.CachedEvaluation.ToString();

        public void ForOperation(IOperation operation) =>
            _visitResult = operation.CachedEvaluation.GetIfExists(out Outcome outcome) ?
                outcome.ToString() :
                _failedToPass;

        // in a sequence of sequences an element is a list, even one that also reads as a number (a composite)
        public void ForSequence<T>(ISequence<T> sequence) where T : INode
        {
            IEnumerable<string> elements = sequence.Select(x =>
                sequence is ISequence<ISequence> && x is ISequence<INode> inner
                    ? VisitSequenceForString(inner)
                    : VisitForString(x));

            _visitResult = $"[{string.Join(", ", elements)}]";
        }

        public void ForAssertion(IAssertion assertion) =>
            _visitResult = BooleanLiterals.Of(assertion.CachedEvaluation);

        public string VisitForString(INode node)
        {
            node.Visit(this);
            return _visitResult;
        }

        private string VisitSequenceForString<T>(ISequence<T> sequence) where T : INode
        {
            ForSequence(sequence);
            return _visitResult;
        }
    }
}
