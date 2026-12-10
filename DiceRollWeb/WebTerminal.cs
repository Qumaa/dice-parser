using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using DiceRoll.Interactive;
using DiceRoll.Localization;

namespace DiceRoll.Web
{
    /// <summary>
    /// Интерактивный режим для страницы с xterm.js: страница передаёт нажатые клавиши и размер терминала,
    /// а получает ANSI-кадр, который пишет в терминал как есть.
    /// </summary>
    [SupportedOSPlatform("browser")]
    public static partial class WebTerminal
    {
        private static readonly Locale Locale = EnglishLocale.Instance;

        private static WebSession _session;

        [JSExport]
        public static string Start(int columns, int rows)
        {
            Locale.Apply();
            _session = new WebSession(Locale.Strings);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <param name="key">Код клавиши: он же код из <see cref="ConsoleKey"/>.</param>
        /// <param name="character">Набранный символ; '\0', если клавиша ничего не набирает.</param>
        [JSExport]
        public static string Press(int key, char character, bool shift, bool alt, bool control, int columns, int rows)
        {
            _session.Press(new ConsoleKeyInfo(character, (ConsoleKey)key, shift, alt, control));

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Вставленный текст: все символы сразу и один кадр на всё.</summary>
        [JSExport]
        public static string Type(string text, int columns, int rows)
        {
            _session.Type(text);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Колесо мыши к более старому выводу.</summary>
        [JSExport]
        public static string ScrollDown(int lines, int columns, int rows)
        {
            _session.ScrollDown(lines);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Колесо мыши к более свежему выводу.</summary>
        [JSExport]
        public static string ScrollUp(int lines, int columns, int rows)
        {
            _session.ScrollUp(lines);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        [JSExport]
        public static string Resize(int columns, int rows) =>
            _session.Draw(new ScreenSize(columns, rows));
    }

    /// <summary>
    /// Сеанс на странице. Закрыть вкладку за пользователя нельзя, поэтому конец сеанса (exit, Ctrl+C на пустой
    /// строке) начинает новый.
    /// </summary>
    internal sealed class WebSession
    {
        private readonly DiceCommandStrings _strings;
        private readonly StringWriter _output = new();

        private InteractiveApp _app;

        public WebSession(DiceCommandStrings strings)
        {
            _strings = strings;
            _app = new InteractiveApp(strings, _output);
        }

        public void Press(ConsoleKeyInfo key)
        {
            _app.Press(key);

            if (!_app.IsRunning)
                _app = new InteractiveApp(_strings, _output);
        }

        public void Type(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                // a pasted line break is Enter, and "\r\n" is one break
                if (text[i] == '\n' && i > 0 && text[i - 1] == '\r')
                    continue;

                Press(text[i] is '\r' or '\n'
                    ? new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false)
                    : new ConsoleKeyInfo(text[i], 0, false, false, false));
            }
        }

        public void ScrollDown(int lines) =>
            _app.ScrollDown(lines);

        public void ScrollUp(int lines) =>
            _app.ScrollUp(lines);

        /// <returns>ANSI-последовательности кадра.</returns>
        public string Draw(ScreenSize size)
        {
            _app.Draw(size);

            string frame = _output.ToString();
            _output.GetStringBuilder().Clear();

            return frame;
        }
    }
}
