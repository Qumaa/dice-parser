using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Help;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Rendering;
using ExpectedToken = DiceRoll.Parsing.Grammars.ExpectedToken;
using LexicalToken = DiceRoll.Parsing.Grammars.LexicalToken;
using RuleNode = DiceRoll.Parsing.Grammars.RuleNode;
using SyntaxNode = DiceRoll.Parsing.Grammars.SyntaxNode;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Разбор набираемой строки целиком: команда и опции — System.CommandLine, выражение — грамматикой. Ошибка
    /// подсвечивается от своего начала до конца строки, объясняется сразу и запрещает запуск; недописанная строка
    /// не подсвечивается и объясняется только по Enter. Дополнения по Tab — для места под курсором: команды, опции,
    /// продолжения выражения.
    /// </summary>
    internal sealed class CommandLineAnalyzer : InputAnalyzer
    {
        private readonly RootCommand _root;
        private readonly ExpressionParser _parser;
        private readonly ExpressionErrors _errors;
        private readonly GrammarVocabulary _vocabulary;

        public CommandLineAnalyzer(RootCommand root, ExpressionStrings strings)
        {
            _root = root;
            _parser = ExpressionParser.Default;
            _vocabulary = new GrammarVocabulary(_parser.Language, strings);
            _errors = new ExpressionErrors(_parser, _vocabulary);
        }

        public override InputAnalysis Analyze(string line, int cursor)
        {
            // nothing typed: nothing to explain either
            if (string.IsNullOrWhiteSpace(line))
            {
                CursorHints commands = Collect(cursor, _root, Array.Empty<LocatedToken>());
                return new UnfinishedInput(new[] { Span.Plain(line) }, EmptyBlock.Instance, commands.Completions);
            }

            ParseResult parsed = _root.Parse(line);
            Command command = parsed.CommandResult.Command;
            bool takesExpression = command.Arguments.OfType<DiceExpressionArgument>().Any();

            IReadOnlyList<LocatedToken> tokens = CommandLineTokens.Locate(
                line, parsed, takesExpression ? TokenRole.Expression : TokenRole.Other);
            LocatedToken[] expressionTokens = tokens.Where(x => x.Role == TokenRole.Expression).ToArray();

            // empty for a command without an expression
            ExpressionText expression = ExpressionText.Of(expressionTokens, cursor);
            ExpressionResult result = _parser.Parse(expression.Text);

            Style[] styles = Styles(line, tokens, expression, result);
            CursorHints hints = Collect(cursor, command, tokens);

            // "highes" on the way to "highest": its parts ("h", "s") are words of their own, but it isn't done yet;
            // ">" on the way to ">=" is done already
            if (TabCompletion.TryContinueWord(line, cursor, hints.Completions, out WordContinuation word) &&
                !IsWholeWord(expression, word.From, word.To))
                for (int i = word.From; i < word.To; i++)
                    styles[i] = Style.Plain;

            // help runs whatever the rest of the line is
            if (parsed.Action is HelpAction)
                return new RunnableInput(Spans(line, styles), hints.Completions);

            if (parsed.Errors.Count > 0)
            {
                int errorStart = CommandLineErrorStart(line, parsed, tokens);
                Block errors = new StackBlock(parsed.Errors.Select(x => TextBlock.Of(x.Message, Style.Error)).ToArray());

                // "ro" on the way to "roll", "-x" before its value: not finished rather than wrong
                if (hints.IsBeingTyped(errorStart, cursor) ||
                    tokens.Count > 0 && errorStart == tokens[^1].Start && cursor >= tokens[^1].End &&
                    AwaitsValue(command, tokens[^1]))
                    return new UnfinishedInput(Spans(line, styles), new StackBlock(errors, hints.Block),
                        hints.Completions);

                Paint(styles, errorStart, Style.Error);
                return new WrongInput(Spans(line, styles), errors);
            }

            if (!takesExpression)
                return new RunnableInput(Spans(line, styles), hints.Completions);

            switch (result)
            {
                // todo: let the user pick one of the readings; for now it runs and reports the ambiguity
                case AmbiguousExpression ambiguous:
                    return new RunnableInput(Spans(line, styles), _errors.Describe(ambiguous), hints.Completions);

                case ExpressionError error when _errors.IsIncomplete(error):
                    return new UnfinishedInput(Spans(line, styles), _errors.Describe(error), hints.Completions);

                case ExpressionError error:
                    _errors.TryGetStart(error, out int start);
                    int lineStart = expression.ToLine(start);

                    // "su" on the way to "sum"
                    if (hints.IsBeingTyped(lineStart, cursor))
                        return new UnfinishedInput(Spans(line, styles), _errors.Describe(error), hints.Completions);

                    Paint(styles, lineStart, Style.Error);
                    return new WrongInput(Spans(line, styles), _errors.Describe(error));

                default:
                    return new RunnableInput(Spans(line, styles), hints.Completions);
            }
        }

        /// <summary>Участок строки [<paramref name="from"/>, <paramref name="to"/>) — одно законченное слово языка.</summary>
        private bool IsWholeWord(ExpressionText expression, int from, int to) =>
            _parser.Language.Grammar.Scan(expression.Text).Any(x =>
                x.Terminal.IsLiteral && x.End > x.Start &&
                expression.ToLine(x.Start) == from && expression.ToLine(x.End - 1) + 1 == to);

        /// <summary>Подсказки и дополнения для места под курсором.</summary>
        private CursorHints Collect(int cursor, Command command, IReadOnlyList<LocatedToken> tokens)
        {
            CursorHints hints = new();
            CursorPlace place = CursorPlace.Of(tokens, cursor);

            // the command word itself
            if (place.IsCommandWord)
            {
                foreach (Command subcommand in _root.Subcommands)
                {
                    IReadOnlyList<string> names = Matching(NamesOf(subcommand), place.Typed);

                    if (names.Count is 0)
                        continue;

                    hints.Add(new ColumnsRow(new Span(string.Join(", ", names), Style.Command),
                        new Span(subcommand.Description ?? string.Empty, Style.Muted)));
                    hints.Complete(place.WordStart, names);
                }

                return hints;
            }

            // a value of an option: nothing to suggest
            if (place.IsOptionValue(x => AwaitsValue(command, x)))
                return hints;

            LocatedToken[] expression = tokens.Where(x => x.Role == TokenRole.Expression).ToArray();

            if (command.Arguments.OfType<DiceExpressionArgument>().Any() && !place.IsIn(TokenRole.Option))
            {
                ExpressionText typed = ExpressionText.Before(expression, cursor);
                IReadOnlyList<ExpectedToken> expected = _parser.Language.Grammar.Expect(
                    typed.Text, typed.Text.Length, DiceLanguage.Start);

                foreach (ColumnsRow row in _vocabulary.Suggestions(expected))
                    hints.Add(row);

                foreach (ExpectedToken token in expected)
                    hints.Complete(typed.ToLine(token.From), token.Completions);
            }

            // options: when a word starts like one, or before the expression begins
            if (place.Typed.StartsWith("-") || place.IsGapBefore(expression))
            {
                foreach (Option option in command.Options)
                {
                    IReadOnlyList<string> names = Matching(new[] { option.Name }.Concat(option.Aliases), place.Typed);

                    if (names.Count is 0)
                        continue;

                    hints.Add(new ColumnsRow(new Span(string.Join(", ", names), Style.Option),
                        new Span(option.Description ?? string.Empty, Style.Muted)));
                    hints.Complete(place.WordStart, names);
                }
            }

            return hints;
        }

        /// <summary>Курсор после опции, которой ещё нужно значение (как «-x 3»).</summary>
        private static bool AwaitsValue(Command command, LocatedToken previous) =>
            previous.Role == TokenRole.Option &&
            command.Options.Any(x => (x.Name == previous.Value || x.Aliases.Contains(previous.Value)) &&
                                     x.Arity.MinimumNumberOfValues > 0);

        private static IEnumerable<string> NamesOf(Command command) =>
            new[] { command.Name }.Concat(command.Aliases);

        /// <summary>
        /// Имена, которыми можно продолжить набранное; если набранное уже само одно из имён — никакие
        /// (как и у ключевых слов выражения: «r» — уже roll).
        /// </summary>
        private static IReadOnlyList<string> Matching(IEnumerable<string> names, string typed)
        {
            string[] all = names.ToArray();

            if (all.Contains(typed))
                return Array.Empty<string>();

            return all.Where(x => x.StartsWith(typed, StringComparison.Ordinal)).ToArray();
        }

        /// <summary>Откуда красить ошибку командной строки: с первого лишнего токена или опции с ошибкой, иначе с конца.</summary>
        private static int CommandLineErrorStart(string line, ParseResult parsed, IReadOnlyList<LocatedToken> tokens)
        {
            HashSet<string> wrong = new(parsed.UnmatchedTokens);

            foreach (System.CommandLine.Parsing.ParseError error in parsed.Errors)
                if (error.SymbolResult is System.CommandLine.Parsing.OptionResult { IdentifierToken: { } identifier })
                    wrong.Add(identifier.Value);

            foreach (LocatedToken token in tokens)
                if (token.Role != TokenRole.Command && wrong.Contains(token.Value))
                    return token.Start;

            return line.TrimEnd().Length;
        }

        /// <summary>
        /// Команда и опции — по роли, выражение — по токенам, а операнды («2d6», «-3», «true») — целиком,
        /// не разбирая их на части.
        /// </summary>
        private Style[] Styles(string line, IReadOnlyList<LocatedToken> tokens, ExpressionText expression,
            ExpressionResult result)
        {
            Style[] styles = Enumerable.Repeat(Style.Plain, line.Length).ToArray();

            foreach (LocatedToken token in tokens)
                for (int i = token.Start; i < token.End; i++)
                    styles[i] = token.Role.Style;

            foreach (LexicalToken token in _parser.Language.Grammar.Scan(expression.Text))
                Paint(styles, expression, token.Start, token.End, token.Terminal.IsLiteral ? Style.Keyword : Style.Value);

            foreach (OperandSpan operand in Operands(expression.Text, result))
                Paint(styles, expression, operand.Start, operand.End, Style.Value);

            return styles;
        }

        /// <summary>
        /// Где во вводе выражения операнды: по дереву, если выражение построено, а иначе — всё, что распознано
        /// операндами до места, где ввод перестал разбираться.
        /// </summary>
        private IEnumerable<OperandSpan> Operands(string expression, ExpressionResult result)
        {
            IReadOnlyCollection<string> operands = _parser.Language.Operands;

            if (result is BuiltExpression built)
                return OperandsIn(built.Tree.Root.Syntax, operands);

            return _parser.Language.Grammar.Recognize(expression, DiceLanguage.Start, operands)
                .Select(x => new OperandSpan(x.Start, x.End));
        }

        private static IEnumerable<OperandSpan> OperandsIn(SyntaxNode node, IReadOnlyCollection<string> operands)
        {
            if (node is RuleNode rule && operands.Contains(rule.Name))
                return new[] { new OperandSpan(node.Position, node.Position + node.Length) };

            return node.Children.SelectMany(x => OperandsIn(x, operands));
        }

        private static void Paint(Style[] styles, ExpressionText expression, int start, int end, Style style)
        {
            for (int i = start; i < end; i++)
                styles[expression.ToLine(i)] = style;
        }

        /// <summary>Участок выражения, занятый одним операндом.</summary>
        private sealed class OperandSpan
        {
            public int Start { get; }

            public int End { get; }

            public OperandSpan(int start, int end)
            {
                Start = start;
                End = end;
            }
        }

        private static void Paint(Style[] styles, int from, Style style)
        {
            for (int i = Math.Max(0, from); i < styles.Length; i++)
                styles[i] = style;
        }

        private static IReadOnlyList<Span> Spans(string line, Style[] styles)
        {
            List<Span> spans = new();
            int start = 0;

            for (int i = 1; i <= line.Length; i++)
                if (i == line.Length || styles[i] != styles[start])
                {
                    spans.Add(new Span(line.Substring(start, i - start), styles[start]));
                    start = i;
                }

            return spans;
        }

        /// <summary>Строки подсказки и дополнения, собираемые вместе.</summary>
        private sealed class CursorHints
        {
            private readonly List<ColumnsRow> _rows = new();
            private readonly List<Completion> _completions = new();

            public Block Block => new ColumnsBlock(_rows.ToArray());

            public IReadOnlyList<Completion> Completions => _completions;

            public void Add(ColumnsRow row)
            {
                if (!_rows.Any(x => x.Left.Text == row.Left.Text && x.Right.Text == row.Right.Text))
                    _rows.Add(row);
            }

            /// <summary>
            /// Ошибка внутри слова, которое набирается у курсора и ещё может стать верным: «su» до «sum».
            /// </summary>
            public bool IsBeingTyped(int errorStart, int cursor) =>
                _completions.Any(x => x.From < cursor && x.From <= errorStart);

            public void Complete(int from, IEnumerable<string> texts)
            {
                foreach (string text in texts)
                    _completions.Add(new Completion(from, text));
            }
        }
    }
}
