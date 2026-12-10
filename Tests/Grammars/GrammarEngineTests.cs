namespace Tests.Grammars
{
    using DiceRoll.Parsing.Grammars;
    using static DiceRoll.Parsing.Grammars.Pattern;

    [TestClass]
    public class GrammarEngineTests
    {
        /// <summary>Пример из GrammarTests.Example1, записанный через новый построитель.</summary>
        private static GrammarBuilder Arithmetics() =>
            new GrammarBuilder()
                .Rule("uscalar", UnsignedInteger())
                .Rule("scalar", Sequence(Optional(Literal("-")), ForceGlue(), Reference("uscalar")))
                .Rule("die", Sequence(Optional(Reference("uscalar"), "1"), ForceGlue(), Literal("d"), ForceGlue(), Reference("uscalar")))
                .Rule("bool", Literal("true", "false"))
                .Rule("add", Sequence(Reference("int"), Literal("+"), Reference("int")))
                .Rule("subtract", Sequence(Reference("int"), Literal("-"), Reference("int")))
                .Rule("multiply", Sequence(Reference("int"), Literal("*"), Reference("int")))
                .Rule("divide", Sequence(Reference("int"), Literal("/"), Reference("int")))
                .Group("int", "uscalar", "scalar", "die", "arithmetics_1", "arithmetics_2")
                .Group("arithmetics_1", "add", "subtract")
                .Group("arithmetics_2", "multiply", "divide")
                .Prefer("uscalar", "scalar");

        [TestMethod]
        public void Example1()
        {
            Grammar grammar = Arithmetics()
                .Tighter("arithmetics_2", "arithmetics_1")
                .LeftAssociative("arithmetics_1")
                .LeftAssociative("arithmetics_2")
                .Build();

            grammar.Reads("4 * 5 + 6", "int", "(add (multiply 4 5) 6)");
            grammar.Reads("4 + 5 * 6", "int", "(add 4 (multiply 5 6))");
            grammar.Reads("4 - 5 + 6", "int", "(add (subtract 4 5) 6)");
            grammar.Reads("d20 + 2d6 * -3", "int", "(add (die 1 20) (multiply (die 2 6) (scalar 3)))");
        }

        [TestMethod]
        public void WithoutRelationsEveryReadingIsReported()
        {
            Grammar grammar = Arithmetics().Build();

            AmbiguousResult result = grammar.IsAmbiguous("4 * 5 + 6", "int");
            CollectionAssert.AreEquivalent(
                new[] { "(add (multiply 4 5) 6)", "(multiply 4 (add 5 6))" },
                result.Trees.Select(x => x.ToString()).ToArray());

            // same operator twice: associativity is a relation as well
            grammar.IsAmbiguous("1 + 2 + 3", "int");
        }

        [TestMethod]
        public void PreferenceResolvesSameTextReadings()
        {
            Grammar without = new GrammarBuilder()
                .Rule("uscalar", UnsignedInteger())
                .Rule("scalar", Sequence(Optional(Literal("-")), ForceGlue(), Reference("uscalar")))
                .Group("int", "uscalar", "scalar")
                .Build();

            without.IsAmbiguous("4", "int");

            Grammar with = without.Extend().Prefer("uscalar", "scalar").Build();

            with.Reads("4", "int", "4");
            with.Reads("-4", "int", "(scalar 4)");
        }

        [TestMethod]
        public void NonExpressionPriority()
        {
            GrammarBuilder builder = new GrammarBuilder()
                .Rule("uscalar", UnsignedInteger())
                .Rule("die", Sequence(Optional(Reference("uscalar"), "1"), ForceGlue(), Literal("d"), ForceGlue(), Reference("uscalar")))
                .Rule("name", Regex("[a-z_][a-z0-9_]*", "name"))
                .Rule("let", Sequence(Literal("let"), Reference("name"), Literal("="), Reference("value")))
                .Rule("cast", Sequence(Reference("value"), Literal("as"), Reference("name")))
                .Group("value", "die", "let", "cast");

            builder.Build().IsAmbiguous("let atk = d20 as fixed", "value");

            Grammar grammar = builder.Tighter("cast", "let").Build();

            grammar.Reads("let atk = d20 as fixed", "value", "(let atk (cast (die 1 20) fixed))");
            grammar.Fails("letatk = d20", "value");
        }

        [TestMethod]
        public void OptionalWithoutDefaultIsMissing()
        {
            Grammar grammar = Arithmetics().Build();
            SyntaxNode scalar = grammar.Tree("4", "scalar");

            Assert.IsInstanceOfType(scalar[0], typeof(MissingNode));
            Assert.AreEqual("(scalar _ 4)", scalar.ToString());
        }

        [TestMethod]
        public void OptionalDefaultIsParsedWithItsPattern()
        {
            Assert.ThrowsException<GrammarException>(() =>
                new GrammarBuilder()
                    .Rule("uscalar", UnsignedInteger())
                    .Rule("die", Sequence(Optional(Reference("uscalar"), "one"), ForceGlue(), Literal("d"), ForceGlue(), Reference("uscalar")))
                    .Build());
        }

        [TestMethod]
        public void Loops()
        {
            Grammar grammar = new GrammarBuilder()
                .Rule("uscalar", UnsignedInteger())
                .Rule("numbers", Loop(Reference("uscalar")))
                .Rule("at_least_two", Loop(Reference("uscalar"), min: 2))
                // the bracket style from the discussion: (item ",")* item
                .Rule("list", Sequence(Literal("["), Loop(Sequence(Reference("uscalar"), Literal(","))), Reference("uscalar"), Literal("]")))
                .Rule("csv", Sequence(Literal("("), SeparatedBy(Reference("uscalar"), Literal(","), min: 0), Literal(")")))
                .Build();

            grammar.Reads("1 2 3", "numbers", "(numbers {1 2 3})");
            grammar.Reads("1", "numbers", "(numbers {1})");
            grammar.Fails("1", "at_least_two");
            grammar.Reads("1 2", "at_least_two", "(at_least_two {1 2})");
            grammar.Reads("[1, 2, 3]", "list", "(list {<1> <2>} 3)");
            grammar.Reads("[3]", "list", "(list {} 3)");
            grammar.Reads("(1, 2, 3)", "csv", "(csv {1 2 3})");
            grammar.Reads("()", "csv", "(csv {})");
            grammar.Fails("(1,)", "csv");
        }

        [TestMethod]
        public void LoopOfEmptyElementIsRejected() =>
            Assert.ThrowsException<GrammarException>(() =>
                new GrammarBuilder()
                    .Rule("x", Loop(Optional(Literal("x"))))
                    .Build());

        [TestMethod]
        public void UnknownNamesAreReportedAtBuild()
        {
            GrammarException exception = Assert.ThrowsException<GrammarException>(() =>
                new GrammarBuilder()
                    .Rule("add", Sequence(Reference("int"), Literal("+"), Reference("int")))
                    .Group("numbers", "uscalar")
                    .Tighter("add", "nothing")
                    .Build());

            Assert.AreEqual(4, exception.Errors.Count, exception.Message);
        }

        /// <summary>Оператор с четырьмя «уровнями», заданными через группы, и переопределение одной пары.</summary>
        private static GrammarBuilder FourOperators() =>
            new GrammarBuilder()
                .Rule("n", UnsignedInteger())
                .Rule("a1", Sequence(Reference("int"), Literal("&"), Reference("int")))
                .Rule("a2", Sequence(Reference("int"), Literal("^"), Reference("int")))
                .Rule("b1", Sequence(Reference("int"), Literal("~"), Reference("int")))
                .Rule("b2", Sequence(Reference("int"), Literal("%"), Reference("int")))
                .Group("int", "n", "g1", "g2")
                .Group("g1", "a1", "a2")
                .Group("g2", "b1", "b2")
                .LeftAssociative("g1")
                .LeftAssociative("g2");

        [TestMethod]
        public void SpecificBeatsGeneric()
        {
            Grammar grammar = FourOperators()
                .Tighter("g1", "g2")
                .Tighter("b1", "a1")
                .Build();

            grammar.Reads("1 & 2 % 3", "int", "(b2 (a1 1 2) 3)"); // group rule
            grammar.Reads("1 ^ 2 ~ 3", "int", "(b1 (a2 1 2) 3)"); // group rule
            grammar.Reads("1 & 2 ~ 3", "int", "(a1 1 (b1 2 3))"); // overridden pair
        }

        [TestMethod]
        public void IncomparableSpecificityIsAConflict()
        {
            GrammarException exception = Assert.ThrowsException<GrammarException>(() =>
                FourOperators()
                    .Tighter("a1", "g2") // a1 over b1 at depth (0, 1)
                    .Tighter("b1", "g1") // b1 over a1 at depth (1, 0)
                    .Build());

            StringAssert.Contains(exception.Message, "'a1' and 'b1'");
        }

        [TestMethod]
        public void TighterIsTransitive()
        {
            Grammar grammar = FourOperators()
                .Precedence("a1", "a2", "b1")
                .Build();

            grammar.Reads("1 ~ 2 & 3", "int", "(b1 1 (a1 2 3))");
            grammar.Reads("1 & 2 ~ 3", "int", "(b1 (a1 1 2) 3)");
        }

        /// <summary>Tighter не запрещает узел там, где его нельзя прочесть иначе.</summary>
        [TestMethod]
        public void TighterOnlyAppliesWhereTheChildCanBeMisread()
        {
            Grammar grammar = new GrammarBuilder()
                .Rule("n", UnsignedInteger())
                .Rule("add", Sequence(Reference("int"), Literal("+"), Reference("int")))
                .Rule("bang", Sequence(Reference("int"), Literal("!")))
                .Rule("paren", Sequence(Literal("("), Reference("int"), Literal(")")))
                .Group("int", "n", "add", "bang", "paren")
                .Tighter("add", "bang")
                .Build();

            // the postfix on the left has nothing on its right that '+' could take
            grammar.Reads("1 ! + 2", "int", "(add (bang 1) 2)");
            // on the right it could take "2" only: "1 + 2 !" is "(1 + 2) !"
            grammar.Reads("1 + 2 !", "int", "(bang (add 1 2))");
            grammar.Reads("1 + (2 !)", "int", "(add 1 (paren (bang 2)))");
        }

        [TestMethod]
        public void CyclicRelationsAreRejected() =>
            Assert.ThrowsException<GrammarException>(() =>
                FourOperators().Precedence("a1", "a2", "b1", "a1").Build());

        [TestMethod]
        public void GrammarCanBeExtendedAtRuntime()
        {
            Grammar basic = Arithmetics()
                .Tighter("arithmetics_2", "arithmetics_1")
                .LeftAssociative("arithmetics_1")
                .LeftAssociative("arithmetics_2")
                .Build();

            Grammar extended = basic.Extend()
                .Rule("modulo", Sequence(Reference("int"), Literal("%"), Reference("int")))
                .Group("arithmetics_2", "modulo")
                .Build();

            extended.Reads("7 % 3 + 1", "int", "(add (modulo 7 3) 1)");
            extended.Reads("7 * 3 % 2", "int", "(modulo (multiply 7 3) 2)");
            basic.Fails("7 % 3 + 1", "int");
        }

        /// <summary>Объявленные переменные: категория динамического терминала — тип переменной.</summary>
        private sealed class Scope : GrammarContext
        {
            public readonly Dictionary<string, string> Variables = new();

            public override IEnumerable<string> GetCandidates(string category) =>
                Variables.Where(x => x.Value == category).Select(x => x.Key);
        }

        [TestMethod]
        public void OverloadsShareOneTypeAcrossSeveralPlaces()
        {
            Grammar grammar = new GrammarBuilder()
                .Rule("number", UnsignedInteger())
                .Rule("flag", Literal("yes", "no"))
                .Group("int", "number")
                .Group("bool", "flag")
                .Overloaded("pair")
                .Each("int", "bool")
                .Returns("pairs")
                .CompleteAs(t => Sequence(Literal("<"), Reference(t), Literal(","), Reference(t), Literal(">")))
                .Group("any", "int", "bool", "pairs")
                .Build();

            grammar.Reads("<1, 2>", "any", "(pair<int> 1 2)");
            grammar.Reads("<yes, no>", "any", "(pair<bool> yes no)");
            grammar.Fails("<1, no>", "any");
            Assert.AreEqual("pair<int>", GrammarBuilder.OverloadName("pair", "int"));
            CollectionAssert.IsSubsetOf(new[] { "pair<int>", "pair<bool>" }, grammar.Rules.ToArray());
            CollectionAssert.Contains(grammar.Groups.ToArray(), "pair");
        }

        [TestMethod]
        public void OverloadsCanTakeSeveralTypes()
        {
            Grammar grammar = new GrammarBuilder()
                .Rule("number", UnsignedInteger())
                .Rule("list", Sequence(Literal("["), SeparatedBy(Reference("int"), Literal(",")), Literal("]")))
                .Group("int", "number")
                .Group("seq", "list")
                .Overloaded("compare")
                .Signature("int", "int")
                .Signature("seq", "int")
                .Returns((first, _) => first == "int" ? new[] { "int" } : Array.Empty<string>())
                .CompleteAs((first, second) => Sequence(Reference(first), Literal("<=>"), Reference(second)))
                .Group("any", "int", "seq", "compare")
                .LeftAssociative("compare")
                .Build();

            // same type everywhere: abbreviated; mixed: the whole signature
            grammar.Reads("1 <=> 2", "any", "(compare<int> 1 2)");
            grammar.Reads("[1, 2] <=> 3", "any", "(compare<seq,int> (list {1 2}) 3)");
            grammar.Fails("1 <=> [2]", "any");

            // only compare<int> was put into "int"
            grammar.Reads("1 <=> 2 <=> 3", "any", "(compare<int> (compare<int> 1 2) 3)");
            grammar.Fails("[1] <=> 2 <=> 3", "int");

            Assert.AreEqual("compare<seq,int>", GrammarBuilder.OverloadName("compare", "seq", "int"));
            Assert.AreEqual("compare<int>", GrammarBuilder.OverloadName("compare", "int", "int"));
        }

        [TestMethod]
        public void RelationsCanTargetAllOverloadsOrOne()
        {
            GrammarBuilder builder = new GrammarBuilder()
                .Rule("n", UnsignedInteger())
                .Rule("add", Sequence(Reference("int"), Literal("+"), Reference("int")))
                .Group("int", "n", "add")
                .Overloaded("twice")
                .Signature("int")
                .CompleteAs(t => Sequence(Reference(t), Literal("*"), Literal("2")))
                .LeftAssociative("add");

            Grammar basic = builder.Build();
            basic.IsAmbiguous("1 + 1 * 2", "int");

            basic.Extend().Tighter("twice", "add").Build()
                .Reads("1 + 1 * 2", "int", "(add 1 (twice<int> 1))");
            basic.Extend().Tighter("add", "twice<int>").Build()
                .Reads("1 + 1 * 2", "int", "(twice<int> (add 1 1))");
        }

        [TestMethod]
        public void DynamicTerminalsReadTheContext()
        {
            Grammar grammar = Arithmetics()
                .Rule("bool_and", Sequence(Reference("bools"), Literal("and"), Reference("bools")))
                .Rule("int_var", Dynamic("int", "int variable"))
                .Rule("bool_var", Dynamic("bool", "bool variable"))
                .Group("int", "int_var")
                .Group("bools", "bool", "bool_var", "bool_and")
                .Group("any", "int", "bools")
                .Tighter("arithmetics_2", "arithmetics_1")
                .Build();

            Scope scope = new();
            scope.Variables["atk"] = "int";
            scope.Variables["adv"] = "bool";

            grammar.Reads("atk + 5", "any", "(add atk 5)", scope);
            grammar.Reads("adv and true", "any", "(bool_and adv true)", scope);
            grammar.Fails("adv + 5", "any", scope);
            grammar.Fails("atkx + 5", "any", scope);
            grammar.Fails("atk + 5", "any"); // no context — no variables

            scope.Variables["atkx"] = "int";
            grammar.Reads("atkx + 5", "any", "(add atkx 5)", scope);
        }

        [TestMethod]
        public void SubstringsPointIntoTheInput()
        {
            const string input = "  12 + d20";
            SyntaxNode add = Arithmetics().Build().Tree(input, "int");

            Assert.AreSame(input, add.Text.Source);
            Assert.AreEqual("12 + d20", add.Text.ToString());
            Assert.AreEqual(2, add.Position);
            Assert.AreEqual("d20", add[2].Text.ToString());
            Assert.AreEqual(7, add[2].Position);
        }

        /// <summary>«if c then x else y» с висячим else: x не может быть «if» без else — else достаётся ближнему if.</summary>
        private static GrammarBuilder IfElse(Pattern thenBranch) =>
            new GrammarBuilder()
                .Rule("bool", Literal("true", "false"))
                .Rule("if", Sequence(Literal("if"), Reference("bool"), Literal("then"), Reference("value")))
                .Rule("if_else", Sequence(Literal("if"), Reference("bool"), Literal("then"), thenBranch,
                    Literal("else"), Reference("value")))
                .Group("value", "bool", "conditional")
                .Group("conditional", "if", "if_else");

        [TestMethod]
        public void ExceptForbidsRulesInItsSlot()
        {
            const string input = "if true then if false then true else false";

            Assert.AreEqual(2, IfElse(Reference("value")).Build().IsAmbiguous(input, "value").Trees.Count);

            Grammar grammar = IfElse(Reference("value").Except("if")).Build();

            grammar.Reads(input, "value", "(if true (if_else false true false))");
            // the forbidden rule is only excluded from its slot: the else branch takes it
            grammar.Reads("if true then true else if false then true", "value", "(if_else true true (if false true))");
        }

        [TestMethod]
        public void ExceptExpandsGroupsAndExplainsTheRejection()
        {
            Grammar grammar = IfElse(Reference("value").Except("conditional")).Build();

            RelationError error = grammar.FailsWith<RelationError>(
                "if true then if false then true else false else true", "value");

            StringAssert.Contains(error.Message, "'if_else' can't stand in this place of 'if_else' (Except(conditional))");
        }

        [TestMethod]
        public void ExceptChecksItsPlaceAndNames()
        {
            // inside a helper (Optional) there is no node of the rule to check
            Assert.ThrowsException<GrammarException>(() =>
                IfElse(Optional(Reference("value").Except("if"))).Build());
            // a terminal can't hold a rule node
            Assert.ThrowsException<GrammarException>(() =>
                IfElse(Literal("x").Except("if")).Build());
            Assert.ThrowsException<GrammarException>(() =>
                IfElse(Reference("value").Except("nothing")).Build());
        }
    }
}
