using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceRoll.Parsing.Grammars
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

        /// <summary>
        /// Написания терминала, которыми можно продолжить уже набранное <paramref name="typed"/> (пустое — все).
        /// Если <paramref name="typed"/> уже само является написанием, продолжать нечего: «s» — уже сумма,
        /// и «summation» к ней не предлагается. Терминалы без перечислимых написаний (числа) их не дают.
        /// </summary>
        public virtual IReadOnlyList<string> Completions(string typed, GrammarContext context) =>
            Array.Empty<string>();

        /// <summary>
        /// Может ли терминал без перечислимых написаний стоять вплотную к <paramref name="before"/> через
        /// <paramref name="join"/>. Без сведений о первом символе — может.
        /// </summary>
        internal virtual bool MayTouch(Join join, char before) =>
            true;

        public override string ToString() =>
            Description;

        private protected static IReadOnlyList<string> CompletionsAmong(IEnumerable<string> spellings, string typed,
            StringComparison comparison)
        {
            string[] all = spellings.ToArray();

            if (all.Any(x => string.Equals(x, typed, comparison)))
                return Array.Empty<string>();

            return all.Where(x => x.Length > typed.Length && x.StartsWith(typed, comparison)).ToArray();
        }
    }

    internal sealed class LiteralTerminal : Terminal
    {
        private readonly string[] _values;
        private readonly string[] _declared;
        private readonly StringComparison _comparison;

        public override string Description { get; }

        public override bool IsLiteral => true;

        public LiteralTerminal(string[] values, StringComparison comparison)
        {
            ArgumentNullException.ThrowIfNull(values);

            if (values.Length == 0 || values.Any(string.IsNullOrEmpty))
                throw new ArgumentException("Literal values must be non-empty strings.", nameof(values));

            _declared = values.Distinct().ToArray();
            // longest first, so that "highest" wins over "h" and "==" over "="
            _values = _declared.OrderByDescending(x => x.Length).ToArray();
            _comparison = comparison;

            Description = string.Join(" | ", values.Select(x => $"'{x}'"));
        }

        public override IReadOnlyList<string> Completions(string typed, GrammarContext context) =>
            CompletionsAmong(_declared, typed, _comparison);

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

        // always starts with a digit
        internal override bool MayTouch(Join join, char before) =>
            join.CanTouch(before, '0');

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

        public override IReadOnlyList<string> Completions(string typed, GrammarContext context) =>
            context is null
                ? Array.Empty<string>()
                : CompletionsAmong(
                    (context.GetCandidates(_category) ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrEmpty(x)),
                    typed,
                    _comparison);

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
