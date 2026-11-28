using System;
using System.Collections.Generic;
using System.CommandLine;
using DiceRoll.Input.Parsing;

namespace DiceRoll
{
    internal static class ExpressionParsingHelper
    {
        public static bool Try(IEnumerable<string> expression, IConsole errorOutput, out ExpressionTree output)
        {
            ExpressionResult result;

            try
            {
                result = ExpressionParser.Default.Parse(expression);
            }
            // todo: ambiguous input — let the user pick one of the readings instead
            catch (NotSupportedException e)
            {
                errorOutput.WriteLine(e.Message);
                output = null;
                return false;
            }

            switch (result)
            {
                case BuiltExpression built:
                    output = built.Tree;
                    return true;

                case ExpressionError error:
                    errorOutput.WriteLine(error.Error.Message);
                    break;
            }

            output = null;
            return false;
        }
    }

    internal static class ConsoleExtensions
    {
        public static void Space(this IConsole console) =>
            console.Write(" ");
        
        public static void Space(this IConsole console, int count)
        {
            for (int i = 0; i < count; i++)
                console.Space();
        }
        
        public static void WriteLine(this IConsole console) =>
            console.WriteLine(string.Empty);
    }
}
