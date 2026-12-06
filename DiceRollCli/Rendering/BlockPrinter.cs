using System;
using System.Collections.Generic;
using System.IO;

namespace DiceRoll.Rendering
{
    /// <summary>Как участок текста попадает в вывод: со стилем или без.</summary>
    public abstract class SpanFormat
    {
        public abstract void Write(TextWriter output, Span span);
    }

    /// <summary>Только текст: для перенаправленного вывода.</summary>
    public sealed class PlainSpanFormat : SpanFormat
    {
        public static readonly PlainSpanFormat Instance = new();

        private PlainSpanFormat() { }

        public override void Write(TextWriter output, Span span) =>
            output.Write(span.Text);
    }

    /// <summary>Текст в ANSI-последовательностях цвета из <see cref="Theme"/>.</summary>
    public sealed class AnsiSpanFormat : SpanFormat
    {
        private const string Escape = "\u001b[";
        private const string Reset = Escape + "0m";

        private readonly Theme _theme;

        public AnsiSpanFormat(Theme theme) =>
            _theme = theme;

        public override void Write(TextWriter output, Span span)
        {
            if (!_theme.TryGetCode(span.Style, out string code))
            {
                output.Write(span.Text);
                return;
            }

            output.Write(Escape);
            output.Write(code);
            output.Write('m');
            output.Write(span.Text);
            output.Write(Reset);
        }
    }

    /// <summary>Цвета стилей как параметры ANSI SGR («1» — жирный, «91» — ярко-красный и т. д.).</summary>
    public sealed class Theme
    {
        public static readonly Theme Default = new(new Dictionary<Style, string>
        {
            [Style.Header] = "1",
            [Style.Muted] = "90",
            [Style.Value] = "36",
            [Style.Error] = "91",
            [Style.Keyword] = "33",
            [Style.Command] = "1;32",
            [Style.Option] = "35"
        });

        private readonly IReadOnlyDictionary<Style, string> _codes;

        public Theme(IReadOnlyDictionary<Style, string> codes) =>
            _codes = codes;

        public bool TryGetCode(Style style, out string code) =>
            _codes.TryGetValue(style, out code);
    }

    /// <summary>Печатает блоки один раз, под ширину, известную на момент печати (однократный режим).</summary>
    public sealed class BlockPrinter : BlockOutput
    {
        // a redirected output has no window to take the width from
        private const int RedirectedWidth = 80;

        private readonly TextWriter _output;
        private readonly int _width;
        private readonly SpanFormat _format;

        public BlockPrinter(TextWriter output, int width, SpanFormat format)
        {
            _output = output;
            _width = width;
            _format = format;
        }

        public static BlockPrinter ForConsole()
        {
            if (Console.IsOutputRedirected)
                return new BlockPrinter(Console.Out, RedirectedWidth, PlainSpanFormat.Instance);

            SpanFormat format = VirtualTerminal.TryEnable()
                ? new AnsiSpanFormat(Theme.Default)
                : PlainSpanFormat.Instance;

            return new BlockPrinter(Console.Out, Console.WindowWidth, format);
        }

        public override void Write(Block block)
        {
            foreach (Line line in block.Layout(_width))
            {
                foreach (Span span in line.Spans)
                    _format.Write(_output, span);

                _output.WriteLine();
            }
        }
    }
}
