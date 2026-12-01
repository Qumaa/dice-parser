using System.CommandLine;

namespace DiceRoll
{
    internal sealed class TreeOption : Option<bool>
    {
        public TreeOption(RollCommandStrings strings) : base("--tree", "-t") =>
            Description = strings.TreeOptionDescription;
    }
}
