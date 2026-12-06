using System;
using System.CommandLine;
using System.Text;
using DiceRoll.Interactive;
using DiceRoll.Localization;
using DiceRoll.Rendering;

namespace DiceRoll
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            // todo: choose from the config file once there is one
            Locale locale = EnglishLocale.Instance;
            locale.Apply();

            DiceCommand root = new(locale.Strings, BlockPrinter.ForConsole());

            // "dice" alone: the interactive mode
            root.SetAction(_ => InteractiveMode.Run(locale.Strings));

            return root.Parse(args).Invoke(new InvocationConfiguration());
        }
    }
}
