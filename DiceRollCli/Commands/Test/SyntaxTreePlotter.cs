using System.Linq;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Выводит дерево разбора как есть: каждый узел и его дети, без интерпретации.</summary>
    internal sealed class SyntaxTreePlotter
    {
        private readonly ParseDebugCommandStrings _strings;

        public SyntaxTreePlotter(ParseDebugCommandStrings strings) =>
            _strings = strings;

        public Block Plot(SyntaxNode root) =>
            new TreeBlock(ToPlotNode(root));

        private PlotNode ToPlotNode(SyntaxNode node) =>
            new(Describe(node), node.Children.Select(ToPlotNode).ToArray());

        private string Describe(SyntaxNode node)
        {
            string text = $"'{node.Text}'";

            string description = node switch
            {
                RuleNode rule => $"{rule.Name} {text}",
                ListNode => $"{_strings.List} {text}",
                SequenceNode => $"{_strings.Sequence} {text}",
                MissingNode => _strings.Missing,
                _ => text
            };

            return node.IsSynthetic ? $"{description} {_strings.Default}" : description;
        }
    }
}
