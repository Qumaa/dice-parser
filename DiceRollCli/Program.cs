using System;
using System.CommandLine;
using System.Text;
using DiceRoll.Rendering;

namespace DiceRoll
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            BlockPrinter printer = BlockPrinter.ForConsole();
            DiceCommand root = new(new DiceCommandStrings(), printer);

            // todo: start the interactive mode here
            root.SetAction(_ => printer.Write(TextBlock.Plain(DiceCommandStrings.WIP)));

            return root.Parse(args).Invoke(new InvocationConfiguration());
        }
    }
}
