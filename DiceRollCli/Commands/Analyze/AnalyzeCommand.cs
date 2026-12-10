using System.CommandLine;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Команда analyze в командной строке: собирает <see cref="AnalyzeRequest"/> из аргументов и опций.</summary>
    internal sealed class AnalyzeCommand : Command
    {
        private const int DefaultMaxWidth = 64;

        public AnalyzeCommand(AnalyzeCommandStrings strings, DiceExpressionArgument argument,
            AnalyzeBarsBuilder barsBuilder, ExpressionInput input, BlockOutput output) : base("analyze", strings.Description)
        {
            Aliases.Add("a");
            Add(argument);

            MaxWidthOption maxWidthOption = new(strings, DefaultMaxWidth);
            Add(maxWidthOption);

            NormalizePlotBarsOption normalizeOption = new(strings, false);
            Add(normalizeOption);

            AnalyzeHandler handler = new(strings, barsBuilder, input);

            SetAction(result => output.Write(handler.Handle(new AnalyzeRequest(
                result.GetValue(argument).ToArray(),
                result.GetValue(normalizeOption) ? NormalizedBarScale.Instance : FixedBarScale.Instance,
                WidthOf(result.GetValue(maxWidthOption))))));
        }

        // the option reads 0 or less as "as wide as the terminal"
        private static WidthLimit WidthOf(int maxWidth) =>
            maxWidth > 0 ? new MaxWidthLimit(maxWidth) : NoWidthLimit.Instance;
    }
}
