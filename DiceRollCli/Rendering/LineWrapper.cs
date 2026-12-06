using System;
using System.Collections.Generic;

namespace DiceRoll.Rendering
{
    /// <summary>Разбивает участки текста на строки заданной ширины.</summary>
    public static class LineWrapper
    {
        /// <summary>По словам: перенос на пробелах, слово длиннее строки режется.</summary>
        public static IReadOnlyList<Line> Wrap(IEnumerable<Span> spans, int width)
        {
            LineAccumulator lines = new(width);

            foreach (Span span in spans)
            foreach (string word in Words(span.Text))
                AppendWord(lines, word, span.Style);

            return lines.Finish();
        }

        /// <summary>По символам, без поиска пробелов: сохраняет выравнивание (например, указатель «^» под ошибкой).</summary>
        public static IReadOnlyList<Line> Cut(IEnumerable<Span> spans, int width)
        {
            LineAccumulator lines = new(width);

            foreach (Span span in spans)
                AppendCut(lines, span.Text, span.Style);

            return lines.Finish();
        }

        private static void AppendWord(LineAccumulator lines, string word, Style style)
        {
            int visible = word.TrimEnd(' ').Length;

            if (visible > lines.Remaining && lines.HasContent)
                lines.Break();

            if (visible > lines.Remaining)
            {
                AppendCut(lines, word, style);
                return;
            }

            // trailing spaces that don't fit are dropped: they would only end the line
            lines.Append(word.Substring(0, Math.Min(word.Length, lines.Remaining)), style);
        }

        private static void AppendCut(LineAccumulator lines, string text, Style style)
        {
            int start = 0;

            while (text.Length - start > lines.Remaining)
            {
                int length = lines.Remaining;
                lines.Append(text.Substring(start, length), style);
                lines.Break();
                start += length;
            }

            lines.Append(text.Substring(start), style);
        }

        // "a  bc d" -> "a  ", "bc ", "d": each word keeps the spaces after it
        private static IEnumerable<string> Words(string text)
        {
            int start = 0;

            for (int i = 1; i < text.Length; i++)
                if (text[i] != ' ' && text[i - 1] == ' ')
                {
                    yield return text.Substring(start, i - start);
                    start = i;
                }

            if (start < text.Length)
                yield return text.Substring(start);
        }

        private sealed class LineAccumulator
        {
            private readonly int _width;
            private readonly List<Line> _lines = new();
            private List<Span> _current = new();
            private int _currentWidth;

            public LineAccumulator(int width) =>
                _width = Math.Max(1, width);

            public int Remaining => _width - _currentWidth;

            public bool HasContent => _currentWidth > 0;

            public void Append(string text, Style style)
            {
                if (text.Length is 0)
                    return;

                // words of one style stay one span
                if (_current.Count > 0 && _current[^1].Style == style)
                    _current[^1] = new Span(_current[^1].Text + text, style);
                else
                    _current.Add(new Span(text, style));

                _currentWidth += text.Length;
            }

            public void Break()
            {
                _lines.Add(new Line(_current));
                _current = new List<Span>();
                _currentWidth = 0;
            }

            public IReadOnlyList<Line> Finish()
            {
                Break();
                return _lines;
            }
        }
    }
}
