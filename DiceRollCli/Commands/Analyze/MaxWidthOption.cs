using System.CommandLine;

namespace DiceRoll
{
    internal sealed class MaxWidthOption : Option<int>
    {
        public MaxWidthOption(AnalyzeCommandStrings strings, int defaultMaxWidth) : base("--max-width", "-w")
        {
            Description = strings.MaxWidthOptionDescription;
            DefaultValueFactory = _ => defaultMaxWidth;
        }
    }
}
