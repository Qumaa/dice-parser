using System.CommandLine;
using System.IO;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>
    /// Выполняет набранную строку как команду интерактивного режима: то же дерево команд, что и в командной строке,
    /// только без «dice» в начале. Справка и ошибки разбора опций, которые System.CommandLine пишет текстом,
    /// тоже становятся блоками.
    /// </summary>
    internal sealed class CommandLineRunner
    {
        private readonly DiceCommand _root;
        private readonly BlockOutput _output;

        public CommandLineRunner(DiceCommandStrings strings, BlockOutput output)
        {
            _root = new DiceCommand(strings, output);
            _output = output;
        }

        public void Run(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return;

            StringWriter text = new();
            StringWriter errors = new();

            _root.Parse(line).Invoke(new InvocationConfiguration { Output = text, Error = errors });

            // System.CommandLine reports the errors first, then the help that explains them
            WriteCaptured(errors, Style.Error);
            WriteCaptured(text, Style.Plain);
        }

        private void WriteCaptured(StringWriter writer, Style style)
        {
            string captured = writer.ToString().TrimEnd();

            if (captured.Length > 0)
                _output.Write(new PreformattedBlock(captured, style));
        }
    }
}
