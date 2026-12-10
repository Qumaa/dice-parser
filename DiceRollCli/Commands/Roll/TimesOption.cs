using System.CommandLine;
using System.CommandLine.Parsing;

namespace DiceRoll
{
    internal sealed class TimesOption : Option<int>
    {
        private const int _DEFAULT_MAX_TIMES = 25;

        public TimesOption(RollCommandStrings strings, int maxTimes = _DEFAULT_MAX_TIMES) : base("--times", "-x")
        {
            Description = strings.TimesOptionDescription;
            DefaultValueFactory = _ => 1;
            Validators.Add(result => Validate(result, strings, maxTimes));
        }

        private static void Validate(OptionResult result, RollCommandStrings strings, int maxTimes)
        {
            // a value that isn't a number is reported by the parser itself; reading it here would throw
            if (result.Implicit || result.Tokens.Count != 1 || !int.TryParse(result.Tokens[0].Value, out int times))
                return;

            if (times < 1 || times > maxTimes)
                result.AddError(strings.TimesOutOfRange(times, maxTimes));
        }
    }
}
