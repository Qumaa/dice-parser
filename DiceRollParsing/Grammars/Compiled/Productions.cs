using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Одна альтернатива нетерминала. Каждый вид продукции сам знает, какой узел дерева из неё получается.
    /// </summary>
    internal abstract class Production
    {
        public readonly int Id;
        public readonly NonTerminal Owner;
        public readonly Symbol[] Symbols;

        /// <summary>Joins[i] — стык между Symbols[i] и Symbols[i + 1].</summary>
        public readonly Join[] Joins;

        public int Length => Symbols.Length;

        protected Production(int id, NonTerminal owner, Symbol[] symbols, Join[] joins)
        {
            Id = id;
            Owner = owner;
            Symbols = symbols;
            Joins = joins;
        }

        /// <summary>Узел для участка [start, end), распознанного этой продукцией с детьми <paramref name="children"/>.</summary>
        public abstract SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children);

        public override string ToString() =>
            $"{Owner.Name} -> {string.Join(" ", (IEnumerable<Symbol>)Symbols)}";
    }

    internal sealed class RuleProduction : Production
    {
        public RuleProduction(int id, RuleSymbol owner, Symbol[] symbols, Join[] joins) :
            base(id, owner, symbols, joins) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children) =>
            new RuleNode((RuleSymbol)Owner, reader.Slice(start, end), children);
    }

    /// <summary>Прозрачная альтернатива: один ребёнок возвращается как есть, несколько — безымянной группой.</summary>
    internal sealed class UnwrapProduction : Production
    {
        public UnwrapProduction(int id, NonTerminal owner, Symbol[] symbols, Join[] joins) :
            base(id, owner, symbols, joins) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children) =>
            children.Length == 1 ? children[0] : new SequenceNode(reader.Slice(start, end), children);
    }

    /// <summary>Пустая альтернатива необязательного элемента.</summary>
    internal sealed class MissingProduction : Production
    {
        public MissingProduction(int id, OptionalSymbol owner) :
            base(id, owner, new Symbol[0], new Join[0]) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children)
        {
            SyntaxNode defaultTree = reader.GetDefaultTree((OptionalSymbol)Owner);

            return defaultTree is null
                ? new MissingNode(reader.Slice(start, end))
                : defaultTree.AsSyntheticAt(start);
        }
    }

    internal abstract class ListProduction : Production
    {
        protected ListSymbol List => (ListSymbol)Owner;

        protected ListProduction(int id, ListSymbol owner, Symbol[] symbols, Join[] joins) :
            base(id, owner, symbols, joins) { }

        protected SyntaxNode Item(ForestReader reader, SyntaxNode[] children, int offset)
        {
            int length = List.ItemLength;

            if (length == 1)
                return children[offset];

            SyntaxNode[] parts = children.Skip(offset).Take(length).ToArray();
            return new SequenceNode(reader.Slice(parts[0].Position, parts[^1].End), parts);
        }
    }

    /// <summary>Первые min элементов списка (с разделителями между ними).</summary>
    internal sealed class ListBaseProduction : ListProduction
    {
        public ListBaseProduction(int id, ListSymbol owner, Symbol[] symbols, Join[] joins) :
            base(id, owner, symbols, joins) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children)
        {
            List<SyntaxNode> items = new();

            for (int i = 0; i < children.Length; i += List.ItemLength + List.SeparatorLength)
                items.Add(Item(reader, children, i));

            return new ListNode(reader.Slice(start, end), items.ToArray());
        }
    }

    /// <summary>Список, затем [разделитель], затем ещё один элемент.</summary>
    internal sealed class ListStepProduction : ListProduction
    {
        public ListStepProduction(int id, ListSymbol owner, Symbol[] symbols, Join[] joins) :
            base(id, owner, symbols, joins) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children)
        {
            List<SyntaxNode> items = new(children[0].Children);
            items.Add(Item(reader, children, 1 + List.SeparatorLength));

            return new ListNode(reader.Slice(start, end), items.ToArray());
        }
    }

    /// <summary>Обёртка над непустым списком для SeparatedBy с min = 0.</summary>
    internal sealed class ListWrapProduction : ListProduction
    {
        public ListWrapProduction(int id, ListSymbol owner, ListSymbol inner) :
            base(id, owner, new Symbol[] { inner }, new Join[0]) { }

        public override SyntaxNode BuildTree(ForestReader reader, int start, int end, SyntaxNode[] children) =>
            children[0];
    }

    /// <summary>Стык между соседними элементами последовательности.</summary>
    internal abstract class Join
    {
        /// <summary>По умолчанию: пробелы допустимы, но два «словесных» символа не могут соприкасаться.</summary>
        public static readonly Join Layout = new LayoutJoin();

        /// <summary><see cref="Pattern.ForceGlue"/>: вплотную.</summary>
        public static readonly Join ForceGlue = new ForceGlueJoin();

        /// <summary><see cref="Pattern.AllowGlue"/>: с пробелами или вплотную, даже два «словесных» символа.</summary>
        public static readonly Join AllowGlue = new AllowGlueJoin();

        /// <summary><see cref="Pattern.ForceSpace"/>: хотя бы один пробел.</summary>
        public static readonly Join ForceSpace = new ForceSpaceJoin();

        /// <summary>Не стык, а начало ввода: перед стартовым правилом ничего нет.</summary>
        public static readonly Join Beginning = new BeginningJoin();

        /// <summary>Позиция, с которой начинается следующий элемент, или -1, если стык здесь невозможен.</summary>
        public abstract int Cross(EarleyRecognizer recognizer, int position);

        /// <summary>
        /// Может ли следующий элемент, начинающийся с <paramref name="first"/>, стоять вплотную к
        /// <paramref name="before"/>. Нужно в конце ввода, где следующего символа ещё нет и стык нельзя проверить.
        /// </summary>
        public abstract bool CanTouch(char before, char first);

        private static bool IsWordChar(char c) =>
            char.IsLetterOrDigit(c) || c == '_';

        private sealed class LayoutJoin : Join
        {
            public override int Cross(EarleyRecognizer recognizer, int position)
            {
                int skipped = recognizer.SkipLayout(position);

                // "letter" must not be read as "let" "ter": two word characters can only touch through a glue
                return skipped == position && recognizer.IsWordBoundaryViolated(position) ? -1 : skipped;
            }

            public override bool CanTouch(char before, char first) =>
                !(IsWordChar(before) && IsWordChar(first));
        }

        private sealed class ForceGlueJoin : Join
        {
            public override int Cross(EarleyRecognizer recognizer, int position) =>
                position;

            public override bool CanTouch(char before, char first) =>
                true;
        }

        private sealed class AllowGlueJoin : Join
        {
            public override int Cross(EarleyRecognizer recognizer, int position) =>
                recognizer.SkipLayout(position);

            public override bool CanTouch(char before, char first) =>
                true;
        }

        private sealed class ForceSpaceJoin : Join
        {
            public override int Cross(EarleyRecognizer recognizer, int position)
            {
                int skipped = recognizer.SkipLayout(position);
                return skipped > position ? skipped : -1;
            }

            public override bool CanTouch(char before, char first) =>
                false;
        }

        private sealed class BeginningJoin : Join
        {
            public override int Cross(EarleyRecognizer recognizer, int position) =>
                throw new System.InvalidOperationException("The beginning of the input isn't crossed.");

            public override bool CanTouch(char before, char first) =>
                true;
        }
    }
}
