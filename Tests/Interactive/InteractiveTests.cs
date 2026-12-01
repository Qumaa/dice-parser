namespace Tests.Interactive
{
    using DiceRoll.Interactive;
    using DiceRoll.Rendering;

    [TestClass]
    public class InteractiveTests
    {
        private static string[] Text(IEnumerable<Line> lines) =>
            lines.Select(x => x.ToString()).ToArray();

        private static LineEditor Typed(string text)
        {
            LineEditor editor = new();
            foreach (char c in text)
                editor.Insert(c);
            return editor;
        }

        [TestMethod]
        public void EditorInsertsAtCursor()
        {
            LineEditor editor = Typed("rol 2d6");
            editor.Home();
            editor.WordRight();
            editor.Left();
            editor.Left();
            editor.Insert('l');

            Assert.AreEqual("roll 2d6", editor.Text);
            Assert.AreEqual(3, editor.Cursor);
        }

        [TestMethod]
        public void EditorMovesByWords()
        {
            LineEditor editor = Typed("roll  2d6 -t");

            editor.WordLeft();
            Assert.AreEqual(10, editor.Cursor);
            editor.WordLeft();
            Assert.AreEqual(6, editor.Cursor);
            editor.WordRight();
            Assert.AreEqual(10, editor.Cursor);
        }

        [TestMethod]
        public void EditorBackspaceAndDeleteStayInBounds()
        {
            LineEditor editor = Typed("ab");
            editor.Delete();
            editor.Backspace();
            editor.Backspace();
            editor.Backspace();

            Assert.AreEqual("", editor.Text);
            Assert.AreEqual(0, editor.Cursor);
        }

        [TestMethod]
        public void InputHistoryReturnsToDraft()
        {
            InputHistory inputs = new();
            inputs.Add("roll d6");
            inputs.Add("analyze d6");

            Assert.IsTrue(inputs.TryPrevious("draft", out string line));
            Assert.AreEqual("analyze d6", line);
            Assert.IsTrue(inputs.TryPrevious(line, out line));
            Assert.AreEqual("roll d6", line);
            Assert.IsFalse(inputs.TryPrevious(line, out _));

            Assert.IsTrue(inputs.TryNext(out line));
            Assert.AreEqual("analyze d6", line);
            Assert.IsTrue(inputs.TryNext(out line));
            Assert.AreEqual("draft", line);
            Assert.IsFalse(inputs.TryNext(out _));
        }

        [TestMethod]
        public void InputHistorySkipsBlankAndRepeated()
        {
            InputHistory inputs = new();
            inputs.Add("roll d6");
            inputs.Add("roll d6");
            inputs.Add("  ");

            Assert.IsTrue(inputs.TryPrevious("", out _));
            Assert.IsFalse(inputs.TryPrevious("", out _));
        }

        [TestMethod]
        public void HistoryShowsBottomAndScrolls()
        {
            History history = new();
            for (int i = 1; i <= 5; i++)
                history.Write(TextBlock.Plain(i.ToString()));

            CollectionAssert.AreEqual(new[] { "4", "5" }, Text(history.Visible(10, 2)));

            history.ScrollUp(2);
            CollectionAssert.AreEqual(new[] { "2", "3" }, Text(history.Visible(10, 2)));

            // can't scroll past the top
            history.ScrollUp(100);
            CollectionAssert.AreEqual(new[] { "1", "2" }, Text(history.Visible(10, 2)));

            history.ScrollDown(1);
            CollectionAssert.AreEqual(new[] { "2", "3" }, Text(history.Visible(10, 2)));

            // new output brings the view back down
            history.Write(TextBlock.Plain("6"));
            CollectionAssert.AreEqual(new[] { "5", "6" }, Text(history.Visible(10, 2)));
        }

        [TestMethod]
        public void HistoryRelayoutsOnWidthChange()
        {
            History history = new();
            history.Write(TextBlock.Plain("one two"));

            CollectionAssert.AreEqual(new[] { "one two" }, Text(history.Visible(10, 5)));
            CollectionAssert.AreEqual(new[] { "one ", "two" }, Text(history.Visible(4, 5)));
        }

        private static InteractiveScreen Screen(History history, LineEditor editor) =>
            new(history, editor, new FixedHintAnalyzer("hint"), "> ");

        private sealed class FixedHintAnalyzer : InputAnalyzer
        {
            private readonly string _hint;

            public FixedHintAnalyzer(string hint) =>
                _hint = hint;

            public override InputAnalysis Analyze(string input) =>
                new(new[] { Span.Plain(input) }, TextBlock.Plain(_hint));
        }

        [TestMethod]
        public void ScreenPinsInputAndHintsToBottom()
        {
            History history = new();
            history.Write(TextBlock.Plain("4"));

            Frame frame = Screen(history, Typed("roll")).Compose(new ScreenSize(10, 6));

            CollectionAssert.AreEqual(
                new[] { "4", "", "", "──────────", "> roll", "hint" },
                Text(frame.Rows));
            Assert.AreEqual(new CursorPosition(4, 6), frame.Cursor);
        }

        [TestMethod]
        public void ScreenWrapsLongInputAndFollowsCursor()
        {
            LineEditor editor = Typed("roll 2d6");

            Frame frame = Screen(new History(), editor).Compose(new ScreenSize(5, 6));

            CollectionAssert.AreEqual(
                new[] { "", "─────", "> rol", "l 2d6", "", "hint" },
                Text(frame.Rows));
            // right after a full row: at the start of the next one
            Assert.AreEqual(new CursorPosition(4, 0), frame.Cursor);

            editor.Home();
            Assert.AreEqual(new CursorPosition(2, 2), Screen(new History(), editor).Compose(new ScreenSize(5, 6)).Cursor);
        }

        [TestMethod]
        public void ScreenTooLowKeepsInput()
        {
            Frame frame = Screen(new History(), Typed("d6")).Compose(new ScreenSize(10, 2));

            CollectionAssert.AreEqual(new[] { "> d6", "hint" }, Text(frame.Rows));
            Assert.AreEqual(new CursorPosition(0, 4), frame.Cursor);
        }

        [TestMethod]
        public void FrameWriterRedrawsOnlyChangedRows()
        {
            StringWriter output = new();
            FrameWriter writer = new(output, PlainSpanFormat.Instance);
            ScreenSize size = new(10, 2);

            writer.Draw(new Frame(size, new[] { Line.Plain("a"), Line.Plain("b") }, new CursorPosition(0, 0)));
            StringAssert.Contains(output.ToString(), "\u001b[2J");

            output.GetStringBuilder().Clear();
            writer.Draw(new Frame(size, new[] { Line.Plain("a"), Line.Plain("c") }, new CursorPosition(0, 0)));

            string second = output.ToString();
            Assert.IsFalse(second.Contains("\u001b[2J"));
            Assert.IsFalse(second.Contains("\u001b[1;1Ha"));
            StringAssert.Contains(second, "\u001b[2;1Hc");
        }

        [TestMethod]
        public void FrameWriterDoesNotClearAfterFullRow()
        {
            StringWriter output = new();
            new FrameWriter(output, PlainSpanFormat.Instance)
                .Draw(new Frame(new ScreenSize(3, 1), new[] { Line.Plain("abc") }, new CursorPosition(0, 0)));

            Assert.IsFalse(output.ToString().Contains("abc\u001b[K"));
        }
    }
}
