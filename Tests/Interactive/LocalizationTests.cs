namespace Tests.Interactive
{
    using DiceRoll.Localization;
    using DiceRoll.Parsing.Expressions;

    [TestClass]
    public class LocalizationTests
    {
        // every locale the interface can be shown in
        private static readonly Locale[] Locales = { EnglishLocale.Instance };

        [TestMethod]
        public void EveryRuleHasNameAndDescription()
        {
            ExpressionLanguage language = DiceLanguage.Default;

            foreach (Locale locale in Locales)
            {
                GrammarVocabulary vocabulary = new(language, locale.Strings.Expression);

                string[] undescribed = language.Grammar.Rules
                    .Where(x => !vocabulary.TryDescribe(x, out _))
                    .ToArray();
                string[] unnamed = language.Grammar.Rules.Concat(language.Grammar.Groups)
                    .Where(x => string.IsNullOrWhiteSpace(vocabulary.NameOf(x)))
                    .ToArray();

                Assert.AreEqual(0, undescribed.Length, $"{locale.Culture}: no description for {string.Join(", ", undescribed)}");
                Assert.AreEqual(0, unnamed.Length, $"{locale.Culture}: no name for {string.Join(", ", unnamed)}");
            }
        }
    }
}
