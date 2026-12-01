using System;
using System.Collections.Generic;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Всё, что выведено за сеанс. Хранит блоки, а не строки, поэтому при смене ширины окна раскладывается заново.
    /// Прокрутка отсчитывается от низа: при смене размера окна внизу остаётся то же, что было.
    /// </summary>
    internal sealed class History : BlockOutput
    {
        private readonly List<Entry> _entries = new();

        // lines scrolled up from the bottom
        private int _scroll;

        public override void Write(Block block)
        {
            _entries.Add(new Entry(block));
            _scroll = 0;
        }

        /// <summary>Строки, которые видны в окне истории высотой <paramref name="height"/>.</summary>
        public IReadOnlyList<Line> Visible(int width, int height)
        {
            List<Line> lines = new();

            foreach (Entry entry in _entries)
                lines.AddRange(entry.Layout(width));

            _scroll = Math.Min(_scroll, Math.Max(0, lines.Count - height));

            int end = lines.Count - _scroll;
            int start = Math.Max(0, end - height);

            return lines.GetRange(start, end - start);
        }

        public void ScrollUp(int lines) =>
            _scroll += lines;

        public void ScrollDown(int lines) =>
            _scroll = Math.Max(0, _scroll - lines);

        /// <summary>Блок и его раскладка под последнюю ширину: пока окно не меняется, раскладывать заново не нужно.</summary>
        private sealed class Entry
        {
            private readonly Block _block;

            private int _width;
            private IReadOnlyList<Line> _lines = Array.Empty<Line>();

            public Entry(Block block) =>
                _block = block;

            public IReadOnlyList<Line> Layout(int width)
            {
                if (width != _width)
                {
                    _lines = _block.Layout(width);
                    _width = width;
                }

                return _lines;
            }
        }
    }
}
