using System;
using System.Collections.Generic;
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Linq;
using System.Text;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>Чем токен строки приходится команде.</summary>
    internal abstract class TokenRole
    {
        public static readonly TokenRole Command = new StyledRole(Style.Command);
        public static readonly TokenRole Option = new StyledRole(Style.Option);
        public static readonly TokenRole OptionValue = new StyledRole(Style.Option);
        public static readonly TokenRole Expression = new StyledRole(Style.Plain);
        public static readonly TokenRole Other = new StyledRole(Style.Plain);

        public abstract Style Style { get; }

        private sealed class StyledRole : TokenRole
        {
            public override Style Style { get; }

            public StyledRole(Style style) =>
                Style = style;
        }
    }

    /// <summary>Токен System.CommandLine и его место во введённой строке.</summary>
    internal sealed class LocatedToken
    {
        public string Value { get; }

        public int Start { get; }

        public int End => Start + Value.Length;

        public TokenRole Role { get; }

        public LocatedToken(string value, int start, TokenRole role)
        {
            Value = value;
            Start = start;
            Role = role;
        }

        /// <summary>Курсор внутри токена или сразу после него.</summary>
        public bool Touches(int cursor) =>
            Start <= cursor && cursor <= End;
    }

    /// <summary>Где стоит курсор: в токене (на нём или сразу после него) или в промежутке между токенами.</summary>
    internal abstract class CursorPlace
    {
        /// <summary>Токены левее курсора, включая тот, в котором он стоит.</summary>
        public IReadOnlyList<LocatedToken> Before { get; }

        /// <summary>Где начинается слово у курсора; в промежутке — сам курсор.</summary>
        public abstract int WordStart { get; }

        /// <summary>Набранная часть слова у курсора; в промежутке — пусто.</summary>
        public abstract string Typed { get; }

        /// <summary>Курсор на имени команды или там, где оно должно начаться.</summary>
        public abstract bool IsCommandWord { get; }

        private protected CursorPlace(IReadOnlyList<LocatedToken> before) =>
            Before = before;

        public static CursorPlace Of(IReadOnlyList<LocatedToken> tokens, int cursor)
        {
            LocatedToken[] touching = tokens.Where(x => x.Touches(cursor)).ToArray();

            if (touching.Length is 0)
                return new GapPlace(tokens.Where(x => x.End < cursor).ToArray(), cursor);

            LocatedToken current = touching[^1];
            return new TokenPlace(tokens.Where(x => x.End < cursor || x == current).ToArray(), current, cursor);
        }

        /// <summary>Курсор в токене этой роли.</summary>
        public abstract bool IsIn(TokenRole role);

        /// <summary>Курсор в промежутке левее всех <paramref name="tokens"/>.</summary>
        public abstract bool IsGapBefore(IEnumerable<LocatedToken> tokens);

        /// <summary>Курсор на месте значения опции: в нём самом или в промежутке после опции, которой оно нужно.</summary>
        public abstract bool IsOptionValue(Func<LocatedToken, bool> awaitsValue);

        private sealed class TokenPlace : CursorPlace
        {
            private readonly LocatedToken _token;
            private readonly int _cursor;

            public TokenPlace(IReadOnlyList<LocatedToken> before, LocatedToken token, int cursor) : base(before)
            {
                _token = token;
                _cursor = cursor;
            }

            public override int WordStart => _token.Start;

            public override string Typed => _token.Value.Substring(0, _cursor - _token.Start);

            public override bool IsCommandWord => Before.Count == 1;

            public override bool IsIn(TokenRole role) =>
                _token.Role == role;

            public override bool IsGapBefore(IEnumerable<LocatedToken> tokens) =>
                false;

            public override bool IsOptionValue(Func<LocatedToken, bool> awaitsValue) =>
                _token.Role == TokenRole.OptionValue;
        }

        private sealed class GapPlace : CursorPlace
        {
            private readonly int _cursor;

            public GapPlace(IReadOnlyList<LocatedToken> before, int cursor) : base(before) =>
                _cursor = cursor;

            public override int WordStart => _cursor;

            public override string Typed => string.Empty;

            public override bool IsCommandWord => Before.Count is 0;

            public override bool IsIn(TokenRole role) =>
                false;

            public override bool IsGapBefore(IEnumerable<LocatedToken> tokens) =>
                !tokens.Any(x => x.Start < _cursor);

            public override bool IsOptionValue(Func<LocatedToken, bool> awaitsValue) =>
                Before.Count > 0 && awaitsValue(Before[^1]);
        }
    }

    /// <summary>
    /// Токены строки с их позициями. System.CommandLine позиций не даёт, поэтому токены находятся во вводе по порядку;
    /// значения опции идут сразу за ней, а остальные аргументы после команды — части выражения.
    /// </summary>
    internal static class CommandLineTokens
    {
        /// <param name="argumentRole">Чем приходятся команде её аргументы: выражением или ничем.</param>
        public static IReadOnlyList<LocatedToken> Locate(string line, ParseResult parsed, TokenRole argumentRole)
        {
            List<LocatedToken> located = new();
            Queue<OptionResult> options = new(parsed.CommandResult.Children
                .OfType<OptionResult>()
                .Where(x => x.IdentifierToken is not null));

            int from = 0;
            int pendingValues = 0;

            foreach (Token token in parsed.Tokens)
            {
                int start = line.IndexOf(token.Value, from, StringComparison.Ordinal);

                if (start < 0)
                    continue;

                from = start + token.Value.Length;

                TokenRole role;

                switch (token.Type)
                {
                    case TokenType.Command:
                        role = TokenRole.Command;
                        break;

                    case TokenType.Option:
                        role = TokenRole.Option;
                        pendingValues = ValueCount(options, token);
                        break;

                    case TokenType.Argument when pendingValues > 0:
                        role = TokenRole.OptionValue;
                        pendingValues--;
                        break;

                    case TokenType.Argument:
                        role = argumentRole;
                        break;

                    default:
                        role = TokenRole.Other;
                        break;
                }

                located.Add(new LocatedToken(token.Value, start, role));
            }

            return located;
        }

        private static int ValueCount(Queue<OptionResult> options, Token identifier)
        {
            if (options.Count is 0 || options.Peek().IdentifierToken.Value != identifier.Value)
                return 0;

            return options.Dequeue().Tokens.Count;
        }
    }

    /// <summary>
    /// Текст выражения — его токены через пробел, как его получит команда, — и где каждый его символ стоит
    /// во введённой строке.
    /// </summary>
    internal sealed class ExpressionText
    {
        private readonly int[] _linePositions;

        public string Text { get; }

        private ExpressionText(string text, int[] linePositions)
        {
            Text = text;
            _linePositions = linePositions;
        }

        /// <summary>Всё выражение. Конец текста приходится на конец последнего токена.</summary>
        public static ExpressionText Of(IReadOnlyList<LocatedToken> tokens, int emptyAt) =>
            Build(tokens, int.MaxValue, emptyAt);

        /// <summary>
        /// Выражение до курсора: токены левее него (последний — по курсор). Если курсор в промежутке после токена,
        /// текст кончается пробелом. Конец текста приходится на курсор.
        /// </summary>
        public static ExpressionText Before(IReadOnlyList<LocatedToken> tokens, int cursor)
        {
            ExpressionText text = Build(tokens.Where(x => x.Start < cursor).ToArray(), cursor, cursor);

            if (text.Text.Length > 0 && tokens.Where(x => x.Start < cursor).Last().End < cursor)
                return new ExpressionText(text.Text + " ", text._linePositions.Append(cursor).ToArray());

            return text;
        }

        /// <summary>Позиция во введённой строке для позиции в тексте выражения.</summary>
        public int ToLine(int position) =>
            _linePositions[Math.Clamp(position, 0, Text.Length)];

        private static ExpressionText Build(IReadOnlyList<LocatedToken> tokens, int cursor, int emptyAt)
        {
            StringBuilder text = new();
            List<int> positions = new();

            for (int i = 0; i < tokens.Count; i++)
            {
                LocatedToken token = tokens[i];

                // the separator stands for the gap after the previous token
                if (i > 0)
                {
                    text.Append(' ');
                    positions.Add(tokens[i - 1].End);
                }

                int end = Math.Min(token.End, cursor);

                for (int position = token.Start; position < end; position++)
                {
                    text.Append(token.Value[position - token.Start]);
                    positions.Add(position);
                }
            }

            positions.Add(tokens.Count > 0 ? Math.Min(tokens[^1].End, cursor) : emptyAt);
            return new ExpressionText(text.ToString(), positions.ToArray());
        }
    }
}
