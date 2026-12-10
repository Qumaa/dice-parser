using System;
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
                // sequences of one element type, two levels deep; a level is one more type, list literal and
                //  conditional signature
                .Type<INumericSequence>("seq<int>", "sequence of numbers")
                .Type<ISequence<IAssertion>>("seq<bool>", "sequence of conditions")
                .Type<ISequence<INumericSequence>>("seq<seq<int>>", "sequence of sequences of numbers")
                .Type<ISequence<ISequence<IAssertion>>>("seq<seq<bool>>", "sequence of sequences of conditions")
                .Name<IOperation>("comparison")
                // a comparison is also a condition
                .Cast<IOperation, IAssertion>(static x => x.AsAssertion)
                .Name<Conditional>("conditional value")
                // "condition ? value" as a number: the value, or 0 when the condition fails
                .Cast<Conditional, INumeric>(static x => x.OrZero())
                .Group("expr", "int", "bool", "seq<int>", "seq<bool>", "seq<seq<int>>", "seq<seq<bool>>")
                .Name("expr", "expression")

                // operands
                .Operand("uscalar", UnsignedInteger(),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("scalar", Sequence(Optional(Literal("-")), ForceGlue(), Reference("uscalar")),
                    static x => Node.Value.Constant(int.Parse(x.AsSpan())), "number")
                .Operand("boolean", Literal(True, False),
                    static x => Node.Value.Constant(bool.Parse(x.AsSpan())), "boolean")

                // one die is a number: "d20" and "1d20" offer no sequence operators
                .Operand("die", Sequence(Optional(Literal("1"), "1"), ForceGlue(), Literal("d"), ForceGlue(), Reference("uscalar")),
                    static x => Node.Value.Die(FacesOf(x)), "die")
                // several dice are a number (their sum) and a sequence (IComposite); the count is at least 2, so
                // "1d20" is only a die
                .Operand("dice", Sequence(Regex("[1-9][0-9]+|[2-9]", "number of dice"), ForceGlue(), Literal("d"),
                        ForceGlue(), Reference("uscalar")),
                    static x => Node.Value.Dice(FacesOf(x), CountOf(x)), "dice")
                // all elements are of one type, the first that fits them all: "[4d6, 2d6]" is a sequence of numbers
                //  (sums), "[4d6, [1, 2]]" — of sequences; "[]" has no type
                .ListOperator<INumeric, INumericSequence>("sequence", ListOf("int"),
                    static items => Node.Value.Sequence(items), "sequence")
                .ListOperator<IAssertion, ISequence<IAssertion>>("sequence", ListOf("bool"),
                    static items => Node.Value.Sequence(items))
                .ListOperator<INumericSequence, ISequence<INumericSequence>>("sequence", ListOf("seq<int>"),
                    static items => Node.Value.Sequence(items))
                .ListOperator<ISequence<IAssertion>, ISequence<ISequence<IAssertion>>>("sequence", ListOf("seq<bool>"),
                    static items => Node.Value.Sequence(items))
                .Brackets("paren", "(", ")", "parentheses")

                // aggregates: over a sequence the word may touch it, "2d20highest", "4d6h 3"; only on the left, and
                //  only for a sequence: "d6max" and "4d6 h3" are not read
                .Operator<INumericSequence, INumeric>("sum", PostfixOnSequence("s", "sum", "summation", "total"),
                    static nodes => Node.Value.Total(nodes), "sum")
                // a selection is a sequence of the kept values and a number, their sum: "4d6 highest 3 + 1",
                //  "4d6 highest 3 lowest"; without N one value is kept
                .Operator<INumericSequence, IComposite>("highest", PostfixOnSequence("h", "highest"),
                    static nodes => Node.Value.Highest(nodes), "highest")
                .Operator<INumericSequence, IComposite>("lowest", PostfixOnSequence("l", "lowest"),
                    static nodes => Node.Value.Lowest(nodes), "lowest")
                // the kept values are sorted from the best: "4d6 highest 3" = [6, 5, 3], 14
                .Operator<INumericSequence, INumeric, IComposite>("highest_n", InfixOnSequence("h", "highest"),
                    static (nodes, count) => Node.Value.Highest(nodes, count.Evaluate()), "highest N")
                .Operator<INumericSequence, INumeric, IComposite>("lowest_n", InfixOnSequence("l", "lowest"),
                    static (nodes, count) => Node.Value.Lowest(nodes, count.Evaluate()), "lowest N")
                
                .Operator<INumericSequence, INumeric>("max", PostfixOnSequence("max"), static node => Node.Operator.MaximumOfElements(node), "max")
                .Postfix<INumeric, INumeric>("max", "max", static node => Node.Operator.Maximum(node))
                .Operator<INumericSequence, INumeric>("min", PostfixOnSequence("min"), static node => Node.Operator.MinimumOfElements(node), "min")
                .Postfix<INumeric, INumeric>("min", "min", static node => Node.Operator.Minimum(node))
                
                // sequence producers
                // like dice, a repetition is a number (the sum) and a sequence: "d6:3 + 1", "d6:3 highest"
                // two spellings of one operator: ":" goes right next to its sides ("d6:3"), so that a ':' with spaces
                //  is always the "else" of a conditional; the word goes with spaces ("d6 times 3")
                // each copy is built anew from the input, so it is rolled on its own and has its own subtree
                .Repetition<INumeric, INumeric, IComposite>("times<colon>",
                    Sequence(Reference("int"), ForceGlue(), Literal(":"), ForceGlue(), Reference("int")),
                    static count => count.Evaluate(), static copies => Node.Value.Total(copies))
                .Repetition<INumeric, INumeric, IComposite>("times<word>",
                    Sequence(Reference("int"), Literal("times"), Reference("int")),
                    static count => count.Evaluate(), static copies => Node.Value.Total(copies))
                .Group("times", "times<colon>", "times<word>")
                .Name("times", "repetition")
                // both bounds included: "1..6" is 1-6, "6..1" counts down; like ':', ".." goes right next to its sides
                .Operator<INumeric, INumeric, INumericSequence>("range<dots>",
                    Sequence(Reference("int"), ForceGlue(), Literal(".."), ForceGlue(), Reference("int")), Range)
                .Infix<INumeric, INumeric, INumericSequence>("range<word>", "through", Range)
                .Group("range", "range<dots>", "range<word>")
                .Name("range", "range")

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
                .Signature("seq<int>", Handler.Binary<IAssertion, INumericSequence>(Node.Value.ConditionalSequence))
                .Signature("seq<bool>", Handler.Binary<IAssertion, ISequence<IAssertion>>(Node.Value.ConditionalSequence))
                .Signature("seq<seq<int>>",
                    Handler.Binary<IAssertion, ISequence<INumericSequence>>(Node.Value.ConditionalSequence))
                .Signature("seq<seq<bool>>",
                    Handler.Binary<IAssertion, ISequence<ISequence<IAssertion>>>(Node.Value.ConditionalSequence))
                .Returns(static t => t == "int" ? new[] { "int", "bool" } : new[] { t })
                .PreferInOrder()
                // a ':' after the value belongs to this '?': "c ? 1:2" is "c ? 1 : 2", not "c ? (1:2)"
                .CompleteAs(static t => Sequence(Reference("bool"), Literal("?"), Reference(t).Except("times<colon>")))
                .Name("when_true", "if")
                // both branches are of the same type, and so is the result
                // the first ':' after '?' is its "else": "a ? b ? 1 : 2" is "a ? (b ? 1 : 2)", and "c ? 1:2 : 3" needs
                //  brackets around the repetition, "c ? (1:2) : 3"
                .Overloaded("when_true_false")
                .Signature("int", Handler.Ternary<IAssertion, INumeric, INumeric>((condition, value, fallback) => Node.Value.Conditional(value, condition, fallback)))
                .Signature("bool", Handler.Ternary<IAssertion, IAssertion, IAssertion>(Node.Value.ConditionalAssertion))
                .Signature("seq<int>",
                    Handler.Ternary<IAssertion, INumericSequence, INumericSequence>(Node.Value.ConditionalSequence))
                .Signature("seq<bool>",
                    Handler.Ternary<IAssertion, ISequence<IAssertion>, ISequence<IAssertion>>(Node.Value.ConditionalSequence))
                .Signature("seq<seq<int>>", Handler.Ternary<IAssertion, ISequence<INumericSequence>,
                    ISequence<INumericSequence>>(Node.Value.ConditionalSequence))
                .Signature("seq<seq<bool>>", Handler.Ternary<IAssertion, ISequence<ISequence<IAssertion>>,
                    ISequence<ISequence<IAssertion>>>(Node.Value.ConditionalSequence))
                .PreferInOrder()
                .CompleteAs(static t => Sequence(Reference("bool"), Literal("?"),
                    Reference(t).Except("when_true", "times<colon>"), Literal(":"), Reference(t)))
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
                .Prefer("scalar", "negate");

        /// <summary>Литерал списка с элементами из <paramref name="elements"/>: «[1, d4, 3]».</summary>
        private static Pattern ListOf(string elements) =>
            Sequence(Literal("["), SeparatedBy(Reference(elements), Literal(",")), Literal("]"));

        /// <summary>Агрегат над последовательностью слева: слово может стоять вплотную к ней, «2d20highest».</summary>
        private static Pattern PostfixOnSequence(params string[] symbols) =>
            Sequence(Reference("seq<int>"), AllowGlue(), Literal(symbols));

        /// <summary>Агрегат с аргументом справа: вплотную можно только слева, «4d6highest 3».</summary>
        private static Pattern InfixOnSequence(params string[] symbols) =>
            Sequence(Reference("seq<int>"), AllowGlue(), Literal(symbols), Reference("int"));

        private static INumericSequence Range(INumeric from, INumeric to) =>
            Node.Value.Range(from.Evaluate().Value, to.Evaluate().Value);

        /// <summary>Число граней из записи кости: всё после «d».</summary>
        private static int FacesOf(Substring dice) =>
            int.Parse(dice.AsSpan(DieLetterIn(dice) + 1));

        /// <summary>Число костей из записи «XdN»: всё до «d».</summary>
        private static int CountOf(Substring dice) =>
            int.Parse(dice.AsSpan(0, DieLetterIn(dice)));

        private static int DieLetterIn(Substring dice) =>
            dice.IndexOf("d", StringComparison.OrdinalIgnoreCase);
    }
}
