using System;
using System.CommandLine;
using System.Text;
using DiceRoll.Interactive;
using DiceRoll.Rendering;

namespace DiceRoll
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            DiceCommandStrings strings = new();
            DiceCommand root = new(strings, BlockPrinter.ForConsole());

            // "dice" alone: the interactive mode
            root.SetAction(_ => InteractiveMode.Run(strings));

            return root.Parse(args).Invoke(new InvocationConfiguration());
        }
    }
}
