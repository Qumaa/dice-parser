using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Описание того, как выглядит фрагмент грамматики. Паттерны неизменяемы и ничего не знают
    /// о конкретной грамматике: ссылки на правила разрешаются только в <see cref="GrammarBuilder.Build"/>.
    /// </summary>
    public abstract class Pattern
    {
        public const StringComparison DefaultComparison = StringComparison.OrdinalIgnoreCase;

        private protected Pattern() { }

        /// <summary>Один из литералов. Из подходящих выбирается самый длинный.</summary>
        public static Pattern Literal(params string[] values) =>
            Literal(DefaultComparison, values);

        public static Pattern Literal(StringComparison comparison, params string[] values) =>
            Terminal(new LiteralTerminal(values, comparison));

        public static Pattern UnsignedInteger() =>
            Terminal(UnsignedIntegerTerminal.Instance);

        /// <summary>Регулярное выражение, привязанное к текущей позиции ввода.</summary>
        public static Pattern Regex(string pattern, string description = null) =>
            Terminal(new RegexTerminal(pattern, description));

        /// <summary>
        /// Терминал, допустимые строки которого в момент сопоставления берутся из
        /// <see cref="GrammarContext.GetCandidates"/> для категории <paramref name="category"/>.
        /// Без контекста не совпадает ни с чем. Из подходящих строк выбирается самая длинная.
        /// </summary>
        public static Pattern Dynamic(
            string category,
            string description = null,
            StringComparison comparison = DefaultComparison
            ) =>
            Terminal(new DynamicTerminal(category, description, comparison));

        public static Pattern Terminal(Terminal terminal)
        {
            ArgumentNullException.ThrowIfNull(terminal);
            return new TerminalPattern(terminal);
        }

        public static Pattern Reference(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            return new ReferencePattern(name);
        }

        /// <summary>Анонимная группа: любое из перечисленных правил.</summary>
        public static Pattern Reference(params string[] names)
        {
            ArgumentNullException.ThrowIfNull(names);

            if (names.Length == 0)
                throw new ArgumentException("At least one name is required.", nameof(names));

            return names.Length == 1 ? Reference(names[0]) : Any(names.Select(Reference).ToArray());
        }

        public static Pattern Sequence(params Pattern[] items) =>
            new SequencePattern(Validate(items, nameof(items)));

        /// <summary>Любая из альтернатив.</summary>
        public static Pattern Any(params Pattern[] alternatives)
        {
            Validate(alternatives, nameof(alternatives));

            if (alternatives.Length == 0)
                throw new ArgumentException("At least one alternative is required.", nameof(alternatives));

            return alternatives.Length == 1 ? alternatives[0] : new ChoicePattern(alternatives);
        }

        /// <summary>
        /// Необязательный элемент. Если он не встретился и задано <paramref name="defaultValue"/>,
        /// в дерево подставляется результат разбора этого значения тем же паттерном (узел помечается как синтетический).
        /// Иначе на его месте будет узел <see cref="MissingNode"/>.
        /// </summary>
        public static Pattern Optional(Pattern inner, string defaultValue = null)
        {
            ArgumentNullException.ThrowIfNull(inner);
            return new OptionalPattern(inner, string.IsNullOrEmpty(defaultValue) ? null : defaultValue);
        }

        /// <summary>Повтор элемента не менее <paramref name="min"/> раз. Результат — узел-список.</summary>
        public static Pattern Loop(Pattern item, int min = 0)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentOutOfRangeException.ThrowIfNegative(min);
            return new LoopPattern(item, null, min);
        }

        /// <summary>
        /// Элементы через разделитель, не менее <paramref name="min"/> штук. Результат — узел-список
        /// только из элементов, разделители в него не попадают.
        /// </summary>
        public static Pattern SeparatedBy(Pattern item, Pattern separator, int min = 1)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(separator);
            ArgumentOutOfRangeException.ThrowIfNegative(min);
            return new LoopPattern(item, separator, min);
        }

        /// <summary>
        /// Маркер внутри <see cref="Sequence"/>: соседние элементы идут вплотную, пробелы между ними запрещены («2d6»).
        /// По умолчанию между элементами разрешён любой whitespace, но два «словесных» символа не могут соприкасаться.
        /// </summary>
        public static Pattern ForceGlue() =>
            JoinPattern.Glued;

        /// <summary>
        /// Маркер внутри <see cref="Sequence"/>: между соседними элементами может быть пробел, а может и не быть —
        /// даже если оба «словесные».
        /// </summary>
        public static Pattern AllowGlue() =>
            JoinPattern.MaybeGlued;

        /// <summary>Маркер внутри <see cref="Sequence"/>: между соседними элементами обязателен пробел.</summary>
        public static Pattern ForceSpace() =>
            JoinPattern.Spaced;

        /// <summary>
        /// Этот элемент правила, но без узлов из <paramref name="names"/> (правил или групп) прямо на его месте:
        /// «bool ? X : Y», где X не может быть «bool ? X» без else. В скобках такой узел допустим — скобки
        /// уже другой узел. Позиция берётся из места в паттерне, поэтому её не нужно считать вручную.
        /// Только для элементов самого правила, не внутри Optional, Loop и вложенных Any.
        /// </summary>
        public Pattern Except(params string[] names)
        {
            ArgumentNullException.ThrowIfNull(names);

            if (names.Length == 0 || names.Any(string.IsNullOrEmpty))
                throw new ArgumentException("At least one non-empty name is required.", nameof(names));

            return new ExceptPattern(this, names);
        }

        private static Pattern[] Validate(Pattern[] patterns, string paramName)
        {
            ArgumentNullException.ThrowIfNull(patterns, paramName);

            if (patterns.Any(x => x is null))
                throw new ArgumentException("Patterns must not be null.", paramName);

            return patterns.ToArray();
        }
    }

    internal sealed class TerminalPattern : Pattern
    {
        public readonly Terminal Matcher;

        public TerminalPattern(Terminal terminal) =>
            Matcher = terminal;
    }

    internal sealed class ReferencePattern : Pattern
    {
        public readonly string Name;

        public ReferencePattern(string name) =>
            Name = name;
    }

    internal sealed class SequencePattern : Pattern
    {
        public readonly Pattern[] Items;

        public SequencePattern(Pattern[] items) =>
            Items = items;
    }

    internal sealed class ChoicePattern : Pattern
    {
        public readonly Pattern[] Alternatives;

        public ChoicePattern(Pattern[] alternatives) =>
            Alternatives = alternatives;
    }

    internal sealed class OptionalPattern : Pattern
    {
        public readonly Pattern Inner;
        public readonly string DefaultValue;

        public OptionalPattern(Pattern inner, string defaultValue)
        {
            Inner = inner;
            DefaultValue = defaultValue;
        }
    }

    internal sealed class LoopPattern : Pattern
    {
        public readonly Pattern Item;
        public readonly Pattern Separator;
        public readonly int Min;

        public LoopPattern(Pattern item, Pattern separator, int min)
        {
            Item = item;
            Separator = separator;
            Min = min;
        }
    }

    /// <summary><see cref="Pattern.Except"/>: элемент, на месте которого не могут стоять узлы из <see cref="Names"/>.</summary>
    internal sealed class ExceptPattern : Pattern
    {
        public readonly Pattern Inner;
        public readonly string[] Names;

        public ExceptPattern(Pattern inner, string[] names)
        {
            Inner = inner;
            Names = names.ToArray();
        }
    }

    /// <summary>Маркер стыка между соседними элементами последовательности.</summary>
    internal sealed class JoinPattern : Pattern
    {
        public static readonly JoinPattern Glued = new(Join.ForceGlue, "ForceGlue");
        public static readonly JoinPattern MaybeGlued = new(Join.AllowGlue, "AllowGlue");
        public static readonly JoinPattern Spaced = new(Join.ForceSpace, "ForceSpace");

        public Join Join { get; }

        public string Name { get; }

        private JoinPattern(Join join, string name)
        {
            Join = join;
            Name = name;
        }
    }
}
