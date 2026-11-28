using System;
using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>Ввод → грамматическое дерево (<see cref="Grammar"/>) → итоговое дерево (<see cref="HandlersTable"/>).</summary>
    public sealed class ExpressionParser
    {
        public static readonly ExpressionParser Default = new(DiceGrammar.Default, DiceHandlers.Default, "expr");

        private readonly Grammar _grammar;
        private readonly HandlersTable _handlers;
        private readonly string _start;

        public ExpressionParser(Grammar grammar, HandlersTable handlers, string start)
        {
            ArgumentNullException.ThrowIfNull(grammar);
            ArgumentNullException.ThrowIfNull(handlers);
            ArgumentException.ThrowIfNullOrEmpty(start);

            _grammar = grammar;
            _handlers = handlers;
            _start = start;
        }

        public ExpressionResult Parse(string input, GrammarContext context = null) =>
            _grammar.Parse(input, _start, context) switch
            {
                DefiniteResult definite => _handlers.Build(input, definite.Tree),
                ErrorResult error => new ExpressionError(error.Error),
                // todo: ambiguous input
                AmbiguousResult ambiguous => throw new NotSupportedException(ambiguous.ToString()),
                var other => throw new ArgumentOutOfRangeException(nameof(input), other, null)
            };

        /// <summary>Сегменты (например, аргументы командной строки) склеиваются через пробел.</summary>
        public ExpressionResult Parse(IEnumerable<string> segments, GrammarContext context = null) =>
            Parse(string.Join(" ", segments), context);
    }
}
