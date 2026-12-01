using System.Collections.Generic;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>Что экран показывает о набираемой строке: её саму (с подсветкой) и панель под ней.</summary>
    internal sealed class InputAnalysis
    {
        public IReadOnlyList<Span> Input { get; }

        public Block Hints { get; }

        public InputAnalysis(IReadOnlyList<Span> input, Block hints)
        {
            Input = input;
            Hints = hints;
        }
    }

    /// <summary>
    /// Разбирает строку по мере набора. Сюда подключится подсветка ошибок и подсказки следующего токена из разбора
    /// Эрли; пока строка не подсвечивается, а в панели — подсказка по клавишам.
    /// </summary>
    internal abstract class InputAnalyzer
    {
        public abstract InputAnalysis Analyze(string input);
    }

    internal sealed class PlainInputAnalyzer : InputAnalyzer
    {
        private readonly Block _hints;

        public PlainInputAnalyzer(InteractiveStrings strings) =>
            _hints = TextBlock.Of(strings.KeysHint, Style.Muted);

        public override InputAnalysis Analyze(string input) =>
            new(new[] { Span.Plain(input) }, _hints);
    }
}
