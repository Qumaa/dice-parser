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

        // where the last frame has the input; before the first frame, nowhere
        private InputPlacement _input = InputPlacement.Nowhere;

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
            IReadOnlyList<Span> typed = WithContinuation(analysis, out Insertion continuation);
            InputRows input = new(
                typed.Prepend(new Span(_strings.Prompt, Style.Muted)).ToArray(),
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

            _input = new InputPlacement(
                inputTop - skipped, input.Lines.Count, width, _strings.Prompt.Length, continuation);

            return new Frame(
                size,
                rows.Skip(skipped).Select(x => x.Clip(width)).ToArray(),
                new CursorPosition(Math.Max(0, inputTop + input.CursorRow - skipped), input.CursorColumn));
        }

        /// <summary>
        /// Место в тексте ввода, которое показывает клетка <paramref name="cell"/> последнего кадра, если она в строке
        /// ввода: так нажатие в текст ставит туда курсор.
        /// </summary>
        public bool TryLocateInput(CursorPosition cell, out int position) =>
            _input.TryLocate(cell, out position);

        /// <summary>
        /// Ввод, в котором серым стоит то, что допишет Tab к слову у курсора: в конце слова. Курсор остаётся на месте.
        /// </summary>
        /// <param name="continuation">Куда встало серое продолжение; без него — пустая вставка.</param>
        private IReadOnlyList<Span> WithContinuation(InputAnalysis analysis, out Insertion continuation)
        {
            if (!TabCompletion.TryContinueWord(_editor.Text, _editor.Cursor, analysis.Completions,
                    out WordContinuation word))
            {
                continuation = Insertion.Empty;
                return analysis.Input;
            }

            continuation = new Insertion(word.To, word.Rest.Length);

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

        /// <summary>Показанное во вводе, чего нет в тексте: <paramref name="Length"/> символов перед <paramref name="At"/>.</summary>
        private sealed record Insertion(int At, int Length)
        {
            public static readonly Insertion Empty = new(0, 0);
        }

        /// <summary>Где строка ввода стоит в кадре: ряды, с которых она начинается, и что в ней не из текста.</summary>
        private sealed class InputPlacement
        {
            public static readonly InputPlacement Nowhere = new(0, 0, 1, 0, Insertion.Empty);

            private readonly int _top;
            private readonly int _rows;
            private readonly int _width;
            private readonly int _prompt;
            private readonly Insertion _continuation;

            /// <param name="top">Ряд кадра с началом ввода; выше кадра, если низкое окно срезало его верх.</param>
            /// <param name="rows">Сколько рядов занимает ввод.</param>
            /// <param name="width">Ширина рядов, по которой ввод переносится посимвольно.</param>
            /// <param name="prompt">Ширина приглашения перед текстом.</param>
            /// <param name="continuation">Серое продолжение слова для Tab.</param>
            public InputPlacement(int top, int rows, int width, int prompt, Insertion continuation)
            {
                _top = top;
                _rows = rows;
                _width = width;
                _prompt = prompt;
                _continuation = continuation;
            }

            /// <returns>
            /// Место в тексте; дальше конца текста, если клетка правее него, — его отсекает редактор.
            /// </returns>
            public bool TryLocate(CursorPosition cell, out int position)
            {
                int row = cell.Row - _top;

                if (row < 0 || row >= _rows)
                {
                    position = 0;
                    return false;
                }

                int shown = row * _width + cell.Column - _prompt;

                // the continuation isn't text: a tap on it is the end of the word, and what follows it moves back
                position = shown > _continuation.At
                    ? Math.Max(_continuation.At, shown - _continuation.Length)
                    : Math.Max(0, shown);

                return true;
            }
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
