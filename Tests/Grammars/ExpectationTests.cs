namespace Tests.Grammars
{
    using DiceRoll.Parsing.Expressions;
    using DiceRoll.Parsing.Grammars;

    [TestClass]
    public class ExpectationTests
    {
        private static readonly Grammar Dice = DiceLanguage.Default.Grammar;

        private static IReadOnlyList<ExpectedToken> Expect(string input) =>
            Dice.Expect(input, input.Length, DiceLanguage.Start);

        private static string[] Spellings(IEnumerable<ExpectedToken> tokens) =>
            tokens.SelectMany(x => x.Completions).ToArray();

        [TestMethod]
        public void ConditionCanBeFollowedByIf()
        {
            IReadOnlyList<ExpectedToken> tokens = Expect("d20 > 15 ");

            ExpectedToken question = tokens.Single(x => x.Completions.Contains("?"));
            Assert.AreEqual(9, question.From);
            CollectionAssert.Contains(question.WantedBy.ToArray(), "when_true<int>");
        }

        [TestMethod]
        public void NextTokenRightAfterValueWithoutSpace()
        {
            CollectionAssert.Contains(Spellings(Expect("d20 > 15")), "?");
        }

        [TestMethod]
        public void StartListsOperandsWithNumberWithoutSpellings()
        {
            IReadOnlyList<ExpectedToken> tokens = Expect("");

            Assert.IsTrue(tokens.Any(x => !x.Terminal.IsLiteral && x.WantedBy.Contains("uscalar")));
            CollectionAssert.IsSubsetOf(new[] { "d", "(", "[", "true", "false", "-", "!", "not" }, Spellings(tokens));
            Assert.IsTrue(tokens.All(x => x.From == 0));
        }

        [TestMethod]
        public void StartedWordIsCompleted()
        {
            ExpectedToken sum = Expect("4d6 su").Single();

            Assert.AreEqual(4, sum.From);
            CollectionAssert.AreEqual(new[] { "sum", "summation" }, sum.Completions.ToArray());
        }

        [TestMethod]
        public void CompleteSpellingIsNotExtended()
        {
            string[] spellings = Spellings(Expect("4d6 s"));

            CollectionAssert.DoesNotContain(spellings, "sum");
            CollectionAssert.DoesNotContain(spellings, "summation");
            // what may follow the sum instead
            CollectionAssert.Contains(spellings, "+");
        }

        [TestMethod]
        public void LongerOperatorOfAnotherRuleIsOffered()
        {
            IReadOnlyList<ExpectedToken> tokens = Expect("d20 >");

            ExpectedToken greaterOrEqual = tokens.Single(x => x.Completions.Contains(">="));
            Assert.AreEqual(4, greaterOrEqual.From);
            Assert.IsFalse(tokens.Any(x => x.From == 4 && x.Completions.Contains(">")));
            // and the right side of '>' at the cursor
            Assert.IsTrue(tokens.Any(x => x.From == 5 && x.WantedBy.Contains("uscalar")));
        }

        [TestMethod]
        public void TextAfterPositionIsIgnored()
        {
            Assert.IsTrue(Dice.Expect("2d6 +", 3, DiceLanguage.Start).Any(x => x.Completions.Contains("+")));
        }

        [TestMethod]
        public void TokensAreInDeclarationOrder()
        {
            string[] spellings = Spellings(Expect("2d6 "));

            Assert.IsTrue(Array.IndexOf(spellings, "sum") < Array.IndexOf(spellings, "+"));
            Assert.IsTrue(Array.IndexOf(spellings, "+") < Array.IndexOf(spellings, ">="));
            // a number isn't a condition
            CollectionAssert.DoesNotContain(spellings, "?");
        }

        [TestMethod]
        public void ScanFindsTokensOfInvalidInput()
        {
            IReadOnlyList<LexicalToken> tokens = Dice.Scan("4d6 highest + ?? x 12");

            CollectionAssert.AreEqual(
                new[] { "4", "d", "6", "highest", "+", "?", "?", "12" },
                tokens.Select(x => "4d6 highest + ?? x 12".Substring(x.Start, x.Length)).ToArray());
            Assert.IsFalse(tokens[0].Terminal.IsLiteral);
            Assert.IsTrue(tokens[1].Terminal.IsLiteral);
        }
    }
}
