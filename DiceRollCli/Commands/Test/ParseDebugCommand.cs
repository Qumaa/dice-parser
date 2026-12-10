using System.CommandLine;
using System.Linq;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>Команда parse-debug в командной строке: собирает <see cref="ParseDebugRequest"/> из аргументов.</summary>
    internal sealed class ParseDebugCommand : Command
    {
        public ParseDebugCommand(ParseDebugCommandStrings strings, DiceExpressionArgument argument,
            BlockOutput output) : base("parse-debug", strings.Description)
        {
            Aliases.Add("pd");
            Add(argument);

            ParseDebugHandler handler = new(strings);

            SetAction(result => output.Write(handler.Handle(new ParseDebugRequest(result.GetValue(argument).ToArray()))));
        }
    }
}
