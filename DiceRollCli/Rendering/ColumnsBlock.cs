using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Rendering
{
    /// <summary>Строка из двух колонок: что (написания, имя) и пояснение к нему.</summary>
    public sealed class ColumnsRow
    {
        public Span Left { get; }

        public Span Right { get; }

        public ColumnsRow(Span left, Span right)
        {
            Left = left;
            Right = right;
        }
    }

    /// <summary>
    /// Список в две колонки: левая выровнена по самой длинной записи (но не шире трети строки),
    /// правая переносится по словам с отступом под своим началом.
    /// </summary>
    public sealed class ColumnsBlock : Block
    {
        private const string Gap = "  ";

        private readonly IReadOnlyList<ColumnsRow> _rows;

        public ColumnsBlock(IReadOnlyList<ColumnsRow> rows) =>
            _rows = rows;

        public override IReadOnlyList<Line> Layout(int width)
        {
            if (_rows.Count is 0)
                return Array.Empty<Line>();

            int leftWidth = Math.Min(_rows.Max(x => x.Left.Width), Math.Max(1, width / 3));
            int rightWidth = Math.Max(1, width - leftWidth - Gap.Length);
            List<Line> lines = new();

            foreach (ColumnsRow row in _rows)
            {
                // a long left part takes its own lines, the explanation goes under it
                IReadOnlyList<Line> left = LineWrapper.Wrap(new[] { row.Left }, leftWidth);
                IReadOnlyList<Line> right = row.Right.Width > 0
                    ? LineWrapper.Wrap(new[] { row.Right }, rightWidth)
                    : Array.Empty<Line>();

                for (int i = 0; i < Math.Max(left.Count, right.Count); i++)
                {
                    Line leftLine = i < left.Count ? left[i] : Line.Empty;
                    Span padding = Span.Plain(new string(' ', leftWidth - leftLine.Width) + Gap);

                    lines.Add(i < right.Count
                        ? new Line(leftLine.Spans.Append(padding).Concat(right[i].Spans).ToArray())
                        : leftLine);
                }
            }

            return lines;
        }
    }
}
