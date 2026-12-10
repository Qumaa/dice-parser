using System;
using System.Collections.Generic;

namespace DiceRoll.Rendering
{
    /// <summary>
    /// Дерево <see cref="PlotNode"/>: «* строка», дети — на ветках ├─ / └─. Длинная строка узла переносится,
    /// а продолжение остаётся под её началом, не разрывая ветки.
    /// </summary>
    public sealed class TreeBlock : Block
    {
        private const string Bullet = "* ";
        private const string ChildTip = "├─";
        private const string LastChildTip = "└─";
        private const string ChildIndent = "│ ";
        private const string LastChildIndent = "  ";

        // the text keeps at least this much room, even if the branches then stick out of the width
        private const int MinTextWidth = 8;

        private readonly PlotNode _root;

        public TreeBlock(PlotNode root) =>
            _root = root;

        public override IReadOnlyList<Line> Layout(int width)
        {
            List<Line> lines = new();
            LayoutNode(lines, _root, new RootPosition(), width);
            return lines;
        }

        private static void LayoutNode(List<Line> lines, PlotNode node, TreePosition position, int width)
        {
            // the node's children hang from its bullet, so a wrapped line continues past the bullet,
            // with the children's branch passing through when there are children
            string continuation = position.ChildIndent + (node.Children.Count > 0 ? ChildIndent : LastChildIndent);

            int textWidth = Math.Max(MinTextWidth, width - continuation.Length);
            IReadOnlyList<Line> text = LineWrapper.Wrap(new[] { Span.Plain(node.Line) }, textWidth);

            for (int i = 0; i < text.Count; i++)
                lines.Add(text[i].Prepend(i is 0
                    ? new[] { new Span(position.Branch, Style.Muted), new Span(Bullet, Style.Muted) }
                    : new[] { new Span(continuation, Style.Muted) }));

            for (int i = 0; i < node.Children.Count; i++)
            {
                TreePosition child = i == node.Children.Count - 1
                    ? new LastChildPosition(position.ChildIndent)
                    : new ChildPosition(position.ChildIndent);

                LayoutNode(lines, node.Children[i], child, width);
            }
        }

        /// <summary>Где узел в дереве: что рисуется перед ним и перед его детьми.</summary>
        private abstract class TreePosition
        {
            public abstract string Branch { get; }

            public abstract string ChildIndent { get; }
        }

        private sealed class RootPosition : TreePosition
        {
            public override string Branch => string.Empty;

            public override string ChildIndent => string.Empty;
        }

        private sealed class ChildPosition : TreePosition
        {
            private readonly string _indent;

            public ChildPosition(string indent) =>
                _indent = indent;

            public override string Branch => _indent + TreeBlock.ChildTip;

            public override string ChildIndent => _indent + TreeBlock.ChildIndent;
        }

        private sealed class LastChildPosition : TreePosition
        {
            private readonly string _indent;

            public LastChildPosition(string indent) =>
                _indent = indent;

            public override string Branch => _indent + LastChildTip;

            public override string ChildIndent => _indent + LastChildIndent;
        }
    }
}
