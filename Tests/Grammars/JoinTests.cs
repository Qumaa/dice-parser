namespace Tests.Grammars
{
    using DiceRoll.Parsing.Expressions;
    using DiceRoll.Parsing.Grammars;
    using static DiceRoll.Parsing.Grammars.Pattern;

    [TestClass]
    public class JoinTests
    {
        private static Grammar Joined(Pattern join) =>
            new GrammarBuilder()
                .Rule("pair", Sequence(Literal("ab"), join, Literal("cd")))
                .Build();

        private static Grammar Default() =>
            new GrammarBuilder()
                .Rule("pair", Sequence(Literal("ab"), Literal("cd")))
                .Build();

        private static bool Reads(Grammar grammar, string input) =>
            grammar.Parse(input, "pair") is DefiniteResult;

        [TestMethod]
        public void DefaultAllowsSpacesButNotTwoWordsTouching()
        {
            Assert.IsTrue(Reads(Default(), "ab cd"));
            Assert.IsFalse(Reads(Default(), "abcd"));
        }

        [TestMethod]
        public void ForceGlueForbidsSpaces()
        {
            Assert.IsTrue(Reads(Joined(ForceGlue()), "abcd"));
            Assert.IsFalse(Reads(Joined(ForceGlue()), "ab cd"));
        }

        [TestMethod]
        public void AllowGlueTakesBoth()
        {
            Assert.IsTrue(Reads(Joined(AllowGlue()), "abcd"));
            Assert.IsTrue(Reads(Joined(AllowGlue()), "ab   cd"));
        }

        [TestMethod]
        public void ForceSpaceNeedsSpace()
        {
            Assert.IsTrue(Reads(Joined(ForceSpace()), "ab cd"));
            Assert.IsFalse(Reads(Joined(ForceSpace()), "abcd"));
        }

        [TestMethod]
        public void MarkerAtTheEdgeIsAGrammarError()
        {
            GrammarException exception = Assert.ThrowsException<GrammarException>(() =>
                new GrammarBuilder().Rule("pair", Sequence(Literal("ab"), ForceSpace())).Build());

            StringAssert.Contains(exception.Message, "ForceSpace() at the end");
        }

        private static string[] Spellings(string input) =>
            DiceLanguage.Default.Grammar.Expect(input, input.Length, DiceLanguage.Start)
                .SelectMany(x => x.Completions)
                .ToArray();

        [TestMethod]
        public void RightAfterTextOnlyWhatMayTouchIt()
        {
            string[] glued = Spellings("d20 > 15");

            // a die glues to its count, a symbol may touch a number, a word may not
            CollectionAssert.Contains(glued, "d");
            CollectionAssert.Contains(glued, "?");
            CollectionAssert.DoesNotContain(glued, "max");
            CollectionAssert.DoesNotContain(glued, "and");
        }

        [TestMethod]
        public void AfterSpaceNoGluedParts()
        {
            string[] spaced = Spellings("d20 > 15 ");

            CollectionAssert.DoesNotContain(spaced, "d");
            CollectionAssert.Contains(spaced, "max");
            CollectionAssert.Contains(spaced, "?");
        }

        [TestMethod]
        public void NumberCanNotTouchAWord()
        {
            IReadOnlyList<ExpectedToken> afterWord = DiceLanguage.Default.Grammar.Expect("4d6 h", 5, DiceLanguage.Start);

            Assert.IsFalse(afterWord.Any(x => x.WantedBy.Contains("uscalar")));
        }
    }
}
