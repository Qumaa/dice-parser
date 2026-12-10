using System;
using System.Collections.Generic;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Parsing.Languages;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>Язык выражений: разбор базовым языком, затем построение всего дерева обработчиками.</summary>
    public sealed class ExpressionLanguage
    {
        /// <summary>Базовый язык: грамматика и имена правил.</summary>
        public Language Language { get; }

        public HandlersTable Handlers { get; }

        /// <summary>Имена правил и типов узлов для сообщений об ошибках.</summary>
        public ExpressionNames Names { get; }

        public Grammar Grammar => Language.Grammar;

        /// <summary>Правила, которые читаются как одно значение (числа, логические значения, кости).</summary>
        public IReadOnlyCollection<string> Operands { get; }

        private readonly ExpressionLanguageBuilder _source;

        internal ExpressionLanguage(Language language, HandlersTable handlers, ExpressionNames names,
            IReadOnlyCollection<string> operands, ExpressionLanguageBuilder source)
        {
            Language = language;
            Handlers = handlers;
            Names = names;
            Operands = operands;
            _source = source;
        }

        /// <summary>
        /// Построитель со всеми объявлениями этого языка: правила, обработчики, типы, операторы и имена.
        /// Сам язык не меняется.
        /// </summary>
        public ExpressionLanguageBuilder Extend() =>
            _source.Clone();

        /// <param name="start">Правило или группа, которой должен соответствовать весь ввод.</param>
        public ExpressionResult Parse(string input, string start, GrammarContext context = null) =>
            Language.Parse(input, start, context) switch
            {
                DefiniteResult definite => Handlers.Build(input, definite.Tree, Names),
                ErrorResult error => new ParseFailure(error.Error, Names),
                // todo: let the caller choose one of the readings and build it
                AmbiguousResult ambiguous => new AmbiguousExpression(ambiguous.Input, ambiguous.Trees),
                var other => throw new ArgumentOutOfRangeException(nameof(input), other, null)
            };
    }
}
