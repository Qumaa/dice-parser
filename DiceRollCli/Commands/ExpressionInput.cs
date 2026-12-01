using System;
using System.Collections.Generic;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;

namespace DiceRoll
{
    internal static class ExpressionInput
    {
        /// <summary>Разбирает выражение и строит по нему вывод, а если выражение не получилось — выводит ошибку.</summary>
        public static Block Render(IEnumerable<string> expression, Func<ExpressionTree, Block> render)
        {
            // todo: ambiguous input (AmbiguousExpression) — let the user pick one of the readings
            switch (ExpressionParser.Default.Parse(expression))
            {
                case BuiltExpression built:
                    return render(built.Tree);

                case ExpressionError error:
                    return new PreformattedBlock(error.Message, Style.Error);

                case var other:
                    throw new InvalidOperationException($"Unknown expression result: {other.GetType().Name}.");
            }
        }
    }
}
