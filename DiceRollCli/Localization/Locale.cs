using System.Globalization;

namespace DiceRoll.Localization
{
    /// <summary>
    /// Язык интерфейса: строки и культура. Культура задаёт формат чисел и язык встроенных текстов System.CommandLine
    /// (заголовков справки, ошибок опций). Синтаксис языка костей, включая литералы, от неё не зависит.
    /// </summary>
    public abstract class Locale
    {
        public abstract CultureInfo Culture { get; }

        public abstract DiceCommandStrings Strings { get; }

        /// <summary>Делает культуру текущей для всего процесса.</summary>
        public void Apply()
        {
            CultureInfo.DefaultThreadCurrentCulture = Culture;
            CultureInfo.DefaultThreadCurrentUICulture = Culture;
            CultureInfo.CurrentCulture = Culture;
            CultureInfo.CurrentUICulture = Culture;
        }
    }

    public sealed class EnglishLocale : Locale
    {
        public static readonly EnglishLocale Instance = new();

        private EnglishLocale() { }

        public override CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("en-US");

        public override DiceCommandStrings Strings { get; } = new EnglishDiceCommandStrings();
    }
}
