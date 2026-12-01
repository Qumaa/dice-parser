using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using DiceRoll.Parsing.Expressions;

namespace DiceRoll
{
    internal sealed class RollCommand : Command
    {
        public RollCommand(RollCommandStrings strings, DiceExpressionArgument argument) : base("roll", strings.Description)
        {
            Aliases.Add("r");
            Add(argument);

            TreeOption treeOption = new(strings);
            Add(treeOption);

            TimesOption timesOption = new(strings);
            Add(timesOption);

            SetAction(result => CommandHandler(result, argument, treeOption, timesOption, strings));
        }

        private static void CommandHandler(ParseResult result, DiceExpressionArgument argument,
            TreeOption treeOption, TimesOption timesOption, RollCommandStrings strings)
        {
            TextWriter output = result.InvocationConfiguration.Output;
            IEnumerable<string> tokens = result.GetValue(argument);

            if (!ExpressionParsingHelper.Try(tokens, output, out ExpressionTree expressionTree))
                return;

            bool tree = result.GetValue(treeOption);
            int times = result.GetValue(timesOption);
            INode node = expressionTree.Root.Node;

            if (tree)
            {
                ExpressionTreePlotter plotter = ExpressionTreePlotter.CreateDefault(strings);

                for (int i = 0; i < times; i++)
                {
                    node.NextEvaluation();
                    plotter.Plot(output, expressionTree);
                }

                return;
            }
            
            Visitor visitor = new(strings.FailedToPass);
            
            for (int i = 0; i < times; i++)
            {
                node.NextEvaluation();
                output.WriteLine(visitor.VisitForString(node));
            }
        }
        
        private sealed class Visitor : INodeVisitor
        {
            private readonly string _failedToPass;
            private string _visitResult;

            public Visitor(string failedToPass)
            {
                _failedToPass = failedToPass;
            }

            public void ForNumeric(INumeric numeric) =>
                _visitResult = numeric.CachedEvaluation.ToString();

            public void ForOperation(IOperation operation) =>
                _visitResult = operation.CachedEvaluation.GetIfExists(out Outcome outcome) ?
                    outcome.ToString() :
                    _failedToPass;

            public void ForSequence<T>(ISequence<T> sequence) where T : INode =>
                _visitResult = $"[{string.Join(", ", sequence.Select(x => VisitForString(x)))}]";

            public void ForAssertion(IAssertion assertion) =>
                _visitResult = assertion.CachedEvaluation.ToString();

            public string VisitForString(INode node)
            {
                node.Visit(this);
                return _visitResult;
            }
        }
    }
}
