namespace Tests.Rendering
{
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
            new CommandLineRunner(new DiceCommand(new DiceCommandStrings(), output), output).Run(line);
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
            Block block = Run("roll 2d6 +").Single();

            CollectionAssert.AreEqual(new[] { Style.Error }, Styles(block, 80));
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
        public void EmptyLineDoesNothing()
        {
            Assert.AreEqual(0, Run("   ").Count);
        }
    }
}
