using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>
    /// Ошибки выражения на языке интерфейса: где начинается неверный участок, недописано ли выражение
    /// и как это объяснить. Ожидаемое на месте ошибки — по строке на вариант, как в подсказках.
    /// </summary>
    internal sealed class ExpressionErrors
    {
        private readonly ExpressionParser _parser;
        private readonly GrammarVocabulary _vocabulary;

        private ExpressionStrings Strings => _vocabulary.Strings;

        public ExpressionErrors(ExpressionParser parser, GrammarVocabulary vocabulary)
        {
            _parser = parser;
            _vocabulary = vocabulary;
        }

        /// <summary>
        /// Выражение просто не дописано: пустое или обрывается там, где должно продолжаться. Такое не подсвечивается
        /// как ошибка, хотя и не выполняется.
        /// </summary>
        public bool IsIncomplete(ExpressionError error) =>
            error is ParseFailure { Error: EmptyInputError } ||
            error is ParseFailure { Error: SyntaxError syntax } && syntax.Position >= syntax.Input.TrimEnd().Length;

        /// <summary>Где во вводе выражения начинается неверный участок; у неоднозначного выражения его нет.</summary>
        public bool TryGetStart(ExpressionError error, out int start)
        {
            switch (error)
            {
                case ParseFailure { Error: RelationError relation }:
                    start = relation.Readings.Count > 0 ? relation.Readings[0].Child.Position : 0;
                    return true;

                case ParseFailure failure:
                    start = failure.Error.Position;
                    return true;

                case BuildFailure failure:
                    start = failure.Error.Position;
                    return true;

                default:
                    start = 0;
                    return false;
            }
        }

        /// <summary>Объяснение без самого ввода: для панели под строкой, где неверный участок уже подсвечен.</summary>
        public Block Describe(ExpressionError error) =>
            error switch
            {
                ParseFailure failure => DescribeParse(failure.Error),
                BuildFailure failure => TextBlock.Of(DescribeBuild(failure.Error), Style.Error),
                AmbiguousExpression ambiguous => TextBlock.Of(Strings.Ambiguous(ambiguous.Readings.Count), Style.Error),
                _ => TextBlock.Of(error.Message, Style.Error)
            };

        /// <summary>Ввод с подсвеченным неверным участком и объяснение: для вывода команды.</summary>
        public Block Render(ExpressionError error)
        {
            string input = InputOf(error);
            List<Span> spans = new() { Span.Plain("  ") };

            if (!IsIncomplete(error) && TryGetStart(error, out int start) && start < input.Length)
            {
                spans.Add(Span.Plain(input.Substring(0, start)));
                spans.Add(new Span(input.Substring(start), Style.Error));
            }
            else
            {
                spans.Add(Span.Plain(input));
            }

            return new StackBlock(new TextBlock(spans), Describe(error));
        }

        private Block DescribeParse(ParseError error)
        {
            switch (error)
            {
                case EmptyInputError:
                    return new StackBlock(
                        TextBlock.Of(Strings.EmptyInput, Style.Error),
                        TextBlock.Of(Strings.Expected, Style.Muted),
                        new ColumnsBlock(_vocabulary.Suggestions(
                            _parser.Language.Grammar.Expect(string.Empty, 0, DiceLanguage.Start))));

                case SyntaxError syntax:
                    bool ended = syntax.Position >= syntax.Input.TrimEnd().Length;
                    List<Block> blocks = new()
                    {
                        TextBlock.Of(
                            ended
                                ? Strings.UnexpectedEnd
                                : Strings.Unexpected(syntax.Input[syntax.Position].ToString()),
                            Style.Error),
                        TextBlock.Of(Strings.Expected, Style.Muted),
                        // only what would fit at the error itself, not the longer spellings of the word before it
                        new ColumnsBlock(_vocabulary.Suggestions(
                            _parser.Language.Grammar.Expect(syntax.Input, syntax.Position, syntax.Start)
                                .Where(x => x.From == syntax.Position)))
                    };

                    // an input that just ends early: what was read is not wrong, only unfinished
                    if (syntax.ReadablePrefixEnd > 0 && !ended)
                        blocks.Add(TextBlock.Of(Strings.ReadsAlone(
                            syntax.Input.Substring(0, syntax.ReadablePrefixEnd).Trim(),
                            _vocabulary.NameOf(syntax.Start),
                            syntax.Input.Substring(syntax.ReadablePrefixEnd).Trim()), Style.Muted));

                    return new StackBlock(blocks);

                case DeadEndError deadEnd:
                    // with a space after it, so that word operators ("and") are among the continuations too
                    string input = deadEnd.Input.TrimEnd() + " ";

                    return new StackBlock(
                        TextBlock.Of(Strings.DeadEnd(
                            deadEnd.Input.Substring(deadEnd.Position).Trim(),
                            _vocabulary.NameOf(deadEnd.Rule)), Style.Error),
                        TextBlock.Of(Strings.ContinuesWith, Style.Muted),
                        new ColumnsBlock(_vocabulary.Suggestions(
                            _parser.Language.Grammar.Expect(input, input.Length, deadEnd.Start)
                                .Where(x => x.From == input.Length))));

                case RelationError { Readings: { Count: > 0 } readings }:
                    return TextBlock.Of(DescribeViolation(readings[0]), Style.Error);

                default:
                    return TextBlock.Of(error.Message, Style.Error);
            }
        }

        private string DescribeViolation(RejectedReading reading)
        {
            string text = reading.Child.Text.ToString();
            string parent = _vocabulary.NameOf(reading.Violation.Parent);
            string child = _vocabulary.NameOf(reading.Violation.Child);

            return reading.Violation switch
            {
                AssociativityViolation => Strings.CantNest(text, parent, child),
                ExclusionViolation => Strings.Excluded(text, parent, child),
                _ => Strings.BindsTighter(text, parent, child)
            };
        }

        private string DescribeBuild(BuildError error) =>
            error switch
            {
                MissingHandlerError missing => Strings.MissingHandler(_vocabulary.NameOf(missing.Rule)),
                ArgumentTypeError type => Strings.ArgumentType(
                    _vocabulary.NameOf(type.Rule),
                    _vocabulary.NameOfType(type.Expected),
                    type.Syntax.Text.ToString(),
                    _vocabulary.NameOfType(type.Actual)),
                HandlerFailureError failure => Strings.HandlerFailed(_vocabulary.NameOf(failure.Rule), failure.Exception.Message),
                UnsupportedArgumentError unsupported => Strings.UnsupportedArgument(
                    _vocabulary.NameOf(unsupported.Rule),
                    unsupported.Syntax.Text.ToString()),
                _ => error.Message
            };

        private static string InputOf(ExpressionError error) =>
            error switch
            {
                ParseFailure failure => failure.Error.Input,
                BuildFailure failure => failure.Error.Input,
                AmbiguousExpression ambiguous => ambiguous.Input,
                _ => throw new InvalidOperationException($"Unknown expression error: {error.GetType().Name}.")
            };
    }
}
