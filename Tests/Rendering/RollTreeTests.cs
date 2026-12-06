namespace Tests.Rendering
{
    using DiceRoll.Localization;
    using DiceRoll.Rendering;

    /// <summary>
    /// Дерево броска: составное значение — «сумма (запись = [элементы])», в строке родителя — только сумма, ветки
    /// разворачиваются до листьев. Чтобы вывод был постоянным, кости — d1 и константы.
    /// </summary>
    [TestClass]
    public class RollTreeTests
    {
        private sealed class CollectedOutput : BlockOutput
        {
            public List<Block> Blocks { get; } = new();

            public override void Write(Block block) =>
                Blocks.Add(block);
        }

        /// <summary>Строки дерева без заголовка с вводом.</summary>
        private static string[] Tree(string expression)
        {
            CollectedOutput output = new();
            new CommandLineRunner(new DiceCommand(EnglishLocale.Instance.Strings, output), output)
                .Run($"roll \"{expression}\" --tree");

            return output.Blocks.Single().Layout(200).Select(x => x.ToString().TrimEnd()).Skip(1).ToArray();
        }

        private static void AssertTree(string expression, params string[] expected) =>
            CollectionAssert.AreEqual(expected, Tree(expression), string.Join(Environment.NewLine, Tree(expression)));

        [TestMethod]
        public void DiceShowTheSumAndEachDie() =>
            AssertTree("3d1",
                "* 3 (3d1 = [1, 1, 1])",
                "├─* d1 = 1",
                "├─* d1 = 1",
                "└─* d1 = 1");

        [TestMethod]
        public void CompositeInsideOperatorIsItsSum() =>
            AssertTree("2d1 >= 2",
                "* true (2 >= 2)",
                "├─* 2 (2d1 = [1, 1])",
                "│ ├─* d1 = 1",
                "│ └─* d1 = 1",
                "└─* 2");

        [TestMethod]
        public void RepetitionShowsEachCopyToTheLeavesAndTheCount() =>
            AssertTree("(d1 + 1):2",
                "* 4 ((d1 + 1):2 = [2, 2])",
                "├─* 2 (1 + 1)",
                "│ ├─* d1 = 1",
                "│ └─* 1",
                "├─* 2 (1 + 1)",
                "│ ├─* d1 = 1",
                "│ └─* 1",
                "└─* 2");

        [TestMethod]
        public void SelectionShowsKeptValuesAndItsSourceInBranches() =>
            AssertTree("[3, 1, 2] highest 2",
                "* 5 ([3, 1, 2] highest 2 = [3, 2])",
                "├─* [3, 1, 2] [3, 1, 2]",
                "│ ├─* 3",
                "│ ├─* 1",
                "│ └─* 2",
                "└─* 2");

        [TestMethod]
        public void SingleKeptValueIsNotRepeated() =>
            AssertTree("[3, 1, 2] highest 2 lowest",
                "* 2 ([3, 1, 2] highest 2 lowest)",
                "└─* 5 ([3, 1, 2] highest 2 = [3, 2])",
                "  ├─* [3, 1, 2] [3, 1, 2]",
                "  │ ├─* 3",
                "  │ ├─* 1",
                "  │ └─* 2",
                "  └─* 2");

        [TestMethod]
        public void SumIsComposite() =>
            AssertTree("[1, 2] sum",
                "* 3 ([1, 2] sum = [1, 2])",
                "└─* [1, 2] [1, 2]",
                "  ├─* 1",
                "  └─* 2");

        /// <summary>Элемент, приведённый к типу списка (сравнение как условие), разбирается в своей ветке.</summary>
        [TestMethod]
        public void ConvertedListElementsKeepTheirSubtree() =>
            AssertTree("[1 > 0, false, 1 > 0 ? 3]",
                "* [1 > 0, false, 1 > 0 ? 3] [true, false, true]",
                "├─* true (1 > 0)",
                "│ ├─* 1",
                "│ └─* 0",
                "├─* false",
                "└─* true (true ? 3)",
                "  ├─* true (1 > 0)",
                "  │ ├─* 1",
                "  │ └─* 0",
                "  └─* 3");

        [TestMethod]
        public void NestedSequencesUnfoldToTheLeaves() =>
            AssertTree("[[1, 2], 2d1]",
                "* [[1, 2], 2d1] [[1, 2], [1, 1]]",
                "├─* [1, 2] [1, 2]",
                "│ ├─* 1",
                "│ └─* 2",
                "└─* 2 (2d1 = [1, 1])",
                "  ├─* d1 = 1",
                "  └─* d1 = 1");

        /// <summary>Копии повтора строятся заново, а не перебрасываются: у каждой свой бросок.</summary>
        [TestMethod]
        public void RepetitionCopiesAreRolledIndependently()
        {
            string[] dice = Tree("d6:30").Where(x => x.Contains("d6 = ")).ToArray();

            Assert.AreEqual(30, dice.Length);
            Assert.IsTrue(dice.Distinct().Count() > 1, string.Join(", ", dice));
        }
    }
}
