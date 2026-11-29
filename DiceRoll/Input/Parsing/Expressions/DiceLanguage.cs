using System.Collections.Generic;
using System.Linq;
using DiceRoll.FluentExtensions;
using DiceRoll.Input.Parsing.Grammars;
using static DiceRoll.Input.Parsing.Grammars.Pattern;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>
    /// Язык выражений с костями: все операнды и операторы, перенесённые из TokensTable, включая инфиксные
    /// «seq highest N» / «seq lowest N» из его todo. Типы аргументов и результата каждого оператора берутся
    /// из сигнатуры его обработчика, группы уровней задают приоритеты.
    /// </summary>
    internal static class DiceLanguage
    {
        public const string Start = "expr";

        public static readonly ExpressionLanguage Default = Builder().Build();

        public static ExpressionLanguageBuilder Builder() =>
            new ExpressionLanguageBuilder()
                // types; the order matters where one text reads as several types: the earlier is preferred
                .Type<INumeric>("int", "number")
                .Type<IAssertion>("bool", "condition")
                .Type<ISequence<INumeric>>("seq", "sequence")
                .Name<IOperation>("comparison")
                // a comparison is also a condition
                .Cast<IOperation, IAssertion>(static x => x.AsAssertion)
                .Name<Conditional>("conditional value")
                .Group("expr", "int", "bool", "seq")
                .Name("expr", "expression")

                // operands
                .Operand("uscalar", UnsignedInteger(),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("scalar", Sequence(Optional(Literal("-")), NoSpace(), Reference("uscalar")),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("boolean", Literal("true", "false"),
                    static x => Node.Value.Constant(bool.Parse(x.AsSpan())), "boolean")

                // a die is both a number and a sequence (IComposite)
                // todo: "d20" is built as Dice(20, 1) (a composite of one die) rather than Die(20), since a die is
                //  both a number and a sequence in the grammar; the handler can't tell a substituted count from "1d20"
                .Operator<INumeric, INumeric, IComposite>("die",
                    Sequence(Optional(Reference("uscalar"), "1"), NoSpace(), Literal("d"), NoSpace(), Reference("uscalar")),
                    static (count, faces) => Node.Value.Dice(faces.Evaluate(), count.Evaluate()), "die")
                .ListOperator<INumeric, ISequence<INumeric>>("sequence",
                    Sequence(Literal("["), SeparatedBy(Reference("int"), Literal(",")), Literal("]")),
                    static items => Node.Value.Sequence(items), "sequence")
                .Brackets("paren", "(", ")", "parentheses")

                // aggregates
                .Postfix<ISequence<INumeric>, INumeric>("sum", new[] { "s", "sum", "summation", "total" },
                    static nodes => Node.Value.Composite<Total>(nodes), "sum")
                .Postfix<ISequence<INumeric>, INumeric>("highest", new[] { "h", "highest" },
                    static nodes => Node.Value.Composite<KeepHighest>(nodes), "highest")
                .Postfix<ISequence<INumeric>, INumeric>("lowest", new[] { "l", "lowest" },
                    static nodes => Node.Value.Composite<KeepLowest>(nodes), "lowest")
                // todo: highest_n / lowest_n ("4d6 highest 3") have no handlers: the core has no "keep N highest/lowest"
                //  yet, so they currently end with MissingHandlerError
                .Infix<ISequence<INumeric>, INumeric, ISequence<INumeric>>("highest_n", new[] { "h", "highest" },
                    null, "highest N")
                .Infix<ISequence<INumeric>, INumeric, ISequence<INumeric>>("lowest_n", new[] { "l", "lowest" },
                    null, "lowest N")

                // sequence producers
                .Infix<INumeric, INumeric, ISequence<INumeric>>("times", new[] { ":", "times" },
                    static (left, right) => Node.Value.Sequence(left, right.Evaluate()), "repetition")
                .Infix<INumeric, INumeric, ISequence<INumeric>>("range", new[] { "..", "through" }, static (left, right) =>
                {
                    Outcome lo = left.Evaluate();
                    Outcome ro = right.Evaluate();

                    // todo: ported as is from TokensTable — the upper bound is excluded, so 1..6 gives 1-5;
                    //  should the count be ro - lo + 1?
                    IEnumerable<int> ints = Enumerable.Range(lo, ro - lo);
                    IEnumerable<INumeric> nodes = ints.Select(x => x.AsConstant());

                    return Node.Value.Sequence(nodes);
                }, "range")

                // unary
                .Prefix<IAssertion, IAssertion>("not", new[] { "!", "not" }, static node => node.Not(), "negation")
                .Prefix<INumeric, INumeric>("negate", "-", static node => node.Negate(), "negation")

                // arithmetics
                .Infix<INumeric, INumeric, INumeric>("multiply", "*", static (l, r) => l.Multiply(r), "multiplication")
                .Infix<INumeric, INumeric, INumeric>("divide_up", "//", static (l, r) => l.DivideRoundUp(r), "division")
                .Infix<INumeric, INumeric, INumeric>("divide_down", "/", static (l, r) => l.DivideRoundDown(r), "division")
                .Infix<INumeric, INumeric, INumeric>("add", "+", static (l, r) => l.Add(r), "addition")
                .Infix<INumeric, INumeric, INumeric>("subtract", "-", static (l, r) => l.Subtract(r), "subtraction")

                // comparison: the result is an IOperation, which is cast to a condition
                .Infix<INumeric, INumeric, IOperation>("greater_or_equal", ">=", static (l, r) => l.GreaterThanOrEqual(r), "comparison")
                .Infix<INumeric, INumeric, IOperation>("less_or_equal", "<=", static (l, r) => l.LessThanOrEqual(r), "comparison")
                .Infix<INumeric, INumeric, IOperation>("greater", ">", static (l, r) => l.GreaterThan(r), "comparison")
                .Infix<INumeric, INumeric, IOperation>("less", "<", static (l, r) => l.LessThan(r), "comparison")

                // equality: declared twice, so it becomes equal<int> / equal<bool>
                .Infix<INumeric, INumeric, IOperation>("equal", new[] { "==", "=" }, static (l, r) => l.Equal(r), "equality")
                .Infix<IAssertion, IAssertion, IAssertion>("equal", new[] { "==", "=" }, static (l, r) => l.Equal(r))
                .Infix<INumeric, INumeric, IOperation>("not_equal", new[] { "!=", "=/=" }, static (l, r) => l.NotEqual(r), "inequality")
                .Infix<IAssertion, IAssertion, IAssertion>("not_equal", new[] { "!=", "=/=" }, static (l, r) => l.NotEqual(r))

                // logical
                .Infix<IAssertion, IAssertion, IAssertion>("and", new[] { "&&", "&", "and" }, static (l, r) => l.And(r), "and")
                .Infix<IAssertion, IAssertion, IAssertion>("or", new[] { "||", "|", "or" }, static (l, r) => l.Or(r), "or")

                // conditional
                // "condition ? value" is a Conditional: reads as a number (the value or 0) and as a bool (the condition)
                // todo: the result is a Conditional (IOperation), which the grammar also allows as a number, but the core
                //  has no IOperation -> INumeric conversion: "(false ? d4) + 3" fails with ArgumentTypeError;
                //  once there is one, register it with .Cast<IOperation, INumeric>(...) and drop 'into'
                .Infix<IAssertion, INumeric, IOperation>("when_true", "?", static (condition, value) => value.WhenTrue(condition),
                    "condition", into: new[] { "int", "bool" })
                // both branches are of the same type, and so is the result
                // todo: "a ? b ? 1 : 2" is ambiguous — the ':' may belong to either '?'; choosing "a ? (b ? 1 : 2)"
                //  needs a relation that forbids when_true in the middle slot of when_true_false specifically
                // todo when_true_false handler
                .Overloaded("when_true_false")
                .Each("int", "bool", "seq")
                .PreferInOrder()
                .CompleteAs(t => Sequence(Reference("bool"), Literal("?"), Reference(t), Literal(":"), Reference(t)))
                .Name("when_true_false", "condition")

                // levels
                .Group("aggregates", "sum", "highest", "lowest", "highest_n", "lowest_n")
                .Group("unary", "not", "negate")
                .Group("multiplicative", "multiply", "divide_up", "divide_down")
                .Group("additive", "add", "subtract")
                .Group("comparison", "greater_or_equal", "less_or_equal", "greater", "less")
                .Group("equality", "equal", "not_equal")
                .Group("logical", "and", "or")
                .Group("conditional", "when_true", "when_true_false")
                // sequence producers bind tighter than aggregates: "d6 : 3 sum" is the sum of three d6
                .Precedence(
                    "times", "range", "aggregates", "unary", "multiplicative", "additive",
                    "comparison", "equality", "logical", "conditional")
                .LeftAssociative("aggregates")
                .LeftAssociative("times")
                .LeftAssociative("range")
                .LeftAssociative("multiplicative")
                .LeftAssociative("additive")
                .LeftAssociative("comparison")
                .LeftAssociative("equality")
                .LeftAssociative("logical")

                // same text, different readings
                .Prefer("uscalar", "scalar")
                .Prefer("scalar", "negate");
    }
}
