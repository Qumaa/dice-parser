using System;
using System.Collections.Generic;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>Чем можно дополнить ввод по Tab: заменить участок от <see cref="From"/> до курсора на <see cref="Text"/>.</summary>
    internal sealed class Completion
    {
        public int From { get; }

        public string Text { get; }

        public Completion(int from, string text)
        {
            From = from;
            Text = text;
        }

        public override string ToString() =>
            $"{Text} @{From}";
    }

    /// <summary>
    /// Что экран показывает о набираемой строке: её саму (с подсветкой), панель над ней и чем её можно дополнить.
    /// Панель видна, пока строка набирается: в ней только ошибки и предупреждения, подсказок по синтаксису там нет.
    /// </summary>
    internal abstract class InputAnalysis
    {
        public IReadOnlyList<Span> Input { get; }

        public IReadOnlyList<Completion> Completions { get; }

        public abstract Block Panel { get; }

        private protected InputAnalysis(IReadOnlyList<Span> input, IReadOnlyList<Completion> completions)
        {
            Input = input;
            Completions = completions;
        }
    }

    /// <summary>Строку можно выполнить; панель — предупреждение о ней (например, о неоднозначности) или пустая.</summary>
    internal sealed class RunnableInput : InputAnalysis
    {
        public override Block Panel { get; }

        public RunnableInput(IReadOnlyList<Span> input, Block warning, IReadOnlyList<Completion> completions) :
            base(input, completions) =>
            Panel = warning;

        public RunnableInput(IReadOnlyList<Span> input, IReadOnlyList<Completion> completions) :
            this(input, EmptyBlock.Instance, completions) { }
    }

    /// <summary>
    /// Строка пустая или не дописана: это ещё не ошибка, поэтому панель пуста. Почему её нельзя выполнить
    /// и чем продолжить, объясняет <see cref="Explanation"/>, видимое после Enter.
    /// </summary>
    internal sealed class UnfinishedInput : InputAnalysis
    {
        public override Block Panel => EmptyBlock.Instance;

        public Block Explanation { get; }

        public UnfinishedInput(IReadOnlyList<Span> input, Block explanation, IReadOnlyList<Completion> completions) :
            base(input, completions) =>
            Explanation = explanation;
    }

    /// <summary>Строка с ошибкой: панель объясняет её сразу, вместе с тем, что подошло бы на её месте.</summary>
    internal sealed class WrongInput : InputAnalysis
    {
        public override Block Panel { get; }

        public WrongInput(IReadOnlyList<Span> input, Block error) :
            base(input, Array.Empty<Completion>()) =>
            Panel = error;
    }

    /// <summary>Разбирает строку по мере набора.</summary>
    internal abstract class InputAnalyzer
    {
        public abstract InputAnalysis Analyze(string input, int cursor);
    }
}
