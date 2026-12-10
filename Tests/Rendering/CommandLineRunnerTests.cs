namespace Tests.Rendering
{
    using DiceRoll.Localization;
    using DiceRoll.Rendering;

    [TestClass]
    public class CommandLineRunnerTests
    {
        private sealed class CollectedOutput : BlockOutput
        {
            public List<Block> Blocks { get; } = new();

            public override void Write(Block block) =>
                Blocks.Add(block);
        }

        private static List<Block> Run(string line)
        {
            CollectedOutput output = new();
            new CommandLineRunner(new DiceCommand(EnglishLocale.Instance.Strings, output), output).Run(line);
            return output.Blocks;
        }

        private static string[] Text(Block block, int width) =>
            block.Layout(width).Select(x => x.ToString()).ToArray();

        private static Style[] Styles(Block block, int width) =>
            block.Layout(width).SelectMany(x => x.Spans).Select(x => x.Style).Distinct().ToArray();

        [TestMethod]
        public void RollPrintsOneResultPerTime()
        {
            Block block = Run("roll 2d6 -x 3").Single();

            string[] lines = Text(block, 80);
            Assert.AreEqual(3, lines.Length);
            Assert.IsTrue(lines.All(x => int.Parse(x) is >= 2 and <= 12), string.Join(", ", lines));
        }

        [TestMethod]
        public void AliasesWorkWithoutTheExecutableName()
        {
            StringAssert.StartsWith(Text(Run("r d6 -t").Single(), 80)[0], "Input: 'd6'");
        }

        [TestMethod]
        public void AnalyzeKeepsWithinMaxWidth()
        {
            Block block = Run("analyze 2d6 -w 30").Single();

            Assert.IsTrue(Text(block, 80).All(x => x.Length <= 30));
        }

        [TestMethod]
        public void AnalyzeRelayoutsForNarrowerWidth()
        {
            Block block = Run("analyze d4 -w 0").Single();

            Assert.AreEqual(60, Text(block, 60).Max(x => x.Length));
            Assert.AreEqual(40, Text(block, 40).Max(x => x.Length));
        }

        [TestMethod]
        public void WrongExpressionIsAnErrorBlock()
        {
            IReadOnlyList<Line> lines = Run("roll 2d6 +").Single().Layout(80);

            Assert.AreEqual("  2d6 +", lines[0].ToString());
            Assert.AreEqual("The expression ends too early.", lines[1].ToString());
            Assert.AreEqual(Style.Error, lines[1].Spans.Single().Style);
            Assert.AreEqual("Expected:", lines[2].ToString());
        }

        [TestMethod]
        public void ErrorOutputMarksTheWrongPart()
        {
            Line input = Run("roll 2d6 + * 3").Single().Layout(80)[0];

            Assert.AreEqual("* 3", input.Spans.Single(x => x.Style == Style.Error).Text);
        }

        [TestMethod]
        public void InvalidOptionIsReportedWithHelp()
        {
            List<Block> blocks = Run("roll d6 -x 99");

            Assert.AreEqual(2, blocks.Count);
            CollectionAssert.AreEqual(new[] { Style.Error }, Styles(blocks[0], 80));
            StringAssert.Contains(Text(blocks[0], 200)[0], "99");
            Assert.IsTrue(Text(blocks[1], 200).Any(x => x.Contains("--times")));
        }

        [TestMethod]
        public void HelpIsCapturedAsText()
        {
            Block block = Run("analyze --help").Single();

            Assert.IsTrue(Text(block, 200).Any(x => x.Contains("--max-width")));
        }

        [TestMethod]
        public void BooleansAreGrammarLiterals()
        {
            CollectionAssert.AreEqual(new[] { "true" }, Text(Run("roll true").Single(), 80));
            CollectionAssert.AreEqual(new[] { "false" }, Text(Run("roll not true").Single(), 80));

            string[] analysis = Text(Run("analyze d6 > 3 -w 40").Single(), 40);
            Assert.IsTrue(analysis.Any(x => x.Trim().StartsWith("true [") && x.Trim().EndsWith("] false")),
                string.Join("\n", analysis));
        }

        [TestMethod]
        public void EnglishLocaleFormatsNumbersWithDot()
        {
            System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;

            try
            {
                EnglishLocale.Instance.Apply();
                string[] analysis = Text(Run("analyze 2d6 -w 60").Single(), 60);

                Assert.IsTrue(analysis.Any(x => x.Contains("Deviation: 2.42")), string.Join("\n", analysis));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = previous;
                System.Globalization.CultureInfo.CurrentUICulture = previous;
            }
        }

        [TestMethod]
        public void EmptyLineDoesNothing()
        {
            Assert.AreEqual(0, Run("   ").Count);
        }
    }
}
