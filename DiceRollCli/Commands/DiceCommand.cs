using System.CommandLine;

namespace DiceRoll
{
    internal sealed class DiceCommand : RootCommand
    {
        public DiceCommand(DiceCommandStrings strings) : base(strings.Description)
        {
            DiceExpressionArgument argument = new(strings);

            Add(new RollCommand(strings.Roll, argument));
            Add(new AnalyzeCommand(strings.Analyze, argument, new DiscreteBarsBuilder()));
            Add(new ParseDebugCommand(strings.ParseDebug, argument));
            Add(new AliasCommand(strings.Alias));

            SetAction(result => result.InvocationConfiguration.Output.WriteLine(DiceCommandStrings.WIP));
        }
    }
}
