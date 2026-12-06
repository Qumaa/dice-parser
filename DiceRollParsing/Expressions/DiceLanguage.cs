using System.Collections.Generic;
using System.Linq;
using DiceRoll.FluentExtensions;
using DiceRoll.Parsing.Grammars;
using static DiceRoll.Parsing.Grammars.Pattern;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>
    /// Язык выражений с костями: все операнды и операторы, перенесённые из TokensTable, включая инфиксные
    /// «seq highest N» / «seq lowest N» из его todo. Типы аргументов и результата каждого оператора берутся
    /// из сигнатуры его обработчика, группы уровней задают приоритеты.
    /// </summary>
    public static class DiceLanguage
    {
        public const string Start = "expr";

        /// <summary>Литералы логических значений: так их пишут во вводе, так их и показывают в выводе.</summary>
        public const string True = "true";

        public const string False = "false";

        public static readonly ExpressionLanguage Default = Builder().Build();

        public static ExpressionLanguageBuilder Builder() =>
            new ExpressionLanguageBuilder()
                // types; the order matters where one text reads as several types: the earlier is preferred
                .Type<INumeric>("int", "number")
                .Type<IAssertion>("bool", "condition")
                .Type<INumericSequence>("seq", "sequence")
                .Name<IOperation>("comparison")
                // a comparison is also a condition
                .Cast<IOperation, IAssertion>(static x => x.AsAssertion)
                .Name<Conditional>("conditional value")
                // "condition ? value" as a number: the value, or 0 when the condition fails
                .Cast<Conditional, INumeric>(static x => x.OrZero())
                .Group("expr", "int", "bool", "seq")
                .Name("expr", "expression")

                // operands
                .Operand("uscalar", UnsignedInteger(),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("scalar", Sequence(Optional(Literal("-")), ForceGlue(), Reference("uscalar")),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("boolean", Literal(True, False),
                    static x => Node.Value.Constant(bool.Parse(x.AsSpan())), "boolean")

                // a die is both a number and a sequence (IComposite)
                // todo: "d20" is built as Dice(20, 1) (a composite of one die) rather than Die(20), since a die is
                //  both a number and a sequence in the grammar; the handler can't tell a substituted count from "1d20"
                .Operator<INumeric, INumeric, IComposite>("die",
                    Sequence(Optional(Reference("uscalar"), "1"), ForceGlue(), Literal("d"), ForceGlue(), Reference("uscalar")),
                    static (count, faces) => Node.Value.Dice(faces.Evaluate(), count.Evaluate()), "die")
                // dice are one value, like a number: "2d6" is read and shown as a whole
                .AsOperand("die")
                .ListOperator<INumeric, INumericSequence>("sequence",
                    Sequence(Literal("["), SeparatedBy(Reference("int"), Literal(",")), Literal("]")),
                    static items => Node.Value.Sequence(items), "sequence")
                .Brackets("paren", "(", ")", "parentheses")

                // aggregates
                .Postfix<INumericSequence, INumeric>("sum", new[] { "s", "sum", "summation", "total" },
                    static nodes => Node.Value.Total(nodes), "sum")
                .Postfix<INumericSequence, INumeric>("highest", new[] { "h", "highest" },
                    static nodes => Node.Value.Highest(nodes), "highest")
                .Postfix<INumericSequence, INumeric>("lowest", new[] { "l", "lowest" },
                    static nodes => Node.Value.Lowest(nodes), "lowest")
                // several values stay a sequence, sorted from the best: "4d6 highest 3" = [6, 5, 3]
                .Infix<INumericSequence, INumeric, INumericSequence>("highest_n", new[] { "h", "highest" },
                    static (nodes, count) => Node.Value.KeepHighest(nodes, count.Evaluate()), "highest N")
                .Infix<INumericSequence, INumeric, INumericSequence>("lowest_n", new[] { "l", "lowest" },
                    static (nodes, count) => Node.Value.KeepLowest(nodes, count.Evaluate()), "lowest N")
                
                .Postfix<INumericSequence, INumeric>("max", "max", static node => Node.Operator.MaximumOfElements(node), "max")
                .Postfix<INumeric, INumeric>("max", "max", static node => Node.Operator.Maximum(node))
                .Postfix<INumericSequence, INumeric>("min", "min", static node => Node.Operator.MinimumOfElements(node), "min")
                .Postfix<INumeric, INumeric>("min", "min", static node => Node.Operator.Minimum(node))
                
                // sequence producers
                .Infix<INumeric, INumeric, INumericSequence>("times", new[] { ":", "times" },
                    static (left, right) => Node.Value.Sequence(left, right.Evaluate()), "repetition")
                // both bounds included: "1..6" is 1-6, "6..1" counts down
                .Infix<INumeric, INumeric, INumericSequence>("range", new[] { "..", "through" },
                    static (left, right) => Node.Value.Range(left.Evaluate().Value, right.Evaluate().Value), "range")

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
                // "condition ? value" without a fallback: a number is a Conditional, which reads as a number (the value
                // or 0) and as a bool (the condition); a sequence is empty and a bool is false when the condition fails
                .Overloaded("when_true")
                .Signature("int", Handler.Binary<IAssertion, INumeric>(
                    static (condition, value) => new Conditional(condition, value)))
                .Signature("bool", Handler.Binary<IAssertion, IAssertion>(Node.Value.ConditionalAssertion))
                .Signature("seq", Handler.Binary<IAssertion, INumericSequence>(Node.Value.ConditionalSequence))
                .Returns(static t => t == "int" ? new[] { "int", "bool" } : new[] { t })
                .PreferInOrder()
                .CompleteAs(static t => Sequence(Reference("bool"), Literal("?"), Reference(t)))
                .Name("when_true", "if")
                // both branches are of the same type, and so is the result
                // todo: "a ? b ? 1 : 2" is ambiguous — the ':' may belong to either '?'; choosing "a ? (b ? 1 : 2)"
                //  needs a relation that forbids when_true in the middle slot of when_true_false specifically
                .Overloaded("when_true_false")
                .Signature("int", Handler.Ternary<IAssertion, INumeric, INumeric>((condition, value, fallback) => Node.Value.Conditional(value, condition, fallback)))
                .Signature("bool", Handler.Ternary<IAssertion, IAssertion, IAssertion>(Node.Value.ConditionalAssertion))
                .Signature("seq", Handler.Ternary<IAssertion, INumericSequence, INumericSequence>(Node.Value.ConditionalSequence))
                .PreferInOrder()
                .CompleteAs(t => Sequence(Reference("bool"), Literal("?"), Reference(t), Literal(":"), Reference(t)))
                .Name("when_true_false", "if-else")

                // levels
                .Group("aggregates", "sum", "highest", "lowest", "highest_n", "lowest_n", "max", "min")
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
                // a conditional can't be the condition of another one: "a ? b : c ? d : e" nests to the right, and
                // "(a ? b) ? c" needs the brackets
                .RightAssociative("conditional")

                // same text, different readings
                .Prefer("uscalar", "scalar")
                // "c ? 1 : 2" is the ternary, not "c ? (1 : 2)" (a repetition in the branch without a fallback)
                .Prefer("when_true_false", "when_true<seq>")
                .Prefer("scalar", "negate");
    }
}
