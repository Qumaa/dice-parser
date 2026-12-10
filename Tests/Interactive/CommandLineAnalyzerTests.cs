namespace Tests.Interactive
{
    using DiceRoll.Interactive;
    using DiceRoll.Localization;
    using DiceRoll.Rendering;

    [TestClass]
    public class CommandLineAnalyzerTests
    {
        private sealed class NoOutput : BlockOutput
        {
            public override void Write(Block block) { }
        }

        private static readonly CommandLineAnalyzer Analyzer = new(
            new DiceCommand(EnglishLocale.Instance.Strings, new NoOutput()),
            EnglishLocale.Instance.Strings.Expression);

        private static InputAnalysis Analyze(string line) =>
            Analyzer.Analyze(line, line.Length);

        /// <summary>Что видно в панели над вводом сразу.</summary>
        private static string[] Panel(InputAnalysis analysis) =>
            analysis.Panel.Layout(200).Select(x => x.ToString()).ToArray();

        /// <summary>Что недописанная строка показывает по Enter.</summary>
        private static string[] Explanation(InputAnalysis analysis) =>
            ((UnfinishedInput)analysis).Explanation.Layout(200).Select(x => x.ToString()).ToArray();

        /// <summary>С какой позиции ввод красный; -1 — нигде.</summary>
        private static int ErrorStart(InputAnalysis analysis)
        {
            int position = 0;

            foreach (Span span in analysis.Input)
            {
                if (span.Style == Style.Error)
                    return position;

                position += span.Width;
            }

            return -1;
        }

        private static Style StyleAt(InputAnalysis analysis, int index)
        {
            int position = 0;

            foreach (Span span in analysis.Input)
            {
                if (index < position + span.Width)
                    return span.Style;

                position += span.Width;
            }

            throw new ArgumentOutOfRangeException(nameof(index));
        }

        [TestMethod]
        public void EmptyLineIsQuietButCompletesCommands()
        {
            InputAnalysis analysis = Analyze("");

            Assert.IsInstanceOfType(analysis, typeof(UnfinishedInput));
            Assert.AreEqual(0, Panel(analysis).Length);
            Assert.AreEqual(0, Explanation(analysis).Length);
            CollectionAssert.IsSubsetOf(new[] { "roll", "analyze" }, analysis.Completions.Select(x => x.Text).ToArray());
        }

        [TestMethod]
        public void StartedCommandIsCompleted()
        {
            InputAnalysis analysis = Analyze("ro");

            CollectionAssert.AreEqual(new[] { "roll" }, analysis.Completions.Select(x => x.Text).ToArray());
            Assert.AreEqual(0, analysis.Completions[0].From);
        }

        [TestMethod]
        public void CompleteCommandAliasIsNotExtended()
        {
            Assert.IsFalse(Analyze("r").Completions.Any(x => x.Text == "roll"));
        }

        [TestMethod]
        public void ValidLineRunsWithoutHints()
        {
            InputAnalysis analysis = Analyze("roll d20 > 15");

            Assert.IsInstanceOfType(analysis, typeof(RunnableInput));
            Assert.AreEqual(-1, ErrorStart(analysis));
            Assert.AreEqual(0, Panel(analysis).Length);
        }

        [TestMethod]
        public void InputIsHighlighted()
        {
            InputAnalysis analysis = Analyze("roll -t d20 > 15");

            Assert.AreEqual(Style.Command, StyleAt(analysis, 0));
            Assert.AreEqual(Style.Option, StyleAt(analysis, 5));
            Assert.AreEqual(Style.Keyword, StyleAt(analysis, 12));
            Assert.AreEqual(Style.Value, StyleAt(analysis, 14));
        }

        [TestMethod]
        public void OperandsAreHighlightedWhole()
        {
            // the 'd' of a die is a part of the value, not an operator
            foreach (string line in new[] { "roll 2d6 + d20", "roll 2d6 + d" })
            {
                InputAnalysis analysis = Analyze(line);

                for (int i = 5; i < 8; i++)
                    Assert.AreEqual(Style.Value, StyleAt(analysis, i), $"{line} @{i}");
            }

            InputAnalysis complete = Analyze("roll 2d6 + d20");
            for (int i = 11; i < 14; i++)
                Assert.AreEqual(Style.Value, StyleAt(complete, i));
        }

        [TestMethod]
        public void WordBeingTypedIsNotPaintedUntilDone()
        {
            InputAnalysis typing = Analyze("roll 4d6 highes");

            for (int i = 9; i < 15; i++)
                Assert.AreEqual(Style.Plain, StyleAt(typing, i), $"@{i}");

            Assert.AreEqual(Style.Keyword, StyleAt(Analyze("roll 4d6 highest"), 9));
        }

        [TestMethod]
        public void ScreenShowsWhatTabWouldAddGreyedAfterCursor()
        {
            LineEditor editor = new();
            editor.Replace("roll 4d6 highes");

            Frame frame = new InteractiveScreen(new History(), editor, Analyzer, new Explanation(),
                EnglishLocale.Instance.Strings.Interactive).Compose(new ScreenSize(40, 5));

            Line input = frame.Rows[frame.Cursor.Row];
            Assert.AreEqual("> roll 4d6 highest", input.ToString());
            Assert.AreEqual("t", input.Spans[^1].Text);
            Assert.AreEqual(Style.Muted, input.Spans[^1].Style);
            Assert.AreEqual(17, frame.Cursor.Column);
        }

        [TestMethod]
        public void TapOnGreyedContinuationIsEndOfWord()
        {
            LineEditor editor = new();
            editor.Replace("roll 4d6 highes");

            InteractiveScreen screen = new(new History(), editor, Analyzer, new Explanation(),
                EnglishLocale.Instance.Strings.Interactive);
            Frame frame = screen.Compose(new ScreenSize(40, 5));

            // "> roll 4d6 highest": the greyed "t" stands in column 17, the text ends at 15
            Assert.IsTrue(screen.TryLocateInput(new CursorPosition(frame.Cursor.Row, 17), out int position));
            Assert.AreEqual(15, position);
            Assert.IsTrue(screen.TryLocateInput(new CursorPosition(frame.Cursor.Row, 12), out position));
            Assert.AreEqual(10, position);
        }

        private static string[] InputRow(string line, int cursor)
        {
            LineEditor editor = new();
            editor.Replace(line);
            while (editor.Cursor > cursor)
                editor.Left();

            Frame frame = new InteractiveScreen(new History(), editor, Analyzer, new Explanation(),
                EnglishLocale.Instance.Strings.Interactive).Compose(new ScreenSize(40, 5));

            return frame.Rows[frame.Cursor.Row].Spans.Select(x => x.Text).ToArray();
        }

        [TestMethod]
        public void FinishedWordIsPaintedEvenIfItCanGrow()
        {
            // ">" is a word already, though it may become ">="
            InputAnalysis analysis = Analyze("roll d6 >");

            Assert.AreEqual(Style.Keyword, StyleAt(analysis, 8));
            Assert.AreEqual("=", InputRow("roll d6 >", 9)[^1]);
        }

        [TestMethod]
        public void TextAfterCursorIsNotRepeated()
        {
            // the cursor inside a finished word: nothing to add
            CollectionAssert.AreEqual(new[] { "> ", "roll", " ", "4d6", " ", "highest" }, InputRow("roll 4d6 highest", 11));
            Assert.AreEqual(Style.Keyword, StyleAt(Analyzer.Analyze("roll 4d6 highest", 11), 9));

            // inside an unfinished one: only what's missing, at the end of the word
            string[] spans = InputRow("roll 4d6 highes + 1", 11);
            Assert.AreEqual("> roll 4d6 highest + 1", string.Concat(spans));
            CollectionAssert.Contains(spans, "t");
        }

        [TestMethod]
        public void TabDoesNotRepeatTextAfterCursor()
        {
            LineEditor editor = new();
            editor.Replace("roll 4d6 highes + 1");
            while (editor.Cursor > 11)
                editor.Left();

            TabCompletion.Apply(editor, Analyzer.Analyze(editor.Text, editor.Cursor).Completions);

            Assert.AreEqual("roll 4d6 highest + 1", editor.Text);
            Assert.AreEqual(16, editor.Cursor);
        }

        [TestMethod]
        public void SubtractionIsNotPaintedAsNegativeNumber()
        {
            InputAnalysis analysis = Analyze("roll 2d6 -1");

            Assert.AreEqual(Style.Keyword, StyleAt(analysis, 9));
        }

        [TestMethod]
        public void ValueThatCanOnlyBeginSomethingLongerIsAnError()
        {
            InputAnalysis analysis = Analyze("roll 5 + true");

            Assert.IsInstanceOfType(analysis, typeof(WrongInput));
            Assert.AreEqual(9, ErrorStart(analysis));
            string[] hints = Panel(analysis);
            StringAssert.StartsWith(hints[0], "'true' (boolean) can't stand here by itself");
            Assert.IsTrue(hints.Any(x => x.StartsWith("?")), string.Join("\n", hints));
            Assert.IsTrue(hints.Any(x => x.Contains("and")));
        }

        [TestMethod]
        public void UnfinishedWordIsStillNotAnError()
        {
            Assert.AreEqual(-1, ErrorStart(Analyze("roll 5 + tr")));
            // and a value inside an unfinished sequence is in its place
            Assert.AreEqual(-1, ErrorStart(Analyze("roll [1, 2")));
        }

        [TestMethod]
        public void IfAndElseHaveTheirOwnDescriptions()
        {
            string[] hints = Panel(Analyze("roll d20 > 15 ? 3 4"));

            Assert.IsTrue(hints.Any(x => x.StartsWith(": ") && x.Contains("else:")), string.Join("\n", hints));
            Assert.IsTrue(hints.Any(x => x.StartsWith("? ") && x.Contains("if:")));
        }

        [TestMethod]
        public void UnfinishedExpressionIsNotRedAndExplainedOnlyOnEnter()
        {
            InputAnalysis analysis = Analyze("roll d20 >");

            Assert.IsInstanceOfType(analysis, typeof(UnfinishedInput));
            Assert.AreEqual(-1, ErrorStart(analysis));
            Assert.AreEqual(0, Panel(analysis).Length);
            string[] explanation = Explanation(analysis);
            Assert.AreEqual("The expression ends too early.", explanation[0]);
            Assert.IsTrue(explanation.Any(x => x.StartsWith("number")), string.Join("\n", explanation));
        }

        [TestMethod]
        public void UnfinishedElseDoesNotClaimTheColonDoesNotFit()
        {
            string[] explanation = Explanation(Analyze("roll d20 > 15 ? 3 :"));

            Assert.IsFalse(explanation.Any(x => x.Contains("doesn't fit")), string.Join("\n", explanation));
        }

        [TestMethod]
        public void CommandWithoutExpressionIsUnfinished()
        {
            InputAnalysis analysis = Analyze("roll ");

            Assert.IsInstanceOfType(analysis, typeof(UnfinishedInput));
            Assert.AreEqual(-1, ErrorStart(analysis));
            string[] explanation = Explanation(analysis);
            Assert.AreEqual("The expression is empty.", explanation[0]);
            Assert.IsTrue(explanation.Any(x => x.StartsWith("d ")), string.Join("\n", explanation));
        }

        [TestMethod]
        public void ErrorIsRedFromItsStartToTheEnd()
        {
            InputAnalysis analysis = Analyze("roll 2d6  +  * 3");

            Assert.IsInstanceOfType(analysis, typeof(WrongInput));
            Assert.AreEqual(13, ErrorStart(analysis));
            Assert.AreEqual("Unexpected '*'.", Panel(analysis)[0]);
        }

        [TestMethod]
        public void ExpectedItemsAreOnSeparateLines()
        {
            string[] hints = Panel(Analyze("roll 2d6 + * 3"));

            Assert.AreEqual("Expected:", hints[1]);
            Assert.IsTrue(hints.Any(x => x.StartsWith("number ")));
            Assert.IsTrue(hints.Any(x => x.StartsWith("d ")));
        }

        [TestMethod]
        public void PrecedenceErrorIsRedFromTheMisplacedPart()
        {
            InputAnalysis analysis = Analyze("roll 1..3 + 1");

            Assert.AreEqual(8, ErrorStart(analysis));
        }

        [TestMethod]
        public void OptionErrorBlocksAndIsRed()
        {
            InputAnalysis analysis = Analyze("roll -x 99 d6");

            Assert.IsInstanceOfType(analysis, typeof(WrongInput));
            Assert.AreEqual(5, ErrorStart(analysis));
        }

        [TestMethod]
        public void UnknownCommandIsRed()
        {
            InputAnalysis analysis = Analyze("2d6");

            Assert.IsInstanceOfType(analysis, typeof(WrongInput));
            Assert.AreEqual(0, ErrorStart(analysis));
        }

        [TestMethod]
        public void OptionsMayStandBetweenExpressionParts()
        {
            Assert.IsInstanceOfType(Analyze("roll d6 -t + 1"), typeof(RunnableInput));
        }

        [TestMethod]
        public void HelpRunsWithoutExpression()
        {
            Assert.IsInstanceOfType(Analyze("roll --help"), typeof(RunnableInput));
        }

        [TestMethod]
        public void OptionWithoutValueIsUnfinished()
        {
            InputAnalysis analysis = Analyze("roll -x ");

            Assert.IsInstanceOfType(analysis, typeof(UnfinishedInput));
            Assert.AreEqual(-1, ErrorStart(analysis));
            Assert.AreEqual(0, Panel(analysis).Length);
        }

        [TestMethod]
        public void StartedOptionIsCompleted()
        {
            InputAnalysis analysis = Analyze("roll d6 --tr");

            Assert.IsTrue(analysis.Completions.Any(x => x.Text == "--tree" && x.From == 8));
        }

        [TestMethod]
        public void SuggestionsFollowTheCursor()
        {
            InputAnalysis analysis = Analyzer.Analyze("roll 4d6 su + 1", 11);

            CollectionAssert.AreEquivalent(
                new[] { "sum", "summation" },
                analysis.Completions.Where(x => x.From == 9).Select(x => x.Text).ToArray());
        }

        [TestMethod]
        public void TabCompletesCommonPrefix()
        {
            LineEditor editor = new();
            editor.Replace("roll 4d6 su");

            TabCompletion.Apply(editor, Analyzer.Analyze(editor.Text, editor.Cursor).Completions);
            Assert.AreEqual("roll 4d6 sum", editor.Text);

            // "sum" is complete now: nothing longer is offered
            TabCompletion.Apply(editor, Analyzer.Analyze(editor.Text, editor.Cursor).Completions);
            Assert.AreEqual("roll 4d6 sum", editor.Text);
        }

        [TestMethod]
        public void TabCompletesTheOnlyOption()
        {
            LineEditor editor = new();
            editor.Replace("ana");

            TabCompletion.Apply(editor, Analyzer.Analyze(editor.Text, editor.Cursor).Completions);
            Assert.AreEqual("analyze", editor.Text);
        }
    }
}
