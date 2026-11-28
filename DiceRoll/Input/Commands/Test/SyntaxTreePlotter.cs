using System.CommandLine;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll
{
    /// <summary>Выводит дерево разбора как есть: каждый узел и его дети, без интерпретации.</summary>
    internal sealed class SyntaxTreePlotter
    {
        private const string ChildTip = "├─";
        private const string LastChildTip = "└─";
        private const string ChildIndent = "│ ";
        private const string LastChildIndent = "  ";

        private readonly IConsole _output;
        private readonly ParseDebugCommandStrings _strings;

        public SyntaxTreePlotter(IConsole output, ParseDebugCommandStrings strings)
        {
            _output = output;
            _strings = strings;
        }

        public void Plot(SyntaxNode root) =>
            Write(root, indent: null, isLast: true);

        private void Write(SyntaxNode node, string indent, bool isLast)
        {
            if (indent is not null)
                _output.Write(indent + (isLast ? LastChildTip : ChildTip));

            _output.WriteLine($"* {Describe(node)}");

            string childIndent = indent is null ? string.Empty : indent + (isLast ? LastChildIndent : ChildIndent);

            for (int i = 0; i < node.Children.Count; i++)
                Write(node.Children[i], childIndent, i == node.Children.Count - 1);
        }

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
