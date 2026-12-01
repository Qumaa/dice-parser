namespace DiceRoll.Interactive
{
    public sealed class InteractiveStrings
    {
        public readonly string Prompt = "> ";

        public readonly string Welcome =
            "Type a command without 'dice' in front: 'roll 2d6', 'analyze 4d6 highest 3'. " +
            "'--help' lists the commands, 'exit' leaves.";

        public readonly string KeysHint =
            "Enter — run · ↑/↓ — previous input · PgUp/PgDn — scroll · Esc — clear · Ctrl+C or 'exit' — quit";

        public readonly string ExitDescription = "Leave the interactive mode";

        public readonly string Unavailable =
            "The interactive mode needs a terminal: the input or output is redirected, " +
            "or the console doesn't support ANSI sequences. Pass a command instead, e.g. 'dice roll 2d6'.";
    }
}
