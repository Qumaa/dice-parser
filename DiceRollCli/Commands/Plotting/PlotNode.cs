using System.Collections.Generic;
using System.CommandLine;

namespace DiceRoll
{
    /// <summary>
    /// Готовая к выводу строка дерева и её дети. Плоттеры (дерево разбора, дерево броска) только решают,
    /// что написать на строке и какие дети у узла, а отрисовкой веток занимается <see cref="TreeWriter"/>.
    /// </summary>
    internal sealed class PlotNode
    {
        private static readonly PlotNode[] NoChildren = System.Array.Empty<PlotNode>();

        public string Line { get; }

        public IReadOnlyList<PlotNode> Children { get; }

        public PlotNode(string line) : this(line, NoChildren) { }

        public PlotNode(string line, IReadOnlyList<PlotNode> children)
        {
            Line = line;
            Children = children;
        }
    }

    /// <summary>Рисует дерево <see cref="PlotNode"/>: «* строка», дети — на ветках ├─ / └─.</summary>
    internal static class TreeWriter
    {
        private const string ChildTip = "├─";
        private const string LastChildTip = "└─";
        private const string ChildIndent = "│ ";
        private const string LastChildIndent = "  ";

        public static void Write(IConsole output, PlotNode root) =>
            Write(output, root, indent: null, isLast: true);

        private static void Write(IConsole output, PlotNode node, string indent, bool isLast)
        {
            if (indent is not null)
                output.Write(indent + (isLast ? LastChildTip : ChildTip));

            output.WriteLine($"* {node.Line}");

            string childIndent = indent is null ? string.Empty : indent + (isLast ? LastChildIndent : ChildIndent);

            for (int i = 0; i < node.Children.Count; i++)
                Write(output, node.Children[i], childIndent, i == node.Children.Count - 1);
        }
    }
}
