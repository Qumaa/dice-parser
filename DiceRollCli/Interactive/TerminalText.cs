using System;
using System.Collections.Generic;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Текст, который присылает эмулятор терминала, разобранный на клавиши. Так приходят вставка и экранная клавиатура
    /// телефона: она не сообщает клавиш, а Backspace, Tab и стрелки шлёт управляющими символами и последовательностями.
    /// Незнакомые последовательности и управляющие символы пропускаются, чтобы не стать набранным текстом.
    /// </summary>
    internal static class TerminalText
    {
        private const char Escape = '\u001b';
        private const char Delete = '\u007f';

        private static readonly IReadOnlyDictionary<string, ConsoleKey> EscapeSequences = new Dictionary<string, ConsoleKey>
        {
            // CSI ("ESC [") and SS3 ("ESC O"): terminals use either for the cursor keys
            ["[A"] = ConsoleKey.UpArrow,
            ["[B"] = ConsoleKey.DownArrow,
            ["[C"] = ConsoleKey.RightArrow,
            ["[D"] = ConsoleKey.LeftArrow,
            ["[H"] = ConsoleKey.Home,
            ["[F"] = ConsoleKey.End,
            ["OA"] = ConsoleKey.UpArrow,
            ["OB"] = ConsoleKey.DownArrow,
            ["OC"] = ConsoleKey.RightArrow,
            ["OD"] = ConsoleKey.LeftArrow,
            ["OH"] = ConsoleKey.Home,
            ["OF"] = ConsoleKey.End,
            ["[1~"] = ConsoleKey.Home,
            ["[3~"] = ConsoleKey.Delete,
            ["[4~"] = ConsoleKey.End,
            ["[5~"] = ConsoleKey.PageUp,
            ["[6~"] = ConsoleKey.PageDown
        };

        public static IReadOnlyList<ConsoleKeyInfo> Keys(string text)
        {
            List<ConsoleKeyInfo> keys = new();
            int position = 0;

            while (position < text.Length)
            {
                char character = text[position];

                switch (character)
                {
                    case Escape:
                        position = ReadEscape(text, position, keys);
                        continue;

                    // "\r\n" is one line break
                    case '\n' when position > 0 && text[position - 1] == '\r':
                        break;

                    case '\r':
                    case '\n':
                        keys.Add(Key('\r', ConsoleKey.Enter));
                        break;

                    case '\t':
                        keys.Add(Key('\t', ConsoleKey.Tab));
                        break;

                    case Delete:
                    case '\b':
                        keys.Add(Key('\b', ConsoleKey.Backspace));
                        break;

                    default:
                        if (!char.IsControl(character))
                            keys.Add(Key(character, default));
                        break;
                }

                position++;
            }

            return keys;
        }

        /// <summary>Последовательность с ESC в начале или сам ESC.</summary>
        /// <returns>Позиция после прочитанного.</returns>
        private static int ReadEscape(string text, int start, List<ConsoleKeyInfo> keys)
        {
            int end = start + 1;

            if (end < text.Length && text[end] == '[')
                end = ReadControlSequence(text, end + 1);
            else if (end + 1 < text.Length && text[end] == 'O')
                end += 2;
            else
            {
                keys.Add(Key(Escape, ConsoleKey.Escape));
                return end;
            }

            if (EscapeSequences.TryGetValue(text.Substring(start + 1, end - start - 1), out ConsoleKey key))
                keys.Add(Key('\0', key));

            return end;
        }

        /// <summary>Параметры и промежуточные символы CSI до завершающего символа включительно.</summary>
        /// <returns>Позиция после последовательности; у оборванной — конец текста.</returns>
        private static int ReadControlSequence(string text, int position)
        {
            while (position < text.Length && text[position] is >= ' ' and <= '?')
                position++;

            return Math.Min(position + 1, text.Length);
        }

        private static ConsoleKeyInfo Key(char character, ConsoleKey key) =>
            new(character, key, false, false, false);
    }
}
