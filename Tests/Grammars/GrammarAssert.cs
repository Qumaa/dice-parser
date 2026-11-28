namespace Tests.Grammars
{
    using DiceRoll.Input.Parsing.Grammars;

    internal static class GrammarAssert
    {
        /// <summary>Разбирает ввод и требует ровно одно прочтение.</summary>
        public static SyntaxNode Tree(this Grammar grammar, string input, string start,
            GrammarContext? context = null)
        {
            ParseResult result = grammar.Parse(input, start, context);

            if (result is not DefiniteResult definite)
                throw new AssertFailedException($"'{input}' as {start}: {result}");

            return definite.Tree;
        }

        public static void Reads(this Grammar grammar, string input, string start, string expected,
            GrammarContext? context = null) =>
            Assert.AreEqual(expected, grammar.Tree(input, start, context).ToString(), $"'{input}' as {start}");

        public static ErrorResult Fails(this Grammar grammar, string input, string start,
            GrammarContext? context = null)
        {
            ParseResult result = grammar.Parse(input, start, context);

            if (result is not ErrorResult error)
                throw new AssertFailedException($"'{input}' as {start} was expected to fail, got: {result}");

            return error;
        }

        public static TError FailsWith<TError>(this Grammar grammar, string input, string start,
            GrammarContext? context = null) where TError : ParseError
        {
            ParseError error = grammar.Fails(input, start, context).Error;

            if (error is not TError typed)
                throw new AssertFailedException(
                    $"'{input}' as {start}: expected {typeof(TError).Name}, got {error.GetType().Name}: {error}");

            return typed;
        }

        public static AmbiguousResult IsAmbiguous(this Grammar grammar, string input, string start)
        {
            ParseResult result = grammar.Parse(input, start);

            if (result is not AmbiguousResult ambiguous)
                throw new AssertFailedException($"'{input}' as {start} was expected to be ambiguous, got: {result}");

            return ambiguous;
        }
    }
}
