using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>Почему узел не может стоять в этой позиции своего родителя.</summary>
    public abstract class RelationViolation
    {
        /// <summary>Правило родителя.</summary>
        public string Parent { get; }

        /// <summary>Правило ребёнка.</summary>
        public string Child { get; }

        private protected RelationViolation(string parent, string child)
        {
            Parent = parent;
            Child = child;
        }

        public abstract string Format(DisplayNames names);

        public override string ToString() =>
            Format(DisplayNames.Technical);
    }

    /// <summary>Родитель связывает сильнее ребёнка, и ребёнок мог бы забрать часть ввода родителя.</summary>
    public sealed class PrecedenceViolation : RelationViolation
    {
        internal OrderReason Reason { get; }

        internal PrecedenceViolation(string parent, string child, OrderReason reason) : base(parent, child) =>
            Reason = reason;

        public override string Format(DisplayNames names) =>
            $"'{names.Of(Parent)}' binds tighter than '{names.Of(Child)}' ({Reason.Format(names)})";
    }

    /// <summary>Нарушена ассоциативность: узел из того же набора стоит с «неправильной» стороны.</summary>
    public sealed class AssociativityViolation : RelationViolation
    {
        private readonly AssociativityDeclaration _declaration;

        internal AssociativityViolation(string parent, string child, AssociativityDeclaration declaration) :
            base(parent, child) =>
            _declaration = declaration;

        public override string Format(DisplayNames names) =>
            $"'{names.Of(Child)}' can't be the {_declaration.ForbiddenSide} element of '{names.Of(Parent)}' " +
            $"({_declaration.Format(names)})";
    }

    /// <summary>Узел стоит на месте, где его запрещает <see cref="Pattern.Except"/> в паттерне родителя.</summary>
    public sealed class ExclusionViolation : RelationViolation
    {
        private readonly IReadOnlyList<string> _excluded;

        internal ExclusionViolation(string parent, string child, IReadOnlyList<string> excluded) :
            base(parent, child) =>
            _excluded = excluded;

        public override string Format(DisplayNames names) =>
            $"'{names.Of(Child)}' can't stand in this place of '{names.Of(Parent)}' " +
            $"(Except({string.Join(", ", _excluded.Select(names.Of))}))";
    }

    /// <summary>Откуда взялось «a над b»: объявлено напрямую или следует по транзитивности.</summary>
    internal abstract class OrderReason
    {
        public abstract string Format(DisplayNames names);
    }

    internal sealed class DeclaredOrder : OrderReason
    {
        private readonly string _relation;
        private readonly string _over;
        private readonly string _under;

        public DeclaredOrder(string relation, string over, string under)
        {
            _relation = relation;
            _over = over;
            _under = under;
        }

        public override string Format(DisplayNames names) =>
            $"{_relation}({names.Of(_over)}, {names.Of(_under)})";
    }

    internal sealed class TransitiveOrder : OrderReason
    {
        private readonly string _over;
        private readonly string _via;
        private readonly string _under;

        public TransitiveOrder(string over, string via, string under)
        {
            _over = over;
            _via = via;
            _under = under;
        }

        public override string Format(DisplayNames names) =>
            $"transitively: '{names.Of(_over)}' over '{names.Of(_via)}' over '{names.Of(_under)}'";
    }
}
