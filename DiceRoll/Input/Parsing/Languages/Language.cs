using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Languages
{
    /// <summary>
    /// Собранный базовый язык: разбирает ввод в грамматическое дерево. Ошибки в результате называют правила
    /// читаемыми именами языка (<see cref="ErrorResult.Message"/>).
    /// </summary>
    public sealed class Language
    {
        private readonly LanguageBuilder _source;

        public Grammar Grammar { get; }

        public DisplayNames Names { get; }

        internal Language(Grammar grammar, DisplayNames names, LanguageBuilder source)
        {
            Grammar = grammar;
            Names = names;
            _source = source;
        }

        /// <param name="start">Правило или группа, которой должен соответствовать весь ввод.</param>
        public ParseResult Parse(string input, string start, GrammarContext context = null) =>
            Grammar.Parse(input, start, context) switch
            {
                ErrorResult error => error.WithNames(Names),
                var result => result
            };

        /// <summary>Построитель со всеми объявлениями этого языка, включая имена. Сам язык не меняется.</summary>
        public LanguageBuilder Extend() =>
            _source.Clone();
    }
}
