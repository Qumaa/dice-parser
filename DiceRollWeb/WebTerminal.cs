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

        /// <summary>
        /// Текст от терминала (вставка, экранная клавиатура) с его управляющими символами: всё сразу и один кадр на всё.
        /// </summary>
        [JSExport]
        public static string Type(string text, int columns, int rows)
        {
            _session.Type(text);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Строка и курсор из поля ввода телефона: его редактирует сама экранная клавиатура.</summary>
        [JSExport]
        public static string Edit(string input, int cursor, int columns, int rows)
        {
            _session.Edit(input, cursor);

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Касание клетки терминала: в строке ввода переносит туда курсор.</summary>
        [JSExport]
        public static string Tap(int row, int column, int columns, int rows)
        {
            _session.Tap(new CursorPosition(row, column));

            return _session.Draw(new ScreenSize(columns, rows));
        }

        /// <summary>Набираемая строка: чтобы поле ввода телефона повторило её после Enter, Tab или ↑/↓.</summary>
        [JSExport]
        public static string Input() =>
            _session.Input;

        [JSExport]
        public static int InputCursor() =>
            _session.InputCursor;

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
            foreach (ConsoleKeyInfo key in TerminalText.Keys(text))
                Press(key);
        }

        public string Input => _app.Input;

        public int InputCursor => _app.InputCursor;

        public void Edit(string input, int cursor) =>
            _app.Edit(input, cursor);

        public void Tap(CursorPosition cell) =>
            _app.Tap(cell);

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
