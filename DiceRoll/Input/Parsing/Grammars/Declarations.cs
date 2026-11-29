using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>Правило из <see cref="GrammarBuilder.Rule"/>.</summary>
    internal sealed class RuleDeclaration
    {
        public string Name { get; }

        public Pattern Pattern { get; }

        public RuleDeclaration(string name, Pattern pattern)
        {
            Name = name;
            Pattern = pattern;
        }
    }

    /// <summary>
    /// «<see cref="Over"/> над <see cref="Under"/>»: из <see cref="GrammarBuilder.Tighter"/>
    /// или <see cref="GrammarBuilder.Prefer"/>.
    /// </summary>
    internal sealed class OrderDeclaration
    {
        public string Over { get; }

        public string Under { get; }

        public OrderDeclaration(string over, string under)
        {
            Over = over;
            Under = under;
        }
    }

    /// <summary>Набор правил, узлы которого не могут стоять друг в друге с одной из сторон.</summary>
    internal abstract class AssociativityDeclaration
    {
        public IReadOnlyList<string> Names { get; }

        private protected AssociativityDeclaration(IEnumerable<string> names) =>
            Names = names.ToArray();

        /// <summary>Запрещена ли позиция <paramref name="slot"/> из <paramref name="slotCount"/> для узла из набора.</summary>
        public abstract bool Forbids(int slot, int slotCount);

        /// <summary>Какая позиция запрещена, для сообщения: «last» / «first».</summary>
        public abstract string ForbiddenSide { get; }

        /// <summary>Объявление, как оно пишется в построителе: «LeftAssociative» / «RightAssociative».</summary>
        public abstract string Relation { get; }

        public string Format(DisplayNames names) =>
            $"{Relation}({string.Join(", ", Names.Select(names.Of))})";
    }

    /// <summary>Левая ассоциативность: узел из набора не может быть последним элементом другого такого же.</summary>
    internal sealed class LeftAssociativity : AssociativityDeclaration
    {
        public LeftAssociativity(IEnumerable<string> names) : base(names) { }

        public override string ForbiddenSide => "last";

        public override string Relation => "LeftAssociative";

        public override bool Forbids(int slot, int slotCount) =>
            slot == slotCount - 1;
    }

    /// <summary>Правая ассоциативность: узел из набора не может быть первым элементом другого такого же.</summary>
    internal sealed class RightAssociativity : AssociativityDeclaration
    {
        public RightAssociativity(IEnumerable<string> names) : base(names) { }

        public override string ForbiddenSide => "first";

        public override string Relation => "RightAssociative";

        public override bool Forbids(int slot, int slotCount) =>
            slot == 0;
    }
}
