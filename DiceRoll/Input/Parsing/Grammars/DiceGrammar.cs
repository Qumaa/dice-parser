using static DiceRoll.Input.Parsing.Grammars.Pattern;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Все операнды и операторы из TokensTable.BuildDefault, включая отмеченные todo
    /// (инфиксные «seq highest N» / «seq lowest N»), записанные как грамматика.
    /// Группы int / bool / seq играют роль типов, группы уровней — роль приоритетов.
    /// </summary>
    internal static class DiceGrammar
    {

        // declared before Default: static fields are initialized in order
        private static readonly string[] Types = { "int", "bool", "seq" };

        public static readonly Grammar Default = Builder().Build();

        public static GrammarBuilder Builder() =>
            new GrammarBuilder()
                // operands
                .Rule("uscalar", UnsignedInteger())
                .Rule("scalar", Sequence(Optional(Literal("-")), NoSpace(), Reference("uscalar")))
                .Rule("die", Sequence(Optional(Reference("uscalar"), "1"), NoSpace(), Literal("d"), NoSpace(), Reference("uscalar")))
                .Rule("boolean", Literal("true", "false"))
                .Rule("sequence", Sequence(Literal("["), SeparatedBy(Reference("int"), Literal(",")), Literal("]")))

                // parentheses keep the type of what's inside
                .Overloaded("paren", Types, t => Sequence(Literal("("), Reference(t), Literal(")")), preferInOrder: true)

                // aggregates
                .Rule("sum", Sequence(Reference("seq"), Literal("s", "sum", "summation", "total")))
                .Rule("highest", Sequence(Reference("seq"), Literal("h", "highest")))
                .Rule("lowest", Sequence(Reference("seq"), Literal("l", "lowest")))
                .Rule("highest_n", Sequence(Reference("seq"), Literal("h", "highest"), Reference("int")))
                .Rule("lowest_n", Sequence(Reference("seq"), Literal("l", "lowest"), Reference("int")))

                // sequence producers
                .Rule("times", Sequence(Reference("int"), Literal(":", "times"), Reference("int")))
                .Rule("range", Sequence(Reference("int"), Literal("..", "through"), Reference("int")))

                // unary (120)
                .Rule("not", Sequence(Literal("!", "not"), Reference("bool")))
                .Rule("negate", Sequence(Literal("-"), Reference("int")))

                // arithmetics (100, 90)
                .Rule("multiply", Sequence(Reference("int"), Literal("*"), Reference("int")))
                .Rule("divide_up", Sequence(Reference("int"), Literal("//"), Reference("int")))
                .Rule("divide_down", Sequence(Reference("int"), Literal("/"), Reference("int")))
                .Rule("add", Sequence(Reference("int"), Literal("+"), Reference("int")))
                .Rule("subtract", Sequence(Reference("int"), Literal("-"), Reference("int")))

                // comparison (80)
                .Rule("greater_or_equal", Sequence(Reference("int"), Literal(">="), Reference("int")))
                .Rule("less_or_equal", Sequence(Reference("int"), Literal("<="), Reference("int")))
                .Rule("greater", Sequence(Reference("int"), Literal(">"), Reference("int")))
                .Rule("less", Sequence(Reference("int"), Literal("<"), Reference("int")))

                // equality (70): both operands of the same type, the result is bool
                .Overloaded("equal", new[] { "int", "bool" }, t => Sequence(Reference(t), Literal("==", "="), Reference(t)),
                    resultGroup: _ => "bool", preferInOrder: true)
                .Overloaded("not_equal", new[] { "int", "bool" }, t => Sequence(Reference(t), Literal("!=", "=/="), Reference(t)),
                    resultGroup: _ => "bool", preferInOrder: true)

                // logical (60)
                .Rule("and", Sequence(Reference("bool"), Literal("&&", "&", "and"), Reference("bool")))
                .Rule("or", Sequence(Reference("bool"), Literal("||", "|", "or"), Reference("bool")))

                // conditional (50)
                // "condition ? value" is a Conditional: reads as a number (the value or 0) and as a bool (the condition)
                .Rule("when_true", Sequence(Reference("bool"), Literal("?"), Reference("int")))
                // both branches are of the same type, and so is the result
                // todo: "a ? b ? 1 : 2" is ambiguous — the ':' may belong to either '?'; choosing "a ? (b ? 1 : 2)"
                //  needs a relation that forbids when_true in the middle slot of when_true_false specifically
                .Overloaded("when_true_false", Types,
                    t => Sequence(Reference("bool"), Literal("?"), Reference(t), Literal(":"), Reference(t)), preferInOrder: true)

                // types
                .Group("int",
                    "uscalar", "scalar", "die",
                    "sum", "highest", "lowest", "negate",
                    "multiply", "divide_up", "divide_down", "add", "subtract",
                    "when_true")
                .Group("bool",
                    "boolean", "not",
                    "greater_or_equal", "less_or_equal", "greater", "less",
                    "and", "or",
                    "when_true")
                .Group("seq",
                    "die", "sequence", "times", "range", "highest_n", "lowest_n")
                .Group("expr", Types)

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
