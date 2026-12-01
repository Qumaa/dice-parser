using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Parsing.Grammars;

namespace DiceRoll
{
    internal sealed class ParseDebugCommand : Command
    {
        public ParseDebugCommand(ParseDebugCommandStrings strings, DiceExpressionArgument argument) : base("parse-debug", strings.Description)
        {
            Aliases.Add("pd");
            Add(argument);

            SetAction(result => CommandHandler(result, argument, strings));
        }

        private static void CommandHandler(System.CommandLine.ParseResult commandLine, DiceExpressionArgument argument,
            ParseDebugCommandStrings strings)
        {
            TextWriter output = commandLine.InvocationConfiguration.Output;
            IEnumerable<string> tokens = commandLine.GetValue(argument);
            string input = string.Join(" ", tokens);

            Parsing.Grammars.ParseResult result = DiceLanguage.Default.Grammar.Parse(input, DiceLanguage.Start);
            SyntaxTreePlotter plotter = new(output, strings);

            output.WriteLine($"{strings.InputHeader}: '{input}'");

            switch (result)
            {
                case DefiniteResult definite:
                    plotter.Plot(definite.Tree);
                    break;

                case AmbiguousResult ambiguous:
                    output.WriteLine($"{strings.AmbiguousHeader}: {ambiguous.Trees.Count}");

                    for (int i = 0; i < ambiguous.Trees.Count; i++)
                    {
                        output.WriteLine($"{strings.ReadingHeader} {i + 1}:");
                        plotter.Plot(ambiguous.Trees[i]);
                    }

                    break;

                case ErrorResult error:
                    output.WriteLine(error.Error.Message);
                    break;
            }
        }
    }
}
