namespace DiceRoll.Interactive
{
    public abstract class InteractiveStrings
    {
        public abstract string Prompt { get; }

        public abstract string Welcome { get; }

        public abstract string KeysHint { get; }

        public abstract string ExitDescription { get; }

        public abstract string Unavailable { get; }

        /// <summary>Вместо подсказок, которые не поместились.</summary>
        public abstract string MoreHints(int count);
    }
}
