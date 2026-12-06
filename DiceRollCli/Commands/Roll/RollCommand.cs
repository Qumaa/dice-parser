using System.CommandLine;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Команда roll в командной строке: собирает <see cref="RollRequest"/> из аргументов и опций.</summary>
    internal sealed class RollCommand : Command
    {
        public RollCommand(RollCommandStrings strings, DiceExpressionArgument argument, ExpressionInput input,
            BlockOutput output) :
            base("roll", strings.Description)
        {
            Aliases.Add("r");
            Add(argument);

            TreeOption treeOption = new(strings);
            Add(treeOption);

            TimesOption timesOption = new(strings);
            Add(timesOption);

            RollHandler handler = new(strings, input);

            SetAction(result => output.Write(handler.Handle(new RollRequest(
                result.GetValue(argument).ToArray(),
                result.GetValue(timesOption),
                result.GetValue(treeOption) ? handler.Trees : handler.Results))));
        }
    }
}
