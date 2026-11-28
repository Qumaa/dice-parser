using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Лист грамматики: распознаёт фрагмент текста ровно с начала переданной подстроки.
    /// </summary>
    public abstract class Terminal
    {
        /// <summary>Как терминал называется в сообщениях об ошибках.</summary>
        public abstract string Description { get; }

        /// <summary>
        /// Литералы (операторы, ключевые слова, скобки) не несут данных и опускаются в компактном
        /// представлении дерева.
        /// </summary>
        public virtual bool IsLiteral => false;

        /// <summary>
        /// Возвращает длину совпадения от начала <paramref name="remaining"/> или -1, если совпадения нет.
        /// Совпадения нулевой длины не допускаются.
        /// </summary>
        public abstract int Match(in Substring remaining, GrammarContext context);

        public override string ToString() =>
            Description;
    }

    internal sealed class LiteralTerminal : Terminal
    {
        private readonly string[] _values;
        private readonly StringComparison _comparison;

        public override string Description { get; }

        public override bool IsLiteral => true;

        public LiteralTerminal(string[] values, StringComparison comparison)
        {
            ArgumentNullException.ThrowIfNull(values);

            if (values.Length == 0 || values.Any(string.IsNullOrEmpty))
                throw new ArgumentException("Literal values must be non-empty strings.", nameof(values));

            // longest first, so that "highest" wins over "h" and "==" over "="
            _values = values.Distinct().OrderByDescending(x => x.Length).ToArray();
            _comparison = comparison;

            Description = string.Join(" | ", values.Select(x => $"'{x}'"));
        }

        public override int Match(in Substring remaining, GrammarContext context)
        {
            ReadOnlySpan<char> span = remaining.AsSpan();

            foreach (string value in _values)
                if (span.StartsWith(value.AsSpan(), _comparison))
                    return value.Length;

            return -1;
        }
    }

    internal sealed class UnsignedIntegerTerminal : Terminal
    {
        public static readonly UnsignedIntegerTerminal Instance = new();

        public override string Description => "unsigned integer";

        private UnsignedIntegerTerminal() { }

        public override int Match(in Substring remaining, GrammarContext context)
        {
            int length = 0;

            while (length < remaining.Length && char.IsAsciiDigit(remaining[length]))
                length++;

            return length > 0 ? length : -1;
        }
    }

    internal sealed class RegexTerminal : Terminal
    {
        private readonly Regex _regex;

        public override string Description { get; }

        public RegexTerminal(string pattern, string description)
        {
            ArgumentException.ThrowIfNullOrEmpty(pattern);

            _regex = new Regex($"^(?:{pattern})", RegexOptions.CultureInvariant);
            Description = description ?? $"/{pattern}/";
        }

        public override int Match(in Substring remaining, GrammarContext context)
        {
            foreach (ValueMatch match in _regex.EnumerateMatches(remaining.AsSpan()))
                return match.Length > 0 ? match.Length : -1;

            return -1;
        }
    }

    internal sealed class DynamicTerminal : Terminal
    {
        private readonly string _category;
        private readonly StringComparison _comparison;

        public override string Description { get; }

        public DynamicTerminal(string category, string description, StringComparison comparison)
        {
            ArgumentException.ThrowIfNullOrEmpty(category);

            _category = category;
            _comparison = comparison;
            Description = description ?? $"<{category}>";
        }

        public override int Match(in Substring remaining, GrammarContext context)
        {
            if (context is null)
                return -1;

            ReadOnlySpan<char> span = remaining.AsSpan();
            int longest = -1;

            foreach (string candidate in context.GetCandidates(_category) ?? Enumerable.Empty<string>())
                if (!string.IsNullOrEmpty(candidate) && candidate.Length > longest &&
                    span.StartsWith(candidate.AsSpan(), _comparison))
                    longest = candidate.Length;

            return longest;
        }
    }
}
