using System;
using System.Collections.Generic;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Rendering;

namespace DiceRoll
{
    internal sealed class ParseDebugRequest
    {
        public IReadOnlyList<string> Expression { get; }

        public ParseDebugRequest(IReadOnlyList<string> expression) =>
            Expression = expression;
    }

    /// <summary>Разбирает выражение грамматикой и показывает деревья разбора как есть.</summary>
    internal sealed class ParseDebugHandler
    {
        private readonly ParseDebugCommandStrings _strings;
        private readonly SyntaxTreePlotter _plotter;

        public ParseDebugHandler(ParseDebugCommandStrings strings)
        {
            _strings = strings;
            _plotter = new SyntaxTreePlotter(strings);
        }

        public Block Handle(ParseDebugRequest request)
        {
            string input = string.Join(" ", request.Expression);

            return new StackBlock(
                TextBlock.Of($"{_strings.InputHeader}: '{input}'", Style.Header),
                Describe(DiceLanguage.Default.Grammar.Parse(input, DiceLanguage.Start)));
        }

        private Block Describe(ParseResult result)
        {
            switch (result)
            {
                case DefiniteResult definite:
                    return _plotter.Plot(definite.Tree);

                case AmbiguousResult ambiguous:
                    List<Block> blocks = new()
                    {
                        TextBlock.Plain($"{_strings.AmbiguousHeader}: {ambiguous.Trees.Count}")
                    };

                    for (int i = 0; i < ambiguous.Trees.Count; i++)
                    {
                        blocks.Add(TextBlock.Of($"{_strings.ReadingHeader} {i + 1}:", Style.Header));
                        blocks.Add(_plotter.Plot(ambiguous.Trees[i]));
                    }

                    return new StackBlock(blocks);

                case ErrorResult error:
                    return new PreformattedBlock(error.Error.Message, Style.Error);

                default:
                    throw new InvalidOperationException($"Unknown parse result: {result.GetType().Name}.");
            }
        }
    }
}
