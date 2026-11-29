namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Как называть правила и группы в сообщениях. Сам движок знает только технические имена
    /// (<see cref="Technical"/>); подменить их можно, передав наследника туда, где форматируется сообщение.
    /// </summary>
    public class DisplayNames
    {
        public static readonly DisplayNames Technical = new();

        /// <summary>Имя правила или группы.</summary>
        public virtual string Of(string ruleOrGroup) =>
            ruleOrGroup;
    }
}
