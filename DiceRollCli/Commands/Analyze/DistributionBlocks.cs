using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Среднее и отклонение по центру строки: «----| Average: 7 | Deviation: 2.42 |----».</summary>
    internal sealed class StatsBlock : Block
    {
        private readonly string _stats;

        public StatsBlock(IReadOnlyList<Roll> rolls, AnalyzeCommandStrings strings)
        {
            double average = rolls.Aggregate(0d, (avg, roll) => avg + roll.Outcome.Value * roll.Probability.Value);
            double deviation = Math.Sqrt(rolls.Aggregate(
                0d,
                (deviation, roll) =>
                {
                    double diff = roll.Outcome.Value - average;
                    diff *= diff;
                    return deviation + (roll.Probability.Value * diff);
                }
                ));

            _stats = $"| {strings.Average}: {average:0.##} | {strings.StandardDeviation}: {deviation:0.##} |";
        }

        public override IReadOnlyList<Line> Layout(int width)
        {
            if (_stats.Length > width)
                return LineWrapper.Wrap(new[] { new Span(_stats, Style.Header) }, width);

            int left = (width - _stats.Length) / 2;
            int right = width - _stats.Length - left;

            return new[]
            {
                new Line(
                    new Span(new string('-', left), Style.Muted),
                    new Span(_stats, Style.Header),
                    new Span(new string('-', right), Style.Muted))
            };
        }
    }

    /// <summary>
    /// Таблица «результат: вероятность» со столбцом для каждого результата и шкалой над столбцами.
    /// Столбцы растягиваются на всю оставшуюся ширину.
    /// </summary>
    internal sealed class HistogramBlock : Block
    {
        private const string Separator = ": ";

        private readonly IReadOnlyList<Probability> _probabilities;
        private readonly Probability _max;
        private readonly AnalyzeBarsBuilder _barsBuilder;

        private readonly string[] _outcomes;
        private readonly string[] _percents;
        private readonly string _outcomeHeader;
        private readonly string _percentHeader;

        public HistogramBlock(IReadOnlyList<Roll> rolls, BarScale scale, AnalyzeBarsBuilder barsBuilder,
            AnalyzeCommandStrings strings)
        {
            _probabilities = rolls.Select(x => x.Probability).ToArray();
            _max = scale.MaxOf(rolls);
            _barsBuilder = barsBuilder;

            int outcomesWidth = Math.Max(strings.RollResultColumnHeader.Length, rolls.Max(x => x.Outcome.ToString().Length));
            int percentsWidth = Math.Max(strings.ProbabilityColumnHeader.Length, rolls.Max(x => x.Probability.ToString().Length));

            _outcomes = rolls.Select(x => x.Outcome.ToString().PadLeft(outcomesWidth)).ToArray();
            _percents = rolls.Select(x => x.Probability.ToString().PadRight(percentsWidth)).ToArray();
            _outcomeHeader = strings.RollResultColumnHeader.PadLeft(outcomesWidth);
            _percentHeader = strings.ProbabilityColumnHeader.PadRight(percentsWidth);
        }

        public override IReadOnlyList<Line> Layout(int width)
        {
            // "outcome: percent bar"
            int labelsWidth = _outcomes[0].Length + Separator.Length + _percents[0].Length + 1;
            int barsWidth = Math.Max(PlotScale.MinLength, width - labelsWidth);

            string scale = PlotScale.Create(barsWidth, 4, 1);
            string scaleLabels = PlotScale.Labels(scale, _max.Value);
            string[] bars = _barsBuilder.CreatePaddedBarStrings(_probabilities, _max, barsWidth);

            List<Line> lines = new()
            {
                Line.Of(new string(' ', labelsWidth) + scaleLabels, Style.Muted),
                new Line(
                    new Span($"{_outcomeHeader}  {_percentHeader} ", Style.Header),
                    new Span(scale, Style.Muted))
            };

            for (int i = 0; i < bars.Length; i++)
                lines.Add(new Line(
                    Span.Plain($"{_outcomes[i]}{Separator}{_percents[i]} "),
                    new Span(bars[i], Style.Value)));

            return lines;
        }
    }

    /// <summary>Вероятность истины столбцом между «True» и «False» со шкалой под ним.</summary>
    internal sealed class TrueFalseBlock : Block
    {
        private readonly Probability _ofTrue;
        private readonly AnalyzeBarsBuilder _barsBuilder;

        public TrueFalseBlock(Probability ofTrue, AnalyzeBarsBuilder barsBuilder)
        {
            _ofTrue = ofTrue;
            _barsBuilder = barsBuilder;
        }

        public override IReadOnlyList<Line> Layout(int width)
        {
            string t = BooleanLiterals.Of(true);
            string pt = _ofTrue.ToString();

            string f = BooleanLiterals.Of(false);
            string pf = _ofTrue.Inversed().ToString();

            int left = Math.Max(t.Length, pt.Length);
            int right = Math.Max(f.Length, pf.Length);

            // "True [ bar ] False"
            int labelsWidth = 6 + left + right;
            int barWidth = Math.Max(PlotScale.MinLength, width - labelsWidth);

            string bar = _barsBuilder.CreatePaddedBarString(_ofTrue, Probability.Hundred, barWidth);
            string scale = PlotScale.Create(barWidth, 4, 1);

            return new[]
            {
                new Line(
                    Span.Plain($"{t.PadLeft(left)} [ "),
                    new Span(bar, Style.Value),
                    Span.Plain($" ] {f.PadRight(right)}")),
                new Line(
                    Span.Plain($"{pt.PadLeft(left)} [ "),
                    new Span(scale, Style.Muted),
                    Span.Plain($" ] {pf.PadRight(right)}"))
            };
        }
    }
}
