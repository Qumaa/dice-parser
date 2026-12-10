using System;
using System.Threading;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>
    /// Интерактивный режим в консоли: цикл «прочитать клавиши → нарисовать кадр». Всё в одном потоке: пока клавиш нет,
    /// цикл раз в несколько миллисекунд сверяет размер окна, потому что события об этом .NET на Windows не даёт.
    /// </summary>
    internal sealed class InteractiveMode
    {
        private static readonly TimeSpan IdleDelay = TimeSpan.FromMilliseconds(16);

        private readonly Terminal _terminal;
        private readonly InteractiveApp _app;

        private InteractiveMode(Terminal terminal, DiceCommandStrings strings)
        {
            _terminal = terminal;
            _app = new InteractiveApp(strings, terminal.Output);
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
            ScreenSize drawn = new(0, 0);

            while (_app.IsRunning)
            {
                bool pressed = false;

                // everything typed so far, at once: a paste must not redraw the screen for every character
                while (_app.IsRunning && _terminal.TryReadKey(out ConsoleKeyInfo key))
                {
                    _app.Press(key);
                    pressed = true;
                }

                ScreenSize size = _terminal.Size;

                if (pressed || size != drawn)
                {
                    _app.Draw(size);
                    drawn = size;
                }
                else
                {
                    Thread.Sleep(IdleDelay);
                }
            }
        }
    }
}
