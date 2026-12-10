using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Узел дерева разбора. Компактная запись (<see cref="ToString"/>): правило — «(имя дети...)» без литералов,
    /// правило только из токенов — его текст, список — «{...}», безымянная группа — «&lt;...&gt;»,
    /// отсутствующий элемент — «_».
    /// </summary>
    public abstract class SyntaxNode
    {
        private protected static readonly SyntaxNode[] NoChildren = new SyntaxNode[0];

        private protected readonly SyntaxNode[] ChildArray;

        /// <summary>Текст узла. Для синтетических узлов это текст значения по умолчанию, а не фрагмент ввода.</summary>
        public Substring Text { get; }

        /// <summary>Позиция узла во вводе.</summary>
        public int Position { get; }

        /// <summary>Длина узла во вводе (0 для синтетических и отсутствующих узлов).</summary>
        public int Length { get; }

        public int End => Position + Length;

        /// <summary>Узел подставлен из значения по умолчанию и в исходном тексте отсутствует.</summary>
        public bool IsSynthetic { get; }

        public IReadOnlyList<SyntaxNode> Children => ChildArray;

        public SyntaxNode this[int index] => ChildArray[index];

        private protected SyntaxNode(in Substring text, int position, int length, SyntaxNode[] children,
            bool isSynthetic)
        {
            Text = text;
            Position = position;
            Length = length;
            ChildArray = children ?? NoChildren;
            IsSynthetic = isSynthetic;
        }

        /// <summary>Копия дерева, помеченная как синтетическая и привязанная к позиции вставки.</summary>
        internal abstract SyntaxNode AsSyntheticAt(int position);

        private protected SyntaxNode[] SyntheticChildrenAt(int position) =>
            ChildArray.Select(x => x.AsSyntheticAt(position)).ToArray();

        public override string ToString()
        {
            StringBuilder builder = new();
            Write(builder);
            return builder.ToString();
        }

        internal abstract void Write(StringBuilder builder);

        private protected void WriteChildren(StringBuilder builder, string open, string close, bool leadingSpace)
        {
            builder.Append(open);
            bool first = !leadingSpace;

            foreach (SyntaxNode child in ChildArray)
            {
                if (child is TokenNode { IsLiteral: true })
                    continue;

                if (!first)
                    builder.Append(' ');

                child.Write(builder);
                first = false;
            }

            builder.Append(close);
        }
    }

    /// <summary>Узел именованного правила. Дети соответствуют элементам его паттерна один к одному.</summary>
    public sealed class RuleNode : SyntaxNode
    {
        public string Name => Production.Owner.Name;

        /// <summary>Индекс правила для проверки отношений.</summary>
        internal int RuleId => Production.Owner.Index;

        /// <summary>Продукция, которой распознан узел: по ней проверяются запреты на позиции детей.</summary>
        internal RuleProduction Production { get; }

        internal RuleNode(RuleProduction production, in Substring text, SyntaxNode[] children) :
            this(production, in text, text.Start, text.Length, children, false) { }

        private RuleNode(RuleProduction production, in Substring text, int position, int length,
            SyntaxNode[] children, bool isSynthetic) : base(in text, position, length, children, isSynthetic) =>
            Production = production;

        internal override SyntaxNode AsSyntheticAt(int position) =>
            new RuleNode(Production, Text, position, 0, SyntheticChildrenAt(position), true);

        internal override void Write(StringBuilder builder)
        {
            if (ChildArray.Length > 0 && ChildArray.All(x => x is TokenNode))
                builder.Append(Text.ToString());
            else
                WriteChildren(builder, "(" + Name, ")", leadingSpace: true);
        }
    }

    /// <summary>Распознанный терминал.</summary>
    public sealed class TokenNode : SyntaxNode
    {
        private readonly Terminal _terminal;

        public string Description => _terminal.Description;

        /// <summary>Токен литерала (оператор, ключевое слово, скобка).</summary>
        public bool IsLiteral => _terminal.IsLiteral;

        internal TokenNode(Terminal terminal, in Substring text) :
            this(terminal, in text, text.Start, text.Length, false) { }

        private TokenNode(Terminal terminal, in Substring text, int position, int length, bool isSynthetic) :
            base(in text, position, length, null, isSynthetic) =>
            _terminal = terminal;

        internal override SyntaxNode AsSyntheticAt(int position) =>
            new TokenNode(_terminal, Text, position, 0, true);

        internal override void Write(StringBuilder builder) =>
            builder.Append(Text.ToString());
    }

    /// <summary>Результат Loop/SeparatedBy: дети — элементы списка, разделители в него не входят.</summary>
    public sealed class ListNode : SyntaxNode
    {
        internal ListNode(in Substring text, SyntaxNode[] items) :
            this(in text, text.Start, text.Length, items, false) { }

        private ListNode(in Substring text, int position, int length, SyntaxNode[] items, bool isSynthetic) :
            base(in text, position, length, items, isSynthetic) { }

        internal override SyntaxNode AsSyntheticAt(int position) =>
            new ListNode(Text, position, 0, SyntheticChildrenAt(position), true);

        internal override void Write(StringBuilder builder) =>
            WriteChildren(builder, "{", "}", leadingSpace: false);
    }

    /// <summary>Безымянная группа из нескольких элементов (например, Opt(Seq(a, b))).</summary>
    public sealed class SequenceNode : SyntaxNode
    {
        internal SequenceNode(in Substring text, SyntaxNode[] children) :
            this(in text, text.Start, text.Length, children, false) { }

        private SequenceNode(in Substring text, int position, int length, SyntaxNode[] children, bool isSynthetic) :
            base(in text, position, length, children, isSynthetic) { }

        internal override SyntaxNode AsSyntheticAt(int position) =>
            new SequenceNode(Text, position, 0, SyntheticChildrenAt(position), true);

        internal override void Write(StringBuilder builder) =>
            WriteChildren(builder, "<", ">", leadingSpace: false);
    }

    /// <summary>Необязательный элемент, который не встретился и не имеет значения по умолчанию.</summary>
    public sealed class MissingNode : SyntaxNode
    {
        internal MissingNode(in Substring empty) :
            base(in empty, empty.Start, 0, null, false) { }

        internal override SyntaxNode AsSyntheticAt(int position) =>
            this;

        internal override void Write(StringBuilder builder) =>
            builder.Append('_');
    }
}
