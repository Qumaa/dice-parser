using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Раскладка экрана снизу вверх: в последних рядах подсказка по клавишам, над ней строка ввода, над ней — панель
    /// с ошибкой ввода (если она есть) и разделитель, а всё место выше занимает история, свежий вывод сверху. Пока
    /// ошибки нет, строка ввода стоит на неподвижном месте у низа окна. Ввод переносится посимвольно, чтобы курсор
    /// было легко поставить на его место.
    /// </summary>
    internal sealed class InteractiveScreen
    {
        private const char RuleFill = '─';

        // the panel takes at least this part of the room above the input, and more if the history doesn't need it
        private const int PanelShareDivisor = 2;

        private readonly History _history;
        private readonly LineEditor _editor;
        private readonly InputAnalyzer _analyzer;
        private readonly Explanation _explanation;
        private readonly InteractiveStrings _strings;
        private readonly Block _footer;

        /// <summary>Сколько рядов досталось истории в последнем кадре: на столько листают PgUp/PgDn.</summary>
        public int HistoryHeight { get; private set; }

        public InteractiveScreen(History history, LineEditor editor, InputAnalyzer analyzer, Explanation explanation,
            InteractiveStrings strings)
        {
            _history = history;
            _editor = editor;
            _analyzer = analyzer;
            _explanation = explanation;
            _strings = strings;
            _footer = TextBlock.Of(strings.KeysHint, Style.Muted);
        }

        public Frame Compose(ScreenSize size)
        {
            int width = Math.Max(1, size.Width);
            int height = Math.Max(1, size.Height);

            InputAnalysis analysis = _analyzer.Analyze(_editor.Text, _editor.Cursor);
            InputRows input = new(
                WithContinuation(analysis).Prepend(new Span(_strings.Prompt, Style.Muted)).ToArray(),
                _strings.Prompt.Length + _editor.Cursor,
                width);

            IReadOnlyList<Line> footer = _footer.Layout(width);
            IReadOnlyList<Line> panel = new StackBlock(analysis.Panel, _explanation.For(_editor.Text)).Layout(width);

            // the rows above the rule over the panel and the input: the panel first, the history gets the rest
            int room = Math.Max(0, height - footer.Count - input.Lines.Count - 1);
            int panelRoom = Math.Max(room / PanelShareDivisor, room - _history.Length(width));
            IReadOnlyList<Line> shownPanel = Fold(panel, panelRoom);
            HistoryHeight = room - shownPanel.Count;

            // the newest output at the top, the empty rows under the oldest
            IReadOnlyList<Line> history = _history.Visible(width, HistoryHeight);
            List<Line> rows = history.Concat(Enumerable.Repeat(Line.Empty, HistoryHeight - history.Count)).ToList();

            rows.Add(Line.Of(new string(RuleFill, width), Style.Muted));
            rows.AddRange(shownPanel);

            int inputTop = rows.Count;
            rows.AddRange(input.Lines);
            rows.AddRange(footer);

            // a window too low even for the input and the keys: the top goes first
            int skipped = Math.Max(0, rows.Count - height);

            return new Frame(
                size,
                rows.Skip(skipped).Select(x => x.Clip(width)).ToArray(),
                new CursorPosition(Math.Max(0, inputTop + input.CursorRow - skipped), input.CursorColumn));
        }

        /// <summary>
        /// Ввод, в котором серым стоит то, что допишет Tab к слову у курсора: в конце слова. Курсор остаётся на месте.
        /// </summary>
        private IReadOnlyList<Span> WithContinuation(InputAnalysis analysis)
        {
            if (!TabCompletion.TryContinueWord(_editor.Text, _editor.Cursor, analysis.Completions,
                    out WordContinuation word))
                return analysis.Input;

            // after the part of the word already standing behind the cursor
            List<Span> before = new();
            List<Span> after = new();
            int position = 0;

            foreach (Span span in analysis.Input)
            {
                int split = Math.Clamp(word.To - position, 0, span.Width);

                if (split > 0)
                    before.Add(new Span(span.Text.Substring(0, split), span.Style));

                if (split < span.Width)
                    after.Add(new Span(span.Text.Substring(split), span.Style));

                position += span.Width;
            }

            before.Add(new Span(word.Rest, Style.Muted));
            before.AddRange(after);

            return before;
        }

        /// <summary>Панель в <paramref name="room"/> рядов; не поместившееся сворачивается в одну строку.</summary>
        private IReadOnlyList<Line> Fold(IReadOnlyList<Line> lines, int room)
        {
            if (lines.Count <= room)
                return lines;

            return room > 0
                ? lines.Take(room - 1).Append(Line.Of(_strings.MoreHints(lines.Count - room + 1), Style.Muted)).ToArray()
                : Array.Empty<Line>();
        }

        /// <summary>Строка ввода, разбитая на ряды ширины окна, и ряд со столбцом курсора в ней.</summary>
        private sealed class InputRows
        {
            public IReadOnlyList<Line> Lines { get; }

            public int CursorRow { get; }

            public int CursorColumn { get; }

            public InputRows(IReadOnlyList<Span> spans, int cursor, int width)
            {
                List<Line> lines = new(LineWrapper.Cut(spans, width));

                // a cursor right after a full row stands at the start of the next one, which has to exist
                int length = spans.Sum(x => x.Width);
                if (length > 0 && length % width is 0)
                    lines.Add(Line.Empty);

                Lines = lines;
                CursorRow = cursor / width;
                CursorColumn = cursor % width;
            }
        }
    }

    /// <summary>
    /// Почему недописанную строку нельзя выполнить: показывается по Enter и видна, пока строка та же.
    /// </summary>
    internal sealed class Explanation
    {
        private string _line = string.Empty;
        private Block _block = EmptyBlock.Instance;

        public void Show(string line, Block block)
        {
            _line = line;
            _block = block;
        }

        public Block For(string line) =>
            line == _line ? _block : EmptyBlock.Instance;
    }
}
