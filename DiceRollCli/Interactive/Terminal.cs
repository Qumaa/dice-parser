using System;
using System.IO;
using System.Text;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    internal sealed record ScreenSize(int Width, int Height);

    internal sealed record CursorPosition(int Row, int Column);

    /// <summary>
    /// Консоль на время интерактивного режима: альтернативный буфер (как у less или htop), Ctrl+C как обычная
    /// клавиша и буферизованный вывод, который сбрасывается кадром целиком. При закрытии всё возвращается как было.
    /// </summary>
    internal sealed class Terminal : IDisposable
    {
        private const string Csi = "\u001b[";
        private const string EnterAlternateBuffer = Csi + "?1049h";
        private const string LeaveAlternateBuffer = Csi + "?1049l";
        private const string ShowCursor = Csi + "?25h";

        private readonly bool _treatedControlCAsInput;

        public TextWriter Output { get; }

        public ScreenSize Size => new(Console.WindowWidth, Console.WindowHeight);

        private Terminal(TextWriter output)
        {
            Output = output;

            _treatedControlCAsInput = Console.TreatControlCAsInput;
            Console.TreatControlCAsInput = true;

            Output.Write(EnterAlternateBuffer);
            Output.Flush();
        }

        public static bool TryOpen(out Terminal terminal)
        {
            if (Console.IsInputRedirected || Console.IsOutputRedirected || !VirtualTerminal.TryEnable())
            {
                terminal = null;
                return false;
            }

            // one write per frame instead of the autoflushing Console.Out
            terminal = new Terminal(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)));
            return true;
        }

        public bool TryReadKey(out ConsoleKeyInfo key)
        {
            if (!Console.KeyAvailable)
            {
                key = default;
                return false;
            }

            key = Console.ReadKey(intercept: true);
            return true;
        }

        public void Dispose()
        {
            Output.Write(LeaveAlternateBuffer);
            Output.Write(ShowCursor);
            Output.Flush();

            Console.TreatControlCAsInput = _treatedControlCAsInput;
        }
    }
}
