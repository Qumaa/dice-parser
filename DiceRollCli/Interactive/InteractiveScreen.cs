using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Раскладка экрана: история сверху, под ней разделитель, строка ввода и панель подсказок, прижатые к низу.
    /// Ввод переносится посимвольно, чтобы курсор было легко поставить на его место.
    /// </summary>
    internal sealed class InteractiveScreen
    {
        private const char RuleFill = '─';

        private readonly History _history;
        private readonly LineEditor _editor;
        private readonly InputAnalyzer _analyzer;
        private readonly string _prompt;

        /// <summary>Сколько рядов досталось истории в последнем кадре: на столько листают PgUp/PgDn.</summary>
        public int HistoryHeight { get; private set; }

        public InteractiveScreen(History history, LineEditor editor, InputAnalyzer analyzer, string prompt)
        {
            _history = history;
            _editor = editor;
            _analyzer = analyzer;
            _prompt = prompt;
        }

        public Frame Compose(ScreenSize size)
        {
            int width = Math.Max(1, size.Width);
            int height = Math.Max(1, size.Height);

            InputAnalysis analysis = _analyzer.Analyze(_editor.Text);
            InputRows input = new(
                analysis.Input.Prepend(new Span(_prompt, Style.Muted)).ToArray(),
                _prompt.Length + _editor.Cursor,
                width);

            // the hints may take up to a third of the screen, the history gets whatever is left
            IReadOnlyList<Line> hints = analysis.Hints.Layout(width).Take(Math.Max(1, height / 3)).ToArray();
            HistoryHeight = Math.Max(0, height - input.Lines.Count - hints.Count - 1);

            List<Line> rows = new(_history.Visible(width, HistoryHeight));

            while (rows.Count < HistoryHeight)
                rows.Add(Line.Empty);

            rows.Add(Line.Of(new string(RuleFill, width), Style.Muted));

            int inputTop = rows.Count;
            rows.AddRange(input.Lines);
            rows.AddRange(hints);

            // a window too low even for the input: the top goes first
            int skipped = Math.Max(0, rows.Count - height);

            return new Frame(
                size,
                rows.Skip(skipped).Select(x => x.Clip(width)).ToArray(),
                new CursorPosition(Math.Max(0, inputTop + input.CursorRow - skipped), input.CursorColumn));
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
}
