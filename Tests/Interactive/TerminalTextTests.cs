namespace Tests.Interactive
{
    using DiceRoll.Interactive;

    [TestClass]
    public class TerminalTextTests
    {
        private static ConsoleKey[] Keys(string text) =>
            TerminalText.Keys(text).Select(x => x.Key).ToArray();

        private static string Typed(string text) =>
            new(TerminalText.Keys(text).Select(x => x.KeyChar).ToArray());

        [TestMethod]
        public void TextIsTypedAsIs() =>
            Assert.AreEqual("2d6 + 3", Typed("2d6 + 3"));

        [TestMethod]
        public void LineBreaksAreEnter()
        {
            CollectionAssert.AreEqual(new[] { ConsoleKey.Enter }, Keys("\r"));
            CollectionAssert.AreEqual(new[] { ConsoleKey.Enter }, Keys("\n"));
            CollectionAssert.AreEqual(new[] { ConsoleKey.Enter }, Keys("\r\n"));
            CollectionAssert.AreEqual(new[] { ConsoleKey.Enter, ConsoleKey.Enter }, Keys("\n\n"));
        }

        [TestMethod]
        public void DeleteAndBackspaceCharactersAreBackspace() =>
            CollectionAssert.AreEqual(new[] { ConsoleKey.Backspace, ConsoleKey.Backspace }, Keys("\u007f\b"));

        [TestMethod]
        public void TabCharacterIsTab() =>
            CollectionAssert.AreEqual(new[] { ConsoleKey.Tab }, Keys("\t"));

        [TestMethod]
        public void CursorSequencesAreArrows()
        {
            CollectionAssert.AreEqual(
                new[] { ConsoleKey.UpArrow, ConsoleKey.DownArrow, ConsoleKey.RightArrow, ConsoleKey.LeftArrow },
                Keys("\u001b[A\u001b[B\u001b[C\u001b[D"));

            CollectionAssert.AreEqual(new[] { ConsoleKey.UpArrow, ConsoleKey.LeftArrow }, Keys("\u001bOA\u001bOD"));
        }

        [TestMethod]
        public void NumberedSequencesAreTheirKeys() =>
            CollectionAssert.AreEqual(new[] { ConsoleKey.Delete, ConsoleKey.PageUp }, Keys("\u001b[3~\u001b[5~"));

        [TestMethod]
        public void UnknownSequencesTypeNothing() =>
            Assert.AreEqual("ab", Typed("a\u001b[1;5Db\u001b[200~"));

        [TestMethod]
        public void LoneEscapeIsEscape() =>
            CollectionAssert.AreEqual(new[] { ConsoleKey.Escape }, Keys("\u001b"));

        [TestMethod]
        public void CutSequenceTypesNothing() =>
            Assert.AreEqual("", Typed("\u001b[1;5"));

        [TestMethod]
        public void OtherControlCharactersAreSkipped() =>
            Assert.AreEqual("ab", Typed("a\u0003\u0000b"));
    }
}
