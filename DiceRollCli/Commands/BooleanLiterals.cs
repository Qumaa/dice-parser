using DiceRoll.Parsing.Expressions;

namespace DiceRoll
{
    /// <summary>Логические значения в выводе — литералами грамматики, а не через bool.ToString() («True»).</summary>
    internal static class BooleanLiterals
    {
        public static string Of(Binary value) =>
            Of(value.Value);

        public static string Of(bool value) =>
            value ? DiceLanguage.True : DiceLanguage.False;
    }
}
