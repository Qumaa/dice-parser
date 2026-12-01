using System.CommandLine;
using DiceRoll.Rendering;

namespace DiceRoll
{
    internal sealed class AliasCommand : Command
    {
        public AliasCommand(AliasCommandStrings strings, BlockOutput output) : base("alias", strings.Description) =>
            SetAction(_ => output.Write(TextBlock.Plain(DiceCommandStrings.WIP)));
    }
}
