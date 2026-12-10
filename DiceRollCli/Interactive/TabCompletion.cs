using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Слово у курсора и то, чем Tab его заменит. Слово начинается в <see cref="From"/> и тянется за курсор до
    /// <see cref="To"/>, пока текст там уже совпадает с вариантом: в «hi|ghes» слово — «highes», и дописать
    /// осталось только <see cref="Rest"/> = «t».
    /// </summary>
    internal sealed class WordContinuation
    {
        public int From { get; }

        public int To { get; }

        /// <summary>Слово целиком, каким его сделает Tab.</summary>
        public string Text { get; }

        /// <summary>Чего в слове ещё нет: встаёт в <see cref="To"/>.</summary>
        public string Rest => Text.Substring(To - From);

        public WordContinuation(int from, int to, string text)
        {
            From = from;
            To = to;
            Text = text;
        }
    }

    /// <summary>
    /// Tab как в оболочках: дописывает общее начало подходящих вариантов. Сначала — продолжения уже начатого слова,
    /// а если их нет — то, что может встать у курсора, если вариант такой один. Текст за курсором, который уже
    /// продолжает слово, не повторяется.
    /// </summary>
    internal static class TabCompletion
    {
        public static void Apply(LineEditor editor, IReadOnlyList<Completion> completions)
        {
            int cursor = editor.Cursor;

            Completion[] started = Started(completions, cursor);
            Completion[] candidates = started.Length > 0 ? started : completions.Where(x => x.From == cursor).ToArray();

            if (TryExtend(editor.Text, cursor, candidates, out WordContinuation word))
                editor.ReplaceRange(word.From, word.To, word.Text);
        }

        /// <summary>
        /// Слово, которое набирается у курсора и которое Tab может удлинить. Его недостающая часть показывается серым.
        /// </summary>
        public static bool TryContinueWord(string text, int cursor, IReadOnlyList<Completion> completions,
            out WordContinuation word) =>
            TryExtend(text, cursor, Started(completions, cursor), out word);

        private static Completion[] Started(IReadOnlyList<Completion> completions, int cursor) =>
            completions.Where(x => x.From < cursor).ToArray();

        /// <summary>Общее начало вариантов, если в слове у курсора его ещё не хватает.</summary>
        private static bool TryExtend(string text, int cursor, IReadOnlyList<Completion> candidates,
            out WordContinuation word)
        {
            word = new WordContinuation(cursor, cursor, string.Empty);

            if (candidates.Count is 0)
                return false;

            // the closest started word, if several words could be continued
            int from = candidates.Max(x => x.From);
            string[] texts = candidates.Where(x => x.From == from).Select(x => x.Text).Distinct().ToArray();

            string common = CommonPrefix(texts);
            string typed = text.Substring(from, cursor - from);

            // a variant the typed word doesn't start with can't be shown as its continuation
            if (common.Length <= typed.Length || !common.StartsWith(typed, StringComparison.Ordinal))
                return false;

            // what already stands after the cursor is a part of the word
            int to = cursor + CommonPrefix(new[] { common.Substring(typed.Length), text.Substring(cursor) }).Length;

            if (to - from == common.Length)
                return false;

            word = new WordContinuation(from, to, common);
            return true;
        }

        private static string CommonPrefix(IReadOnlyList<string> texts)
        {
            string prefix = texts[0];

            foreach (string text in texts.Skip(1))
            {
                int length = 0;

                while (length < prefix.Length && length < text.Length && prefix[length] == text[length])
                    length++;

                prefix = prefix.Substring(0, length);
            }

            return prefix;
        }
    }
}
