using System.Collections.Generic;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Состояние, от которого зависит разбор: словарь, известный только в момент разбора
    /// (например, имена объявленных переменных). Грамматика обращается к нему через
    /// динамические терминалы (<see cref="Pattern.Dynamic"/>), каждый со своей категорией.
    /// </summary>
    public abstract class GrammarContext
    {
        /// <summary>
        /// Строки, которые сейчас допустимы для категории <paramref name="category"/>
        /// (например, для категории "int" — имена целочисленных переменных).
        /// </summary>
        public abstract IEnumerable<string> GetCandidates(string category);
    }
}
