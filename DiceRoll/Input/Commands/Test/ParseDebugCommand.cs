using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Invocation;
using DiceRoll.Input.Parsing.Expressions;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll
{
    internal sealed class ParseDebugCommand : Command
    {
        public ParseDebugCommand(ParseDebugCommandStrings strings, DiceExpressionArgument argument) : base("parse-debug", strings.Description)
        {
            AddAlias("pd");
            AddArgument(argument);

            this.SetHandler(context => CommandHandler(context, argument, strings));
        }

        private static void CommandHandler(InvocationContext context, DiceExpressionArgument argument,
            ParseDebugCommandStrings strings)
        {
            IEnumerable<string> tokens = context.ParseResult.GetValueForArgument(argument);
            string input = string.Join(" ", tokens);

            ParseResult result = DiceLanguage.Default.Grammar.Parse(input, DiceLanguage.Start);
            SyntaxTreePlotter plotter = new(context.Console, strings);

            context.Console.WriteLine($"{strings.InputHeader}: '{input}'");

            switch (result)
            {
                case DefiniteResult definite:
                    plotter.Plot(definite.Tree);
                    break;

                case AmbiguousResult ambiguous:
                    context.Console.WriteLine($"{strings.AmbiguousHeader}: {ambiguous.Trees.Count}");

                    for (int i = 0; i < ambiguous.Trees.Count; i++)
                    {
                        context.Console.WriteLine($"{strings.ReadingHeader} {i + 1}:");
                        plotter.Plot(ambiguous.Trees[i]);
                    }

                    break;

                case ErrorResult error:
                    context.Console.WriteLine(error.Error.Message);
                    break;
            }
        }
    }
}
