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

        private static History Records(params string[] texts)
        {
            History history = new();

            foreach (string text in texts)
            {
                history.Begin();
                history.Write(TextBlock.Plain(text));
            }

            return history;
        }

        [TestMethod]
        public void HistoryShowsNewestRecordFirstAndScrolls()
        {
            History history = Records("1", "2", "3", "4", "5");

            CollectionAssert.AreEqual(new[] { "5", "", "4" }, Text(history.Visible(10, 3)));

            // down is older
            history.ScrollDown(2);
            CollectionAssert.AreEqual(new[] { "4", "", "3" }, Text(history.Visible(10, 3)));

            // can't scroll past the oldest
            history.ScrollDown(100);
            CollectionAssert.AreEqual(new[] { "2", "", "1" }, Text(history.Visible(10, 3)));

            history.ScrollUp(2);
            CollectionAssert.AreEqual(new[] { "3", "", "2" }, Text(history.Visible(10, 3)));

            // a new record brings the view back to the top
            history.Begin();
            history.Write(TextBlock.Plain("6"));
            CollectionAssert.AreEqual(new[] { "6", "", "5" }, Text(history.Visible(10, 3)));
        }

        [TestMethod]
        public void RecordKeepsItsOwnOrderAndShowsItsBeginning()
        {
            History history = Records("a");
            history.Write(TextBlock.Plain("b"));
            history.Write(TextBlock.Plain("c"));
            history.Begin();
            history.Write(TextBlock.Plain("new"));

            CollectionAssert.AreEqual(new[] { "new", "", "a", "b", "c" }, Text(history.Visible(10, 10)));

            history.ScrollDown(2);
            CollectionAssert.AreEqual(new[] { "a", "b" }, Text(history.Visible(10, 2)));
        }

        [TestMethod]
        public void HistoryRelayoutsOnWidthChange()
        {
            History history = Records("one two");

            CollectionAssert.AreEqual(new[] { "one two" }, Text(history.Visible(10, 5)));
            CollectionAssert.AreEqual(new[] { "one ", "two" }, Text(history.Visible(4, 5)));
        }

        private static InteractiveScreen Screen(History history, LineEditor editor, string panel = "") =>
            Screen(history, editor, panel, new Explanation());

        private static InteractiveScreen Screen(History history, LineEditor editor, string panel, Explanation explanation) =>
            new(history, editor, new FixedPanelAnalyzer(panel), explanation, new TestStrings());

        private sealed class TestStrings : InteractiveStrings
        {
            public override string Prompt => "> ";
            public override string Welcome => "welcome";
            public override string KeysHint => "keys";
            public override string ExitDescription => "exit";
            public override string Unavailable => "unavailable";
            public override string MoreHints(int count) => $"+{count}";
        }

        /// <summary>Любая строка выполнима, а в панели — заданный текст (пустой — ничего).</summary>
        private sealed class FixedPanelAnalyzer : InputAnalyzer
        {
            private readonly Block _panel;

            public FixedPanelAnalyzer(string panel) =>
                _panel = panel.Length > 0 ? new PreformattedBlock(panel, Style.Plain) : EmptyBlock.Instance;

            public override InputAnalysis Analyze(string input, int cursor) =>
                new RunnableInput(new[] { Span.Plain(input) }, _panel, Array.Empty<Completion>());
        }

        [TestMethod]
        public void HistoryAtTopInputAndKeysAtBottom()
        {
            Frame frame = Screen(Records("4"), Typed("roll")).Compose(new ScreenSize(10, 6));

            CollectionAssert.AreEqual(
                new[] { "4", "", "", "──────────", "> roll", "keys" },
                Text(frame.Rows));
            Assert.AreEqual(new CursorPosition(4, 6), frame.Cursor);
        }

        [TestMethod]
        public void TapInInputLocatesTextAfterPrompt()
        {
            InteractiveScreen screen = Screen(Records("4"), Typed("roll"));
            screen.Compose(new ScreenSize(10, 6));

            // "> roll" in row 4
            Assert.IsTrue(screen.TryLocateInput(new CursorPosition(4, 3), out int position));
            Assert.AreEqual(1, position);

            Assert.IsTrue(screen.TryLocateInput(new CursorPosition(4, 0), out position));
            Assert.AreEqual(0, position);
        }

        [TestMethod]
        public void TapOutsideInputLocatesNothing()
        {
            InteractiveScreen screen = Screen(Records("4"), Typed("roll"));
            screen.Compose(new ScreenSize(10, 6));

            Assert.IsFalse(screen.TryLocateInput(new CursorPosition(0, 0), out _));
            Assert.IsFalse(screen.TryLocateInput(new CursorPosition(5, 0), out _));
        }

        [TestMethod]
        public void TapInWrappedInputCountsWholeRows()
        {
            InteractiveScreen screen = Screen(new History(), Typed("roll 2d6 + 3"));
            Frame frame = screen.Compose(new ScreenSize(10, 6));

            CollectionAssert.AreEqual(new[] { "> roll 2d6", " + 3" }, Text(frame.Rows.Skip(3).Take(2)));
            Assert.IsTrue(screen.TryLocateInput(new CursorPosition(4, 1), out int position));
            Assert.AreEqual(9, position);
        }

        [TestMethod]
        public void EditorMovesToPositionWithinText()
        {
            LineEditor editor = Typed("roll");

            editor.MoveTo(2);
            Assert.AreEqual(2, editor.Cursor);
            editor.MoveTo(10);
            Assert.AreEqual(4, editor.Cursor);
        }

        [TestMethod]
        public void PanelStandsAboveInputWhichStaysInPlace()
        {
            ScreenSize size = new(10, 6);

            Frame quiet = Screen(Records("4"), Typed("roll")).Compose(size);
            Frame error = Screen(Records("4"), Typed("roll"), "err").Compose(size);

            CollectionAssert.AreEqual(
                new[] { "4", "", "──────────", "err", "> roll", "keys" },
                Text(error.Rows));
            Assert.AreEqual(quiet.Cursor, error.Cursor);
        }

        [TestMethod]
        public void ExplanationIsShownWhileTheLineIsTheSame()
        {
            Explanation explanation = new();
            explanation.Show("roll", TextBlock.Plain("why"));
            ScreenSize size = new(10, 6);

            CollectionAssert.Contains(Text(Screen(new History(), Typed("roll"), "", explanation).Compose(size).Rows), "why");
            CollectionAssert.DoesNotContain(
                Text(Screen(new History(), Typed("roll "), "", explanation).Compose(size).Rows), "why");
        }

        [TestMethod]
        public void ScreenWrapsLongInputAndFollowsCursor()
        {
            LineEditor editor = Typed("roll 2d6");

            Frame frame = Screen(new History(), editor).Compose(new ScreenSize(5, 6));

            CollectionAssert.AreEqual(
                new[] { "", "─────", "> rol", "l 2d6", "", "keys" },
                Text(frame.Rows));
            // right after a full row: at the start of the next one
            Assert.AreEqual(new CursorPosition(4, 0), frame.Cursor);

            editor.Home();
            Assert.AreEqual(new CursorPosition(2, 2), Screen(new History(), editor).Compose(new ScreenSize(5, 6)).Cursor);
        }

        [TestMethod]
        public void ScreenTooLowKeepsInputAndKeys()
        {
            Frame frame = Screen(new History(), Typed("d6"), "err").Compose(new ScreenSize(10, 2));

            CollectionAssert.AreEqual(new[] { "> d6", "keys" }, Text(frame.Rows));
            Assert.AreEqual(new CursorPosition(0, 4), frame.Cursor);
        }

        [TestMethod]
        public void LongPanelIsFoldedWhenHistoryNeedsTheRoom()
        {
            History history = Records("a", "b", "c", "d", "e", "f");

            Frame frame = Screen(history, Typed("d6"), "1\n2\n3\n4\n5\n6\n7").Compose(new ScreenSize(10, 12));

            // 9 rows above the rule: half for the panel, the rest for the history
            CollectionAssert.AreEqual(
                new[] { "f", "", "e", "", "d", "──────────", "1", "2", "3", "+4", "> d6", "keys" },
                Text(frame.Rows));
        }

        [TestMethod]
        public void PanelTakesWhatHistoryDoesNotNeed()
        {
            Frame frame = Screen(Records("a"), Typed("d6"), "1\n2\n3\n4\n5\n6\n7").Compose(new ScreenSize(10, 12));

            CollectionAssert.AreEqual(
                new[] { "a", "", "──────────", "1", "2", "3", "4", "5", "6", "7", "> d6", "keys" },
                Text(frame.Rows));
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
