using System.Collections.Generic;

namespace DiceRoll.Localization
{
    public sealed class EnglishExpressionStrings : ExpressionStrings
    {
        public override GrammarNames Names { get; } = new EnglishGrammarNames();

        public override GrammarDescriptions Descriptions { get; } = new EnglishGrammarDescriptions();

        public override string EmptyInput => "The expression is empty.";

        public override string UnexpectedEnd => "The expression ends too early.";

        public override string Unexpected(string found) =>
            $"Unexpected '{found}'.";

        public override string Expected => "Expected:";

        public override string ReadsAlone(string prefix, string start, string rest) =>
            $"'{prefix}' alone is a complete {start}, but '{rest}' after it doesn't fit.";

        public override string BindsTighter(string text, string parent, string child) =>
            $"'{text}' can't be here: {parent} binds tighter than {child}. Use parentheses.";

        public override string CantNest(string text, string parent, string child) =>
            $"'{text}' can't be here: {child} can't stand on this side of {parent}. Use parentheses.";

        public override string Excluded(string text, string parent, string child) =>
            $"'{text}' can't be here: {child} would be ambiguous in this place of {parent}. Use parentheses.";

        public override string MissingHandler(string rule) =>
            $"{rule} is recognized, but can't be evaluated yet.";

        public override string ArgumentType(string rule, string expected, string text, string actual) =>
            $"{rule} expects {expected} here, but '{text}' is {actual}.";

        public override string HandlerFailed(string rule, string message) =>
            $"{rule} failed: {message}";

        public override string UnsupportedArgument(string rule, string text) =>
            $"{rule} can't take '{text}'.";

        public override string DeadEnd(string text, string name) =>
            $"'{text}' ({name}) can't stand here by itself: it could only begin something longer.";

        public override string ContinuesWith => "It could continue with:";

        public override string Ambiguous(int readings) =>
            $"The expression can be read in {readings} ways.";
    }

    /// <summary>Читаемые имена языка уже английские.</summary>
    public sealed class EnglishGrammarNames : GrammarNames
    {
        public override string Of(string readableName) =>
            readableName;
    }

    /// <summary>Черновик описаний: по строке на элемент языка, в подсказках — справа от его написаний.</summary>
    public sealed class EnglishGrammarDescriptions : GrammarDescriptions
    {
        private static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            // operands
            ["uscalar"] = "a whole number",
            ["scalar"] = "a negative number: -3",
            ["boolean"] = "a condition that always passes or always fails",
            ["die"] = "one die: d6 is a number from 1 to 6",
            ["dice"] = "several dice, a sum and a sequence at once: 3d6",
            ["sequence"] = "a sequence of numbers: [1, 4, d6]",
            ["paren"] = "groups a part of the expression",

            // aggregates
            ["sum"] = "the sum of the sequence",
            ["highest"] = "the highest rolled value of the sequence",
            ["lowest"] = "the lowest rolled value of the sequence",
            ["highest_n"] = "keeps the N highest values: 4d6 highest 3",
            ["lowest_n"] = "keeps the N lowest values: 2d20 lowest 1",
            ["max<seq<int>>"] = "the largest possible value of an element: 4d6 max is 6",
            ["max<int>"] = "the largest possible value: 4d6 sum max is 24",
            ["min<seq<int>>"] = "the smallest possible value of an element: 4d6 min is 1",
            ["min<int>"] = "the smallest possible value: 4d6 sum min is 4",

            // sequence producers
            ["times"] = "rolls the left side N times separately, a sum and a sequence at once: d6:3",
            ["range"] = "every whole number between both sides, both included: 1..6",

            // unary
            ["not"] = "inverts the condition",
            ["negate"] = "changes the sign of the number",

            // arithmetics
            ["multiply"] = "multiplication",
            ["divide_up"] = "division, rounded up",
            ["divide_down"] = "division, rounded down",
            ["add"] = "addition",
            ["subtract"] = "subtraction",

            // comparison: passes with the left value
            ["greater_or_equal"] = "passes if the left side is greater or equal; the result is the left value",
            ["less_or_equal"] = "passes if the left side is less or equal; the result is the left value",
            ["greater"] = "passes if the left side is greater; the result is the left value",
            ["less"] = "passes if the left side is less; the result is the left value",
            ["equal<int>"] = "passes if both sides are equal; the result is the left value",
            ["equal<bool>"] = "passes if both conditions pass or both fail",
            ["not_equal<int>"] = "passes if the sides differ; the result is the left value",
            ["not_equal<bool>"] = "passes if exactly one of the conditions passes",

            // logical
            ["and"] = "passes if both conditions pass",
            ["or"] = "passes if any of the conditions passes",

            // conditional; a literal of a rule is described by "rule literal"
            ["when_true"] = "if: the value after '?' when the condition before it passes",
            ["when_true_false"] = "if-else: the value after '?' when the condition passes, the one after ':' otherwise",
            ["when_true_false ?"] = "if: the value after '?' when the condition before it passes",
            ["when_true_false :"] = "else: the value when the condition fails"
        };

        public override bool TryGet(string key, out string description) =>
            Descriptions.TryGetValue(key, out description);
    }
}
