using System.CommandLine;

namespace DiceRoll
{
    internal sealed class AliasCommand : Command
    {
        public AliasCommand(AliasCommandStrings strings) : base("alias", strings.Description) =>
            SetAction(result => result.InvocationConfiguration.Output.WriteLine(DiceCommandStrings.WIP));
    }
}
