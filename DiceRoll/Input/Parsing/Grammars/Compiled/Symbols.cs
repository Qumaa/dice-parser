using System.Collections.Generic;

namespace DiceRoll.Input.Parsing.Grammars
{
    internal abstract class Symbol
    {
        public readonly int Index;

        protected Symbol(int index) =>
            Index = index;
    }

    internal sealed class TerminalSymbol : Symbol
    {
        public readonly Terminal Matcher;

        public TerminalSymbol(int index, Terminal matcher) : base(index) =>
            Matcher = matcher;

        public override string ToString() =>
            Matcher.Description;
    }

    internal abstract class NonTerminal : Symbol
    {
        public readonly string Name;
        public readonly List<Production> Productions = new();

        protected NonTerminal(int index, string name) : base(index) =>
            Name = name;

        /// <summary>Имя правила, внутри которого объявлен вспомогательный символ (или собственное имя).</summary>
        public string DeclaredIn => Name.Split('#')[0];

        public override string ToString() =>
            Name;
    }

    /// <summary>Правило, объявленное через <see cref="GrammarBuilder.Rule"/>: попадает в дерево, к нему применяются отношения.</summary>
    internal sealed class RuleSymbol : NonTerminal
    {
        public RuleSymbol(int index, string name) : base(index, name) { }
    }

    /// <summary>
    /// Прозрачный символ: в дереве вместо него оказывается то, что он распознал.
    /// Сам по себе — анонимный выбор (вложенный Any, Ref с несколькими именами).
    /// </summary>
    internal class TransparentSymbol : NonTerminal
    {
        public TransparentSymbol(int index, string name) : base(index, name) { }
    }

    /// <summary>Группа, объявленная через <see cref="GrammarBuilder.Group"/>.</summary>
    internal sealed class GroupSymbol : TransparentSymbol
    {
        public GroupSymbol(int index, string name) : base(index, name) { }
    }

    /// <summary>Вспомогательный символ <see cref="Pattern.Optional"/>.</summary>
    internal sealed class OptionalSymbol : NonTerminal
    {
        public readonly string DefaultValue;

        /// <summary>Символ с тем же содержимым, которым разбирается <see cref="DefaultValue"/>.</summary>
        public readonly TransparentSymbol DefaultSource;

        public SyntaxNode DefaultTree { get; set; }

        public OptionalSymbol(int index, string name, string defaultValue, TransparentSymbol defaultSource) :
            base(index, name)
        {
            DefaultValue = defaultValue;
            DefaultSource = defaultSource;
        }
    }

    /// <summary>Вспомогательный символ <see cref="Pattern.Loop"/> и <see cref="Pattern.SeparatedBy"/>.</summary>
    internal sealed class ListSymbol : NonTerminal
    {
        /// <summary>Сколько символов продукции занимает один элемент.</summary>
        public readonly int ItemLength;

        /// <summary>Сколько символов продукции занимает разделитель (0 для Loop).</summary>
        public readonly int SeparatorLength;

        public ListSymbol(int index, string name, int itemLength, int separatorLength) : base(index, name)
        {
            ItemLength = itemLength;
            SeparatorLength = separatorLength;
        }
    }
}
