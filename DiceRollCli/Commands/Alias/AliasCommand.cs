using System.CommandLine;
using DiceRoll.Rendering;

namespace DiceRoll
{
    internal sealed class AliasCommand : Command
    {
        public AliasCommand(AliasCommandStrings strings, string underDevelopment, BlockOutput output) :
            base("alias", strings.Description) =>
            SetAction(_ => output.Write(TextBlock.Plain(underDevelopment)));
    }
}
