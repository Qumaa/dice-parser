using System.CommandLine;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>
    /// Дерево команд, общее для командной строки и интерактивного режима. Своего действия у корня нет:
    /// его задаёт режим (в однократном — переход в интерактивный режим, в интерактивном — ничего).
    /// </summary>
    internal sealed class DiceCommand : RootCommand
    {
        public DiceCommand(DiceCommandStrings strings, BlockOutput output) : base(strings.Description)
        {
            DiceExpressionArgument argument = new(strings);
            ExpressionInput input = ExpressionInput.Create(strings.Expression);

            Add(new RollCommand(strings.Roll, argument, input, output));
            Add(new AnalyzeCommand(strings.Analyze, argument, new DiscreteBarsBuilder(), input, output));
            Add(new ParseDebugCommand(strings.ParseDebug, argument, output));
            Add(new AliasCommand(strings.Alias, strings.UnderDevelopment, output));
        }
    }
}
