using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Всё, что выведено за сеанс, по записям: запись — эхо команды и её вывод. Новая запись встаёт сверху, старые
    /// съезжают вниз, а внутри записи строки идут как обычно, сверху вниз. Хранит блоки, а не строки, поэтому при смене
    /// ширины окна раскладывается заново. Прокрутка отсчитывается от верха: вниз — к старому.
    /// </summary>
    internal sealed class History : BlockOutput
    {
        private readonly List<Record> _records = new();

        // lines scrolled down from the top
        private int _scroll;

        /// <summary>Начинает новую запись: она встаёт наверх, и вид возвращается к ней.</summary>
        public void Begin()
        {
            _records.Add(new Record());
            _scroll = 0;
        }

        /// <summary>Дописывает блок в последнюю запись (или в первую, если записей ещё нет).</summary>
        public override void Write(Block block)
        {
            if (_records.Count is 0)
                Begin();

            _records[^1].Add(block);
        }

        /// <summary>Строки, которые видны в окне истории высотой <paramref name="height"/>.</summary>
        public IReadOnlyList<Line> Visible(int width, int height)
        {
            List<Line> lines = Lines(width);

            _scroll = Math.Min(_scroll, Math.Max(0, lines.Count - height));

            return lines.GetRange(_scroll, Math.Min(height, lines.Count - _scroll));
        }

        /// <summary>Сколько строк вся история занимает при ширине <paramref name="width"/>.</summary>
        public int Length(int width) =>
            Lines(width).Count;

        private List<Line> Lines(int width)
        {
            List<Line> lines = new();

            // the newest first, a blank line between the records
            foreach (Record record in Enumerable.Reverse(_records))
            {
                if (lines.Count > 0)
                    lines.Add(Line.Empty);

                lines.AddRange(record.Layout(width));
            }

            return lines;
        }

        /// <summary>Видно ли начало истории, то есть самый свежий вывод: выше прокручивать некуда.</summary>
        public bool AtTop => _scroll is 0;

        /// <summary>К более старому выводу.</summary>
        public void ScrollDown(int lines) =>
            _scroll += lines;

        /// <summary>К более свежему выводу.</summary>
        public void ScrollUp(int lines) =>
            _scroll = Math.Max(0, _scroll - lines);

        /// <summary>Блоки одной записи; каждый помнит раскладку под последнюю ширину.</summary>
        private sealed class Record
        {
            private readonly List<Entry> _entries = new();

            public void Add(Block block) =>
                _entries.Add(new Entry(block));

            public IEnumerable<Line> Layout(int width) =>
                _entries.SelectMany(x => x.Layout(width));
        }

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
