using System.CommandLine;

namespace DiceRoll
{
    internal sealed class NormalizePlotBarsOption : Option<bool>
    {
        public NormalizePlotBarsOption(AnalyzeCommandStrings strings, bool defaultValue) : base("--normalize", "-n")
        {
            Description = strings.NormalizeOptionDescription;
            DefaultValueFactory = _ => defaultValue;
        }
    }
}
