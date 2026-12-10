using System;
using System.CommandLine;
using System.IO;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Интерактивный режим без привязки к тому, откуда приходят клавиши и куда уходят кадры: клавиши меняют
    /// состояние, а кадр под заданный размер экрана рисуется ANSI-последовательностями в переданный вывод.
    /// Его ведут консоль (<see cref="InteractiveMode"/>) и веб-страница.
    /// </summary>
    internal sealed class InteractiveApp
    {
        private readonly InteractiveStrings _strings;
        private readonly History _history = new();
        private readonly LineEditor _editor = new();
        private readonly InputHistory _inputs = new();
        private readonly InteractiveSession _session = new();
        private readonly Explanation _explanation = new();
        private readonly CommandLineRunner _runner;
        private readonly InputAnalyzer _analyzer;
        private readonly InteractiveScreen _screen;
        private readonly FrameWriter _writer;

        /// <param name="strings">Строки интерфейса.</param>
        /// <param name="output">Куда пишутся кадры: каждый кадр сбрасывается в него целиком.</param>
        public InteractiveApp(DiceCommandStrings strings, TextWriter output)
        {
            _strings = strings.Interactive;

            DiceCommand root = new(strings, _history);
            root.Add(new ExitCommand(_strings, _session));
            _runner = new CommandLineRunner(root, _history);
            _analyzer = new CommandLineAnalyzer(root, strings.Expression);

            _screen = new InteractiveScreen(_history, _editor, _analyzer, _explanation, _strings);
            _writer = new FrameWriter(output, new AnsiSpanFormat(Theme.Default));

            _history.Begin();
            _history.Write(TextBlock.Of(_strings.Welcome, Style.Muted));
        }

        /// <summary>Идёт ли ещё сеанс: его заканчивают Ctrl+C на пустой строке и команда exit.</summary>
        public bool IsRunning => _session.IsRunning;

        /// <summary>Набираемая строка.</summary>
        public string Input => _editor.Text;

        /// <summary>Курсор в набираемой строке.</summary>
        public int InputCursor => _editor.Cursor;

        /// <summary>
        /// Строка и курсор целиком: так их передаёт поле ввода, которое редактирует сама система (экранная клавиатура
        /// телефона с подсказками и своим курсором).
        /// </summary>
        public void Edit(string input, int cursor) =>
            _editor.Replace(input, cursor);

        /// <summary>
        /// Нажатие в клетку экрана: в строке ввода ставит туда курсор, как касание текста на телефоне. Клетка — из
        /// последнего нарисованного кадра.
        /// </summary>
        public void Tap(CursorPosition cell)
        {
            if (_screen.TryLocateInput(cell, out int position))
                _editor.MoveTo(position);
        }

        public void Draw(ScreenSize size) =>
            _writer.Draw(_screen.Compose(size));

        /// <summary>Историю к более старому выводу, как PageDown, но на заданное число строк.</summary>
        public void ScrollDown(int lines) =>
            _history.ScrollDown(lines);

        /// <summary>Историю к более свежему выводу, как PageUp, но на заданное число строк.</summary>
        public void ScrollUp(int lines) =>
            _history.ScrollUp(lines);

        public void Press(ConsoleKeyInfo key)
        {
            bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;

            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    Submit();
                    break;

                case ConsoleKey.C when control:
                    if (_editor.Text.Length > 0)
                        _editor.Clear();
                    else
                        _session.Stop();
                    break;

                case ConsoleKey.Escape:
                    _editor.Clear();
                    break;

                case ConsoleKey.Tab:
                    TabCompletion.Apply(_editor, _analyzer.Analyze(_editor.Text, _editor.Cursor).Completions);
                    break;

                case ConsoleKey.Backspace:
                    _editor.Backspace();
                    break;

                case ConsoleKey.Delete:
                    _editor.Delete();
                    break;

                case ConsoleKey.LeftArrow when control:
                    _editor.WordLeft();
                    break;

                case ConsoleKey.RightArrow when control:
                    _editor.WordRight();
                    break;

                case ConsoleKey.LeftArrow:
                    _editor.Left();
                    break;

                case ConsoleKey.RightArrow:
                    _editor.Right();
                    break;

                case ConsoleKey.Home:
                    _editor.Home();
                    break;

                case ConsoleKey.End:
                    _editor.End();
                    break;

                case ConsoleKey.UpArrow:
                    if (_inputs.TryPrevious(_editor.Text, out string previous))
                        _editor.Replace(previous);
                    break;

                case ConsoleKey.DownArrow:
                    if (_inputs.TryNext(out string next))
                        _editor.Replace(next);
                    break;

                case ConsoleKey.PageUp:
                    _history.ScrollUp(Math.Max(1, _screen.HistoryHeight - 1));
                    break;

                case ConsoleKey.PageDown:
                    _history.ScrollDown(Math.Max(1, _screen.HistoryHeight - 1));
                    break;

                default:
                    if (!char.IsControl(key.KeyChar))
                        _editor.Insert(key.KeyChar);
                    break;
            }
        }

        /// <summary>
        /// Выполняет строку, если её можно выполнить; у недописанной показывает, почему нельзя, а ошибка и так видна.
        /// </summary>
        private void Submit()
        {
            string line = _editor.Text;

            switch (_analyzer.Analyze(line, _editor.Cursor))
            {
                case RunnableInput runnable:
                    _editor.Clear();
                    _inputs.Add(line);

                    // a record of its own, which starts with the echo that keeps the highlighting of the input
                    _history.Begin();
                    _history.Write(new TextBlock(runnable.Input.Prepend(new Span(_strings.Prompt, Style.Muted)).ToArray()));
                    _runner.Run(line);
                    break;

                case UnfinishedInput unfinished:
                    _explanation.Show(line, unfinished.Explanation);
                    break;
            }
        }
    }

    /// <summary>Идёт ли ещё сеанс: его заканчивают Ctrl+C и команда exit.</summary>
    internal sealed class InteractiveSession
    {
        public bool IsRunning { get; private set; } = true;

        public void Stop() =>
            IsRunning = false;
    }

    /// <summary>Команда exit: есть только в интерактивном режиме.</summary>
    internal sealed class ExitCommand : Command
    {
        public ExitCommand(InteractiveStrings strings, InteractiveSession session) : base("exit", strings.ExitDescription)
        {
            Aliases.Add("quit");
            SetAction(_ => session.Stop());
        }
    }
}
