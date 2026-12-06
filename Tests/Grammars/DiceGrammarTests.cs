namespace Tests.Grammars
{
    using DiceRoll.Parsing.Expressions;
    using DiceRoll.Parsing.Grammars;

    /// <summary>Случаи из TokensTable, прочитанные новой грамматикой (только разбор, без обработчиков).</summary>
    [TestClass]
    public class DiceGrammarTests
    {
        private static readonly Grammar Dice = DiceLanguage.Default.Grammar;

        [DataTestMethod]
        [DataRow("15", "15")]
        [DataRow("true", "true")]
        [DataRow("FALSE", "FALSE")]
        [DataRow("d8", "(die 8)")]
        [DataRow("D8", "(die 8)")]
        [DataRow("2d6", "(dice 2 6)")]
        [DataRow("-4", "(scalar 4)")]
        [DataRow("[1, 2d4, 3]", "(sequence<int> {1 (dice 2 4) 3})")]
        [DataRow("[ d4 + 1 ]", "(sequence<int> {(add (die 4) 1)})")]
        public void Operands(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [TestMethod]
        public void DieDefaultCountIsSynthetic()
        {
            SyntaxNode implicitCount = Dice.Tree("d20", "int");
            SyntaxNode explicitCount = Dice.Tree("1d20", "int");

            Assert.IsTrue(implicitCount[0].IsSynthetic);
            Assert.AreEqual("1", implicitCount[0].Text.ToString());
            Assert.AreEqual(0, implicitCount[0].Length);
            Assert.AreEqual(implicitCount.ToString(), explicitCount.ToString());
            Assert.IsFalse(explicitCount[0].IsSynthetic);
        }

        [DataTestMethod]
        [DataRow("2 d6")]
        [DataRow("2d 6")]
        [DataRow("d 6")]
        [DataRow("d4dd4")]
        [DataRow("- -")]
        [DataRow("[]")]
        [DataRow("[1,]")]
        public void MalformedOperands(string input) =>
            Dice.Fails(input, "expr");

        [DataTestMethod]
        [DataRow("d4 + 1", "(add (die 4) 1)")]
        [DataRow("d4 - 1", "(subtract (die 4) 1)")]
        [DataRow("d4 * 3", "(multiply (die 4) 3)")]
        [DataRow("d4 / 3", "(divide_down (die 4) 3)")]
        [DataRow("d4 // 3", "(divide_up (die 4) 3)")]
        [DataRow("- 1", "(negate 1)")]
        [DataRow("- d4", "(negate (die 4))")]
        [DataRow("d4 > 3", "(greater (die 4) 3)")]
        [DataRow("d4 >= 3", "(greater_or_equal (die 4) 3)")]
        [DataRow("d4 < 3", "(less (die 4) 3)")]
        [DataRow("d4 <= 3", "(less_or_equal (die 4) 3)")]
        [DataRow("d4 = 3", "(equal<int> (die 4) 3)")]
        [DataRow("d4 == 3", "(equal<int> (die 4) 3)")]
        [DataRow("d4 != 3", "(not_equal<int> (die 4) 3)")]
        [DataRow("d4 =/= 3", "(not_equal<int> (die 4) 3)")]
        [DataRow("false = true", "(equal<bool> false true)")]
        [DataRow("false == true", "(equal<bool> false true)")]
        [DataRow("false != true", "(not_equal<bool> false true)")]
        [DataRow("false =/= true", "(not_equal<bool> false true)")]
        [DataRow("false & true", "(and false true)")]
        [DataRow("false && true", "(and false true)")]
        [DataRow("false and true", "(and false true)")]
        [DataRow("false | true", "(or false true)")]
        [DataRow("false || true", "(or false true)")]
        [DataRow("false or true", "(or false true)")]
        [DataRow("! false", "(not false)")]
        [DataRow("!false", "(not false)")]
        [DataRow("not false", "(not false)")]
        [DataRow("d20 >= 10 ? 5", "(when_true<int> (greater_or_equal (die 20) 10) 5)")]
        public void SimpleOperators(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("d6:3", "(times<colon> (die 6) 3)")]
        [DataRow("d6 times 3", "(times<word> (die 6) 3)")]
        [DataRow("1..6", "(range<dots> 1 6)")]
        [DataRow("1 through 6", "(range<word> 1 6)")]
        [DataRow("[1, 2, 3] s", "(sum (sequence<int> {1 2 3}))")]
        [DataRow("2d20 sum", "(sum (dice 2 20))")]
        [DataRow("2d20 summation", "(sum (dice 2 20))")]
        [DataRow("2d20 total", "(sum (dice 2 20))")]
        [DataRow("2d20 h", "(highest (dice 2 20))")]
        [DataRow("2d20 highest", "(highest (dice 2 20))")]
        [DataRow("2d20 l", "(lowest (dice 2 20))")]
        [DataRow("2d20 lowest", "(lowest (dice 2 20))")]
        [DataRow("(d6:3) total", "(sum (paren<seq<int>> (times<colon> (die 6) 3)))")]
        // sequence producers bind tighter than aggregates
        [DataRow("d6:3 sum", "(sum (times<colon> (die 6) 3))")]
        [DataRow("d6:2d6 sum", "(sum (times<colon> (die 6) (dice 2 6)))")]
        [DataRow("2d6 sum:3", "(times<colon> (sum (dice 2 6)) 3)")]
        [DataRow("1..3 highest", "(highest (range<dots> 1 3))")]
        [DataRow("d6:3 highest 2", "(highest_n (times<colon> (die 6) 3) 2)")]
        public void SequenceOperators(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        /// <summary>todo из TokensTable: «4d6 highest 3» — перегрузка того же оператора с ещё одним аргументом.</summary>
        [DataTestMethod]
        [DataRow("4d6 highest 3", "(highest_n (dice 4 6) 3)")]
        [DataRow("4d6 h 3", "(highest_n (dice 4 6) 3)")]
        [DataRow("4d6 lowest 3", "(lowest_n (dice 4 6) 3)")]
        [DataRow("4d6 l 1", "(lowest_n (dice 4 6) 1)")]
        [DataRow("4d6 highest 3 sum", "(sum (highest_n (dice 4 6) 3))")]
        [DataRow("4d6 highest + 1", "(add (highest (dice 4 6)) 1)")]
        [DataRow("4d6 highest 3 highest", "(highest (highest_n (dice 4 6) 3))")]
        public void InfixAndPostfixOverloads(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [TestMethod]
        public void OverloadResultTypeIsChosenByContext()
        {
            // both forms of highest keep values, a sequence of them and their sum: a number and a sequence at once
            Dice.Reads("4d6 highest", "int", "(highest (dice 4 6))");
            Dice.Reads("4d6 highest", "seq<int>", "(highest (dice 4 6))");
            Dice.Reads("4d6 highest 2", "seq<int>", "(highest_n (dice 4 6) 2)");
            Dice.Reads("4d6 highest 2", "int", "(highest_n (dice 4 6) 2)");
            // the sum of the kept values: numeric operators take a selection without "sum"
            Dice.Reads("4d6 highest 3 + 2", "expr", "(add (highest_n (dice 4 6) 3) 2)");
            Dice.Reads("4d6 lowest 3 >= 10", "expr", "(greater_or_equal (lowest_n (dice 4 6) 3) 10)");
            // a single die is a number only: nothing to select from
            Dice.Fails("d20 highest", "expr");
            Dice.Fails("1d20 lowest 1", "expr");
        }

        [DataTestMethod]
        [DataRow("1 + 2 * 3", "(add 1 (multiply 2 3))")]
        [DataRow("1 * 2 + 3", "(add (multiply 1 2) 3)")]
        [DataRow("(1 + 2) * 3", "(multiply (paren<int> (add 1 2)) 3)")]
        [DataRow("1 - 2 - 3", "(subtract (subtract 1 2) 3)")]
        [DataRow("1 - 2 + 3", "(add (subtract 1 2) 3)")]
        [DataRow("8 / 4 // 2", "(divide_up (divide_down 8 4) 2)")]
        [DataRow("- 1 * 2", "(multiply (negate 1) 2)")]
        [DataRow("-1 * 2", "(multiply (scalar 1) 2)")]
        [DataRow("1 - -1", "(subtract 1 (scalar 1))")]
        [DataRow("1 - - 1", "(subtract 1 (negate 1))")]
        [DataRow("1 + 2 > 3 * 4", "(greater (add 1 2) (multiply 3 4))")]
        [DataRow("1 < 2 = true", "(equal<bool> (less 1 2) true)")]
        [DataRow("not true and false", "(and (not true) false)")]
        [DataRow("true or false and true", "(and (or true false) true)")]
        [DataRow("d20 + 2 >= 15 and d6 = 6 ? 2d6 + 3",
            "(when_true<int> (and (greater_or_equal (add (die 20) 2) 15) (equal<int> (die 6) 6)) (add (dice 2 6) 3))")]
        public void Precedence(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("true ? 1 : 2", "(when_true_false<int> true 1 2)")]
        [DataRow("d20 >= 10 ? 2d6 + 3 : 0", "(when_true_false<int> (greater_or_equal (die 20) 10) (add (dice 2 6) 3) 0)")]
        [DataRow("true ? 1 : 2 + 3", "(when_true_false<int> true 1 (add 2 3))")]
        [DataRow("true ? false ? 1 : 2 : 3", "(when_true_false<int> true (when_true_false<int> false 1 2) 3)")]
        [DataRow("true ? 1 : false ? 2 : 3", "(when_true_false<int> true 1 (when_true_false<int> false 2 3))")]
        [DataRow("(true ? 1 : 2):3", "(times<colon> (paren<int> (when_true_false<int> true 1 2)) 3)")]
        public void Ternary(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("true ? false : true", "(when_true_false<bool> true false true)")]
        [DataRow("true ? [1, 2] : 2d6:3", "(when_true_false<seq<int>> true (sequence<int> {1 2}) (times<colon> (dice 2 6) 3))")]
        [DataRow("d20 > 10 ? 1 < 2 : false and true", "(when_true_false<bool> (greater (die 20) 10) (less 1 2) (and false true))")]
        // a die is both a number and a sequence: the int overload is listed first, so it's preferred
        [DataRow("true ? d6 : 2d6", "(when_true_false<int> true (die 6) (dice 2 6))")]
        public void TernaryBranchesShareTheType(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("true ? 1 : false")]
        [DataRow("true ? [1] : 2")]
        [DataRow("true ? false : 1 < 2 ? 3 : true")]
        public void TernaryBranchesOfDifferentTypes(string input) =>
            Dice.Fails(input, "expr");

        [TestMethod]
        public void TernaryResultKeepsTheBranchType()
        {
            Dice.Reads("(true ? 1 : 2) + 3", "expr", "(add (paren<int> (when_true_false<int> true 1 2)) 3)");
            Dice.Reads("(true ? true : false) and false", "expr",
                "(and (paren<bool> (when_true_false<bool> true true false)) false)");
            Dice.Fails("(true ? 1 : 2) and false", "expr");
        }

        /// <summary>«condition ? value» без else для условий и последовательностей: false и пустая последовательность.</summary>
        [DataTestMethod]
        [DataRow("true ? false", "(when_true<bool> true false)")]
        [DataRow("(d20 > 10 ? 4d6) highest", "(highest (paren<seq<int>> (when_true<seq<int>> (greater (die 20) 10) (dice 4 6))))")]
        [DataRow("(true ? [1, 2]) sum", "(sum (paren<seq<int>> (when_true<seq<int>> true (sequence<int> {1 2}))))")]
        // the ternary, not a repetition in the branch without a fallback
        [DataRow("true ? 1 : 2", "(when_true_false<int> true 1 2)")]
        public void ConditionalWithoutFallbackKeepsTheBranchType(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        /// <summary>Условное значение не может быть условием другого: «(true ? false) ? 1» — только со скобками.</summary>
        [TestMethod]
        public void ConditionalsNestToTheRight()
        {
            Dice.Reads("true ? false ? 1", "expr", "(when_true<int> true (when_true<int> false 1))");
            Dice.Reads("(true ? false) ? 1", "expr", "(when_true<int> (paren<bool> (when_true<bool> true false)) 1)");
        }

        /// <summary>«condition ? value» — Conditional: читается и как число, и как условие.</summary>
        [TestMethod]
        public void ConditionalIsBothNumberAndBool()
        {
            Dice.Reads("(false ? d4) + 3", "expr", "(add (paren<int> (when_true<int> false (die 4))) 3)");
            Dice.Reads("(d20 > 15 ? d8) and true", "expr",
                "(and (paren<bool> (when_true<int> (greater (die 20) 15) (die 8))) true)");
            Dice.Reads("d20 > 15 ? d8", "int", "(when_true<int> (greater (die 20) 15) (die 8))");
            Dice.Reads("d20 > 15 ? d8", "bool", "(when_true<int> (greater (die 20) 15) (die 8))");
            Dice.Reads("d20 > 15 ? d8", "expr", "(when_true<int> (greater (die 20) 15) (die 8))");
        }

        /// <summary>Первый ':' после '?' — его else: «a ? b ? 1 : 2» — это «a ? (b ? 1 : 2)».</summary>
        [DataTestMethod]
        [DataRow("true ? false ? 1 : 2", "(when_true<int> true (when_true_false<int> false 1 2))")]
        [DataRow("true ? false ? true : false", "(when_true<bool> true (when_true_false<bool> false true false))")]
        [DataRow("true ? false ? 1 : 2 : 3", "(when_true_false<int> true (when_true_false<int> false 1 2) 3)")]
        [DataRow("true ? (false ? 1) : 2", "(when_true_false<int> true (paren<int> (when_true<int> false 1)) 2)")]
        public void DanglingElseBelongsToTheNearestCondition(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        /// <summary>
        /// ':' повтора пишется слитно, но и слитный ':' после значения условия — это else: повтор в ветке «то»
        /// нужно взять в скобки. В ветке else и в словесной записи повтор не спорит с условием.
        /// </summary>
        [DataTestMethod]
        [DataRow("true?1:2", "(when_true_false<int> true 1 2)")]
        [DataRow("true ? 1:2", "(when_true_false<int> true 1 2)")]
        [DataRow("true ? (1:2)", "(when_true<int> true (paren<int> (times<colon> 1 2)))")]
        [DataRow("true ? (1:2) : 3", "(when_true_false<int> true (paren<int> (times<colon> 1 2)) 3)")]
        [DataRow("true ? 1 : 2:3", "(when_true_false<int> true 1 (times<colon> 2 3))")]
        [DataRow("true ? d6 times 3", "(when_true<int> true (times<word> (die 6) 3))")]
        [DataRow("true ? d6 times 3 : 1", "(when_true_false<int> true (times<word> (die 6) 3) 1)")]
        public void ColonOfRepetitionInsideConditional(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [TestMethod]
        public void RepetitionWithoutBracketsBeforeElseIsRejected()
        {
            RelationError error = Dice.FailsWith<RelationError>("true ? 1:2 : 3", "expr");

            StringAssert.Contains(error.Message, "(Except(when_true, times<colon>))");
            Dice.Fails("(true ? 1:2) and false", "expr");
        }

        [DataTestMethod]
        [DataRow("d6 : 3")]
        [DataRow("d6: 3")]
        [DataRow("d6 :3")]
        public void ColonOfRepetitionIsGlued(string input) =>
            Dice.Fails(input, "expr");

        [DataTestMethod]
        [DataRow("4\t*\n5 +  6", "(add (multiply 4 5) 6)")]
        [DataRow("  4*5+6  ", "(add (multiply 4 5) 6)")]
        [DataRow("( 1 )", "(paren<int> 1)")]
        public void Whitespace(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("true + 1")]
        [DataRow("1 and true")]
        [DataRow("[1] + 1")]
        [DataRow("!1")]
        [DataRow("5 sum")]
        public void TypeMismatches(string input) =>
            Dice.Fails(input, "expr");

        [DataTestMethod]
        [DataRow("trueandfalse")]
        [DataRow("nottrue")]
        public void WordsMustBeSeparated(string input) =>
            Dice.Fails(input, "expr");

        /// <summary>Агрегат может стоять вплотную к последовательности слева — и только к ней, и только слева.</summary>
        [DataTestMethod]
        [DataRow("2d20highest", "(highest (dice 2 20))")]
        [DataRow("2d20h", "(highest (dice 2 20))")]
        [DataRow("4d6highest 3", "(highest_n (dice 4 6) 3)")]
        [DataRow("4d6l 1", "(lowest_n (dice 4 6) 1)")]
        [DataRow("4d6sum", "(sum (dice 4 6))")]
        [DataRow("4d6max", "(max<seq<int>> (dice 4 6))")]
        [DataRow("1..6min", "(min<seq<int>> (range<dots> 1 6))")]
        [DataRow("[1, 2]total", "(sum (sequence<int> {1 2}))")]
        [DataRow("d6:3highest 2", "(highest_n (times<colon> (die 6) 3) 2)")]
        [DataRow("4d6highest 3lowest", "(lowest (highest_n (dice 4 6) 3))")]
        public void AggregatorMayTouchTheSequence(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("4d6 highest3")]
        [DataRow("4d6h3")]
        // a single die is a number: max<int> takes no glue
        [DataRow("d6max")]
        [DataRow("4d6 sum max5")]
        public void AggregatorGlueIsOnlyOnTheLeftOfASequence(string input) =>
            Dice.Fails(input, "expr");

        [DataTestMethod]
        [DataRow("1 .. 6")]
        [DataRow("1.. 6")]
        [DataRow("1 ..6")]
        [DataRow("1through6")]
        public void RangeDotsAreGluedAndTheWordIsSpaced(string input) =>
            Dice.Fails(input, "expr");

        /// <summary>
        /// Тип списка — первый тип, к которому сводятся все элементы: int, bool, seq&lt;int&gt;, seq&lt;bool&gt;.
        /// «c ? v» — и число, и условие, composite — и число, и последовательность: побеждает число.
        /// </summary>
        [DataTestMethod]
        [DataRow("[true, false]", "(sequence<bool> {true false})")]
        [DataRow("[d20 > 10, false]", "(sequence<bool> {(greater (die 20) 10) false})")]
        [DataRow("[10, d20 > 10 ? 5]", "(sequence<int> {10 (when_true<int> (greater (die 20) 10) 5)})")]
        [DataRow("[false, d20 > 10 ? 5]", "(sequence<bool> {false (when_true<int> (greater (die 20) 10) 5)})")]
        [DataRow("[4d6, 2d6]", "(sequence<int> {(dice 4 6) (dice 2 6)})")]
        [DataRow("[4d6, [1, 2]]", "(sequence<seq<int>> {(dice 4 6) (sequence<int> {1 2})})")]
        [DataRow("[1..3, d6:2]", "(sequence<seq<int>> {(range<dots> 1 3) (times<colon> (die 6) 2)})")]
        [DataRow("[[true], [false, true]]", "(sequence<seq<bool>> {(sequence<bool> {true}) (sequence<bool> {false true})})")]
        [DataRow("([true])", "(paren<seq<bool>> (sequence<bool> {true}))")]
        public void ListTypeIsTheFirstTypeOfAllElements(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [DataTestMethod]
        [DataRow("[1, 2]", "seq<int>")]
        [DataRow("[true]", "seq<bool>")]
        [DataRow("[[1], [2]]", "seq<seq<int>>")]
        [DataRow("[[true]]", "seq<seq<bool>>")]
        public void EverySequenceTypeIsAType(string input, string type) =>
            Assert.IsNotNull(Dice.Tree(input, type));

        [DataTestMethod]
        // no type fits all elements
        [DataRow("[1, [2]]")]
        [DataRow("[[1], [true]]")]
        [DataRow("[[1], true]")]
        // two levels of nesting
        [DataRow("[[[1]]]")]
        // only sequences of numbers have operators so far
        [DataRow("[true] sum")]
        [DataRow("[true, false] highest 1")]
        [DataRow("[[1], [2]] highest")]
        public void ListElementsShareOneTypeOfAtMostTwoLevels(string input) =>
            Dice.Fails(input, "expr");

        [DataTestMethod]
        [DataRow("true ? [true] : [false, true]",
            "(when_true_false<seq<bool>> true (sequence<bool> {true}) (sequence<bool> {false true}))")]
        [DataRow("true ? [[1]]", "(when_true<seq<seq<int>>> true (sequence<seq<int>> {(sequence<int> {1})}))")]
        [DataRow("true ? [[true]] : [[false], [true]]",
            "(when_true_false<seq<seq<bool>>> true (sequence<seq<bool>> {(sequence<bool> {true})}) " +
            "(sequence<seq<bool>> {(sequence<bool> {false}) (sequence<bool> {true})}))")]
        public void ConditionalsTakeEverySequenceType(string input, string expected) =>
            Dice.Reads(input, "expr", expected);

        [TestMethod]
        public void DieIsBothNumberAndSequence()
        {
            Dice.Reads("2d6", "int", "(dice 2 6)");
            Dice.Reads("2d6", "seq<int>", "(dice 2 6)");
            Dice.Reads("2d6", "expr", "(dice 2 6)");
            Dice.Reads("(2d6)", "expr", "(paren<int> (dice 2 6))");
            Dice.Reads("(2d6) highest", "expr", "(highest (paren<seq<int>> (dice 2 6)))");
        }

        [TestMethod]
        public void SyntaxErrorPointsAtTheProblem()
        {
            SyntaxError error = Dice.FailsWith<SyntaxError>("1 + ", "expr");

            Assert.AreEqual(4, error.Position);
            Assert.AreEqual(1, error.ReadablePrefixEnd);
            CollectionAssert.Contains(
                error.Expected.Single(x => x.Description == "unsigned integer").WantedBy.ToArray(), "uscalar");
            CollectionAssert.Contains(error.Expected.Single(x => x.Description == "'d'").WantedBy.ToArray(), "die");
            StringAssert.Contains(error.Message, "Unexpected end of input at position 4");

            error = Dice.FailsWith<SyntaxError>("1 + 2 3", "expr");

            Assert.AreEqual(6, error.Position);
            Assert.AreEqual(5, error.ReadablePrefixEnd);
            CollectionAssert.Contains(error.Expected.Single(x => x.Description == "'+'").WantedBy.ToArray(), "add");
            StringAssert.Contains(error.Message, "'1 + 2' alone reads as 'expr', but '3' after it doesn't fit.");
            StringAssert.Contains(error.Message,
                "  1 + 2 3" + Environment.NewLine +
                "        ^");
        }

        [TestMethod]
        public void RelationErrorExplainsWhichRelationForbidsTheReading()
        {
            // '..' (range) binds tighter than '+', so "1 + 1..6" can only be "(1 + 1)..6" — which is forbidden,
            // and "1 + (1..6)" adds a sequence to a number
            RelationError error = Dice.FailsWith<RelationError>("1 + 1..6", "expr");
            RejectedReading reading = error.Readings.Single();

            Assert.AreEqual("(range<dots> (add 1 1) 6)", reading.Tree.ToString());
            Assert.AreEqual("range<dots>", reading.Parent.Name);
            Assert.AreEqual("1 + 1", reading.Child.Text.ToString());
            StringAssert.Contains(reading.Reason, "'range<dots>' binds tighter than 'add'");
            StringAssert.Contains(error.Message,
                "    1 + 1..6" + Environment.NewLine +
                "    ^^^^^");
        }

        [TestMethod]
        public void EmptyInput() =>
            Dice.FailsWith<EmptyInputError>("   ", "expr");
    }
}
