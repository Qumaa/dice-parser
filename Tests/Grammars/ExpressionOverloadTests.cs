namespace Tests.Grammars
{
    using DiceRoll;
    using DiceRoll.Input.Parsing.Expressions;
    using static DiceRoll.Input.Parsing.Grammars.Pattern;

    /// <summary>Перегрузки языка выражений: обработчик у каждой сигнатуры.</summary>
    [TestClass]
    public class ExpressionOverloadTests
    {
        private static ExpressionLanguage Ternary() =>
            new ExpressionLanguageBuilder()
                .Type<INumeric>("int", "number")
                .Type<IAssertion>("bool", "condition")
                .Group("expr", "int", "bool")
                .Operand("n", UnsignedInteger(), static x => Node.Value.Constant(int.Parse(x.ToString())))
                .Operand("b", Literal("true", "false"), static x => Node.Value.Constant(bool.Parse(x.ToString())))
                .Overloaded("pick")
                .Signature("int", Handler.Ternary<IAssertion, INumeric, INumeric>(
                    static (c, a, b) => Node.Value.Conditional(a, c, b)))
                .Signature("bool", Handler.Ternary<IAssertion, IAssertion, IAssertion>(
                    static (c, a, b) => Node.Value.ConditionalAssertion(c, a, b)))
                .PreferInOrder()
                .CompleteAs(static t => Sequence(Reference("bool"), Literal("?"), Reference(t), Literal(":"), Reference(t)))
                .Build();

        [DataTestMethod]
        [DataRow("true ? 1 : 2", "pick<int>", 1)]
        [DataRow("false ? 1 : 2", "pick<int>", 2)]
        public void EachSignatureGetsItsHandlerForNumbers(string input, string rule, int expected)
        {
            ExpressionNode root = Build(input);

            Assert.AreEqual(rule, root.Rule);
            Assert.AreEqual(expected, ((INumeric)root.Node).Evaluate().Value);
        }

        [DataTestMethod]
        [DataRow("true ? false : true", false)]
        [DataRow("false ? false : true", true)]
        public void EachSignatureGetsItsHandlerForConditions(string input, bool expected)
        {
            ExpressionNode root = Build(input);

            Assert.AreEqual("pick<bool>", root.Rule);
            Assert.AreEqual(expected, ((IAssertion)root.Node).Evaluate().Value);
        }

        private static ExpressionNode Build(string input)
        {
            ExpressionResult result = Ternary().Parse(input, "expr");

            if (result is not BuiltExpression built)
                throw new AssertFailedException($"'{input}' was not built: {result}");

            return built.Tree.Root;
        }
    }
}
