using System;
using System.Collections.Generic;

namespace DiceRoll.Rendering
{
    /// <summary>
    /// Строка дерева и её дети. Плоттеры (дерево разбора, дерево броска) только решают, что написать на строке
    /// и какие дети у узла, а ветки и переносы рисует <see cref="TreeBlock"/>.
    /// </summary>
    public sealed class PlotNode
    {
        private static readonly PlotNode[] NoChildren = Array.Empty<PlotNode>();

        public string Line { get; }

        public IReadOnlyList<PlotNode> Children { get; }

        public PlotNode(string line) : this(line, NoChildren) { }

        public PlotNode(string line, IReadOnlyList<PlotNode> children)
        {
            Line = line;
            Children = children;
        }
    }
}
