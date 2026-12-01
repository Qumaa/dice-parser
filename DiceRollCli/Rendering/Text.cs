using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Rendering
{
    /// <summary>
    /// Смысл участка текста, а не его цвет: цвет выбирает <see cref="Theme"/>, а простой вывод стиль игнорирует.
    /// </summary>
    public sealed class Style
    {
        public static readonly Style Plain = new(nameof(Plain));
        public static readonly Style Header = new(nameof(Header));
        public static readonly Style Muted = new(nameof(Muted));
        public static readonly Style Value = new(nameof(Value));
        public static readonly Style Error = new(nameof(Error));

        public string Name { get; }

        private Style(string name) =>
            Name = name;

        public override string ToString() =>
            Name;
    }

    /// <summary>Участок строки одного стиля. Без переводов строки.</summary>
    public sealed class Span
    {
        public string Text { get; }

        public Style Style { get; }

        // every character is assumed to take one cell: true for the Latin, Cyrillic, box and block characters used here
        public int Width => Text.Length;

        public Span(string text, Style style)
        {
            Text = text;
            Style = style;
        }

        public static Span Plain(string text) =>
            new(text, Style.Plain);
    }

    /// <summary>Одна строка экрана из участков разного стиля.</summary>
    public sealed class Line
    {
        public static readonly Line Empty = new(Array.Empty<Span>());

        public IReadOnlyList<Span> Spans { get; }

        public int Width { get; }

        public Line(IReadOnlyList<Span> spans)
        {
            Spans = spans;
            Width = spans.Sum(x => x.Width);
        }

        public Line(params Span[] spans) : this((IReadOnlyList<Span>)spans) { }

        public static Line Of(string text, Style style) =>
            new(new Span(text, style));

        public static Line Plain(string text) =>
            Of(text, Style.Plain);

        public Line Prepend(IEnumerable<Span> prefix) =>
            new(prefix.Concat(Spans).ToArray());

        public override string ToString() =>
            string.Concat(Spans.Select(x => x.Text));
    }
}
