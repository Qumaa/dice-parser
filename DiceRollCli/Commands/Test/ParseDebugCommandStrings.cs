namespace DiceRoll
{
    public abstract class ParseDebugCommandStrings
    {
        public abstract string Description { get; }

        public abstract string InputHeader { get; }

        public abstract string AmbiguousHeader { get; }

        public abstract string ReadingHeader { get; }

        public abstract string Missing { get; }

        public abstract string Default { get; }

        public abstract string List { get; }

        public abstract string Sequence { get; }
    }
}
