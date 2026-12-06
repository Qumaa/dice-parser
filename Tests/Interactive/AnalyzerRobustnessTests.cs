namespace Tests.Interactive
{
    using DiceRoll.Interactive;
    using DiceRoll.Localization;

    [TestClass]
    public class AnalyzerRobustnessTests
    {
        private static readonly string[] Inputs =
        {
            "\"", "roll \"", "roll \"d6 > 3\"", "roll \"d6", "  roll   2d6   +  1  ", "--help", "-x", "roll -x",
            "roll -x -t", "roll --", "roll -- -1", "roll d6 -t -t", "a -w 0 -n 2d6", "pd [1,", "roll [1, 2", "roll (",
            "roll ()", "roll d", "roll 1..", "roll true ? 1 : 2 ? 3", "roll ? ? ?", "exit now", "alias x",
            "roll d6 >= = 3", "r 4d6 h 3 h", "roll 1 + -", "roll !", "roll not", "roll 2d6 total total", "roll ;",
            "roll é ü", "roll 1 2 3", "[suggest] roll", "roll -x 3 3", "r -n"
        };

        /// <summary>Любая строка при любом положении курсора разбирается без исключений и не теряет символов.</summary>
        [TestMethod]
        public void AnyLineAtAnyCursor()
        {
            History history = new();
            CommandLineAnalyzer analyzer = new(
                new DiceCommand(EnglishLocale.Instance.Strings, history),
                EnglishLocale.Instance.Strings.Expression);
            List<string> failures = new();

            foreach (string input in Inputs)
            for (int cursor = 0; cursor <= input.Length; cursor++)
            {
                try
                {
                    InputAnalysis analysis = analyzer.Analyze(input, cursor);

                    if (string.Concat(analysis.Input.Select(x => x.Text)) != input)
                        failures.Add($"[{input}]@{cursor}: the highlighted input differs");

                    analysis.Panel.Layout(80);
                    if (analysis is UnfinishedInput unfinished)
                        unfinished.Explanation.Layout(80);

                    LineEditor editor = new();
                    editor.Replace(input);
                    while (editor.Cursor > cursor)
                        editor.Left();

                    TabCompletion.Apply(editor, analysis.Completions);
                }
                catch (Exception exception)
                {
                    failures.Add($"[{input}]@{cursor}: {exception.GetType().Name} {exception.Message}");
                }
            }

            Assert.AreEqual(0, failures.Count, string.Join("\n", failures.Take(30)));
        }
    }
}
