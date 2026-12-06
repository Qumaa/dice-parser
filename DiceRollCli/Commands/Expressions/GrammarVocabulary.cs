using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Expressions;
using DiceRoll.Parsing.Grammars;
using DiceRoll.Rendering;

namespace DiceRoll
{
    /// <summary>
    /// Как называть и описывать элементы языка на языке интерфейса: техническое имя правила → читаемое имя из
    /// описания языка → его перевод.
    /// </summary>
    internal sealed class GrammarVocabulary
    {
        private readonly ExpressionLanguage _language;
        private readonly ExpressionStrings _strings;

        public ExpressionStrings Strings => _strings;

        public GrammarVocabulary(ExpressionLanguage language, ExpressionStrings strings)
        {
            _language = language;
            _strings = strings;
        }

        public string NameOf(string rule) =>
            _strings.Names.Of(_language.Names.Of(rule));

        public string NameOfType(Type type) =>
            _strings.Names.Of(_language.Names.OfType(type));

        /// <summary>Описание варианта перегрузки («max&lt;seq&gt;»), а без него — правила («max») или его читаемого имени.</summary>
        public bool TryDescribe(string rule, out string description) =>
            TryDescribe(Keys(rule), out description);

        /// <summary>
        /// Описание литерала внутри правила («when_true_false :» — «иначе»), а без него — самого правила.
        /// </summary>
        public bool TryDescribe(string rule, string literal, out string description)
        {
            string general = rule.Split('<')[0];
            IEnumerable<string> keys = new[] { $"{rule} {literal}", $"{general} {literal}" }.Concat(Keys(rule));

            return TryDescribe(keys, out description);
        }

        private IEnumerable<string> Keys(string rule)
        {
            string general = rule.Split('<')[0];
            return new[] { rule, general, _language.Names.Of(rule), _language.Names.Of(general) };
        }

        private bool TryDescribe(IEnumerable<string> keys, out string description)
        {
            foreach (string key in keys)
                if (_strings.Descriptions.TryGet(key, out description))
                    return true;

            description = null;
            return false;
        }

        /// <summary>
        /// Строки подсказки для ожидаемых токенов: слева — написания через запятую (или имя, если написаний нет),
        /// справа — описание. По строке на каждое разное описание: у «-» это и минус числа, и вычитание.
        /// </summary>
        public IReadOnlyList<ColumnsRow> Suggestions(IEnumerable<ExpectedToken> tokens)
        {
            List<ColumnsRow> rows = new();

            foreach (ExpectedToken token in tokens)
            foreach (string rule in token.WantedBy)
            {
                // a literal is described by its first spelling: "s" stands for "s, sum, summation, total"
                IReadOnlyList<string> spellings = token.Terminal.Completions(string.Empty, null);
                string literal = spellings.Count > 0 ? spellings[0] : string.Empty;

                ColumnsRow row = token.Completions.Count > 0
                    ? new ColumnsRow(
                        new Span(string.Join(", ", token.Completions), Style.Keyword),
                        new Span(TryDescribe(rule, literal, out string description) ? description : NameOf(rule), Style.Muted))
                    : new ColumnsRow(
                        new Span(NameOf(rule), Style.Value),
                        new Span(TryDescribe(rule, out string about) ? about : string.Empty, Style.Muted));

                if (!rows.Any(x => x.Left.Text == row.Left.Text && x.Right.Text == row.Right.Text))
                    rows.Add(row);
            }

            return rows;
        }
    }
}
