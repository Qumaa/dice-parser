namespace Tests.Rendering
{
    using DiceRoll.Rendering;

    [TestClass]
    public class RenderingTests
    {
        private static string[] Text(Block block, int width) =>
            block.Layout(width).Select(x => x.ToString()).ToArray();

        [TestMethod]
        public void TextWrapsOnSpaces()
        {
            CollectionAssert.AreEqual(
                new[] { "one two ", "three" },
                Text(TextBlock.Plain("one two three"), 8));
        }

        [TestMethod]
        public void LongWordIsCut()
        {
            CollectionAssert.AreEqual(
                new[] { "abcd", "efgh", "ij" },
                Text(TextBlock.Plain("abcdefghij"), 4));
        }

        [TestMethod]
        public void WrapKeepsStylesOfSpans()
        {
            IReadOnlyList<Line> lines = new TextBlock(
                Span.Plain("value: "),
                new Span("42", Style.Value)).Layout(80);

            Assert.AreEqual(1, lines.Count);
            CollectionAssert.AreEqual(
                new[] { Style.Plain, Style.Value },
                lines[0].Spans.Select(x => x.Style).ToArray());
        }

        [TestMethod]
        public void PreformattedKeepsLinesAndAlignment()
        {
            CollectionAssert.AreEqual(
                new[] { "  2d6 +", "       ^" },
                Text(new PreformattedBlock("  2d6 +\r\n       ^", Style.Error), 80));
        }

        [TestMethod]
        public void EmptyTextIsOneEmptyLine()
        {
            CollectionAssert.AreEqual(new[] { "" }, Text(TextBlock.Plain(""), 10));
        }

        [TestMethod]
        public void TreeDrawsBranches()
        {
            PlotNode tree = new("root", new[]
            {
                new PlotNode("a", new[] { new PlotNode("a1") }),
                new PlotNode("b")
            });

            CollectionAssert.AreEqual(
                new[]
                {
                    "* root",
                    "├─* a",
                    "│ └─* a1",
                    "└─* b"
                },
                Text(new TreeBlock(tree), 80));
        }

        [TestMethod]
        public void WrappedTreeLineContinuesUnderItsText()
        {
            PlotNode tree = new("root", new[]
            {
                new PlotNode("aaaa bbbb cccc", new[] { new PlotNode("child") }),
                new PlotNode("dddd eeee ffff")
            });

            CollectionAssert.AreEqual(
                new[]
                {
                    "* root",
                    "├─* aaaa bbbb ",
                    "│ │ cccc",
                    "│ └─* child",
                    "└─* dddd eeee ",
                    "    ffff"
                },
                Text(new TreeBlock(tree), 14));
        }

        [TestMethod]
        public void MaxWidthLimitsOnlyWhenNarrower()
        {
            Block rule = new MaxWidthBlock(new RuleBlock('=', Style.Muted), 5);

            Assert.AreEqual("=====", Text(rule, 80).Single());
            Assert.AreEqual("===", Text(rule, 3).Single());
        }

        [TestMethod]
        public void StackRelayoutsOnEveryWidth()
        {
            Block block = new StackBlock(TextBlock.Plain("one two"), new RuleBlock('-', Style.Muted));

            CollectionAssert.AreEqual(new[] { "one two", "----------" }, Text(block, 10));
            CollectionAssert.AreEqual(new[] { "one ", "two", "----" }, Text(block, 4));
        }
    }
}
