namespace DiceRoll
{
    public abstract class RollCommandStrings
    {
        public abstract string Description { get; }

        public abstract string FailedToPass { get; }

        public abstract string InputHeader { get; }

        public abstract string TreeOptionDescription { get; }

        public abstract string TimesOptionDescription { get; }

        public abstract string TimesOutOfRange(int times, int maxTimes);
    }
}
