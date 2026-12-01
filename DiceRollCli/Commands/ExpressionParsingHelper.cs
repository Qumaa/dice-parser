using System.Collections.Generic;
using System.IO;
using DiceRoll.Parsing.Expressions;

namespace DiceRoll
{
    internal static class ExpressionParsingHelper
    {
        public static bool Try(IEnumerable<string> expression, TextWriter errorOutput, out ExpressionTree output)
        {
            // todo: ambiguous input (AmbiguousExpression) — let the user pick one of the readings
            switch (ExpressionParser.Default.Parse(expression))
            {
                case BuiltExpression built:
                    output = built.Tree;
                    return true;

                case ExpressionError error:
                    errorOutput.WriteLine(error.Message);
                    break;
            }

            output = null;
            return false;
        }
    }
}
