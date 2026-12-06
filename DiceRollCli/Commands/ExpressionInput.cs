using System;
using System.Collections.Generic;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Разбирает выражение команды и строит по нему вывод, а если выражение не получилось — выводит ошибку.</summary>
    internal sealed class ExpressionInput
    {
        private readonly ExpressionParser _parser;
        private readonly ExpressionErrors _errors;

        public ExpressionInput(ExpressionParser parser, ExpressionErrors errors)
        {
            _parser = parser;
            _errors = errors;
        }

        public static ExpressionInput Create(ExpressionStrings strings)
        {
            ExpressionParser parser = ExpressionParser.Default;
            return new ExpressionInput(parser, new ExpressionErrors(parser, new GrammarVocabulary(parser.Language, strings)));
        }

        public Block Render(IEnumerable<string> expression, Func<ExpressionTree, Block> render)
        {
            // todo: ambiguous input (AmbiguousExpression) — let the user pick one of the readings
            switch (_parser.Parse(expression))
            {
                case BuiltExpression built:
                    return render(built.Tree);

                case ExpressionError error:
                    return _errors.Render(error);

                case var other:
                    throw new InvalidOperationException($"Unknown expression result: {other.GetType().Name}.");
            }
        }
    }
}
