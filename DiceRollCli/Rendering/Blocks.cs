using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Rendering
{
    /// <summary>
    /// Часть вывода, которая раскладывается в строки под заданную ширину. Блок хранит смысл, а не готовые строки,
    /// поэтому его можно разложить заново, когда ширина изменится.
    /// </summary>
    public abstract class Block
    {
        public abstract IReadOnlyList<Line> Layout(int width);
    }

    /// <summary>Абзац: переносится по словам.</summary>
    public sealed class TextBlock : Block
    {
        private readonly IReadOnlyList<Span> _spans;

        public TextBlock(IReadOnlyList<Span> spans) =>
            _spans = spans;

        public TextBlock(params Span[] spans) : this((IReadOnlyList<Span>)spans) { }

        public static TextBlock Of(string text, Style style) =>
            new(new Span(text, style));

        public static TextBlock Plain(string text) =>
            Of(text, Style.Plain);

        public override IReadOnlyList<Line> Layout(int width) =>
            LineWrapper.Wrap(_spans, width);
    }

    /// <summary>Текст со своими строками и выравниванием: каждая строка режется по ширине посимвольно.</summary>
    public sealed class PreformattedBlock : Block
    {
        private readonly IReadOnlyList<string> _lines;
        private readonly Style _style;

        public PreformattedBlock(string text, Style style)
        {
            _lines = text.Replace("\r\n", "\n").Split('\n');
            _style = style;
        }

        public override IReadOnlyList<Line> Layout(int width) =>
            _lines.SelectMany(x => LineWrapper.Cut(new[] { new Span(x, _style) }, width)).ToArray();
    }

    /// <summary>Блоки друг под другом.</summary>
    public sealed class StackBlock : Block
    {
        private readonly IReadOnlyList<Block> _blocks;

        public StackBlock(IReadOnlyList<Block> blocks) =>
            _blocks = blocks;

        public StackBlock(params Block[] blocks) : this((IReadOnlyList<Block>)blocks) { }

        public override IReadOnlyList<Line> Layout(int width) =>
            _blocks.SelectMany(x => x.Layout(width)).ToArray();
    }

    /// <summary>Ничего: ни одной строки.</summary>
    public sealed class EmptyBlock : Block
    {
        public static readonly EmptyBlock Instance = new();

        private EmptyBlock() { }

        public override IReadOnlyList<Line> Layout(int width) =>
            Array.Empty<Line>();
    }

    /// <summary>Пустая строка.</summary>
    public sealed class BlankBlock : Block
    {
        public static readonly BlankBlock Instance = new();

        private static readonly Line[] Lines = { Line.Empty };

        private BlankBlock() { }

        public override IReadOnlyList<Line> Layout(int width) =>
            Lines;
    }

    /// <summary>Разделитель во всю ширину: «=====».</summary>
    public sealed class RuleBlock : Block
    {
        private readonly char _fill;
        private readonly Style _style;

        public RuleBlock(char fill, Style style)
        {
            _fill = fill;
            _style = style;
        }

        public override IReadOnlyList<Line> Layout(int width) =>
            new[] { Line.Of(new string(_fill, Math.Max(1, width)), _style) };
    }

    /// <summary>Ограничивает ширину вложенного блока: он раскладывается не шире <c>maxWidth</c>.</summary>
    public sealed class MaxWidthBlock : Block
    {
        private readonly Block _inner;
        private readonly int _maxWidth;

        public MaxWidthBlock(Block inner, int maxWidth)
        {
            _inner = inner;
            _maxWidth = maxWidth;
        }

        public override IReadOnlyList<Line> Layout(int width) =>
            _inner.Layout(Math.Min(width, _maxWidth));
    }
}
