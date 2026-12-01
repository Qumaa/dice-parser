using System;
using System.CommandLine;
using System.Text;

namespace DiceRoll
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            return new DiceCommand(new DiceCommandStrings())
                .Parse(args)
                .Invoke(new InvocationConfiguration());
        }
    }
}
