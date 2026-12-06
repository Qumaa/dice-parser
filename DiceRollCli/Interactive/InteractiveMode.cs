using System;
using System.CommandLine;
using System.Linq;
using System.Threading;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Полноэкранный режим: цикл «прочитать клавиши → нарисовать кадр». Всё в одном потоке: пока клавиш нет,
    /// цикл раз в несколько миллисекунд сверяет размер окна, потому что события об этом .NET на Windows не даёт.
    /// </summary>
    internal sealed class InteractiveMode
    {
        private static readonly TimeSpan IdleDelay = TimeSpan.FromMilliseconds(16);

        private readonly Terminal _terminal;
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

        private InteractiveMode(Terminal terminal, DiceCommandStrings strings)
        {
            _terminal = terminal;
            _strings = strings.Interactive;

            DiceCommand root = new(strings, _history);
            root.Add(new ExitCommand(_strings, _session));
            _runner = new CommandLineRunner(root, _history);
            _analyzer = new CommandLineAnalyzer(root, strings.Expression);

            _screen = new InteractiveScreen(_history, _editor, _analyzer, _explanation, _strings);
            _writer = new FrameWriter(terminal.Output, new AnsiSpanFormat(Theme.Default));
        }

        public static int Run(DiceCommandStrings strings)
        {
            if (!Terminal.TryOpen(out Terminal terminal))
            {
                BlockPrinter.ForConsole().Write(TextBlock.Of(strings.Interactive.Unavailable, Style.Error));
                return 1;
            }

            using (terminal)
                new InteractiveMode(terminal, strings).Loop();

            return 0;
        }

        private void Loop()
        {
            _history.Begin();
            _history.Write(TextBlock.Of(_strings.Welcome, Style.Muted));

            ScreenSize drawn = new(0, 0);

            while (_session.IsRunning)
            {
                bool pressed = false;

                // everything typed so far, at once: a paste must not redraw the screen for every character
                while (_session.IsRunning && _terminal.TryReadKey(out ConsoleKeyInfo key))
                {
                    Handle(key);
                    pressed = true;
                }

                ScreenSize size = _terminal.Size;

                if (pressed || size != drawn)
                {
                    _writer.Draw(_screen.Compose(size));
                    drawn = size;
                }
                else
                {
                    Thread.Sleep(IdleDelay);
                }
            }
        }

        private void Handle(ConsoleKeyInfo key)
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
