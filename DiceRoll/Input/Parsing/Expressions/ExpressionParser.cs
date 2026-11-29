using System;
using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>Язык с зафиксированным стартовым правилом: то, чем разбираются выражения из командной строки.</summary>
    public sealed class ExpressionParser
    {
        public static readonly ExpressionParser Default = new(DiceLanguage.Default, DiceLanguage.Start);

        private readonly string _start;

        public ExpressionLanguage Language { get; }

        public ExpressionParser(ExpressionLanguage language, string start)
        {
            ArgumentNullException.ThrowIfNull(language);
            ArgumentException.ThrowIfNullOrEmpty(start);

            Language = language;
            _start = start;
        }

        public ExpressionResult Parse(string input, GrammarContext context = null) =>
            Language.Parse(input, _start, context);

        /// <summary>Сегменты (например, аргументы командной строки) склеиваются через пробел.</summary>
        public ExpressionResult Parse(IEnumerable<string> segments, GrammarContext context = null) =>
            Parse(string.Join(" ", segments), context);
    }
}
