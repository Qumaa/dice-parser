namespace DiceRoll
{
    public sealed class ParseDebugCommandStrings
    {
        public readonly string Description = "Parse the passed expression with the grammar engine and display the syntax tree";
        public readonly string InputHeader = "Input";
        public readonly string AmbiguousHeader = "Ambiguous input, possible readings";
        public readonly string ReadingHeader = "Reading";
        public readonly string Missing = "(missing)";
        public readonly string Default = "(default)";
        public readonly string List = "list";
        public readonly string Sequence = "sequence";
    }
}
