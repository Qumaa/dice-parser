using System.Collections.Generic;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Что может стоять у курсора: терминал, начиная с <see cref="From"/>. Если <see cref="From"/> левее курсора,
    /// это продолжение уже начатого слова (в <see cref="Completions"/> — его подходящие написания).
    /// </summary>
    public sealed class ExpectedToken
    {
        public Terminal Terminal { get; }

        /// <summary>Где начинается токен: у курсора или в начале набранной его части.</summary>
        public int From { get; }

        /// <summary>
        /// Написания, которыми можно вписать токен с <see cref="From"/>. Пусто у терминалов без перечислимых
        /// написаний (числа): их называют по правилам из <see cref="WantedBy"/>.
        /// </summary>
        public IReadOnlyList<string> Completions { get; }

        /// <summary>Правила, которые ждут этот терминал (технические имена, в порядке объявления).</summary>
        public IReadOnlyList<string> WantedBy { get; }

        internal ExpectedToken(Terminal terminal, int from, IReadOnlyList<string> completions,
            IReadOnlyList<string> wantedBy)
        {
            Terminal = terminal;
            From = from;
            Completions = completions;
            WantedBy = wantedBy;
        }

        public override string ToString() =>
            $"{Terminal.Description} @{From} ({string.Join(", ", WantedBy)})";
    }

    /// <summary>Участок ввода, целиком распознанный как правило.</summary>
    public sealed class RecognizedRule
    {
        public int Start { get; }

        public int Length { get; }

        public int End => Start + Length;

        public string Rule { get; }

        internal RecognizedRule(int start, int length, string rule)
        {
            Start = start;
            Length = length;
            Rule = rule;
        }

        public override string ToString() =>
            $"{Rule} [{Start}, {End})";
    }

    /// <summary>Участок ввода, который читается как терминал грамматики, независимо от того, разбирается ли ввод.</summary>
    public sealed class LexicalToken
    {
        public int Start { get; }

        public int Length { get; }

        public int End => Start + Length;

        public Terminal Terminal { get; }

        internal LexicalToken(int start, int length, Terminal terminal)
        {
            Start = start;
            Length = length;
            Terminal = terminal;
        }

        public override string ToString() =>
            $"{Terminal.Description} [{Start}, {End})";
    }
}
