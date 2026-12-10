namespace DiceRoll
{
    /// <summary>Тексты об устройстве выражения: ошибки, имена и описания элементов языка.</summary>
    public abstract class ExpressionStrings
    {
        public abstract GrammarNames Names { get; }

        public abstract GrammarDescriptions Descriptions { get; }

        public abstract string EmptyInput { get; }

        public abstract string UnexpectedEnd { get; }

        /// <param name="found">Неподходящий символ, как он есть во вводе.</param>
        public abstract string Unexpected(string found);

        /// <summary>Заголовок списка того, что подошло бы на месте ошибки.</summary>
        public abstract string Expected { get; }

        /// <summary>«'1 + 2' само по себе — выражение, но '3' после него не подходит».</summary>
        public abstract string ReadsAlone(string prefix, string start, string rest);

        /// <summary>Участок не может стоять здесь, потому что его родитель связывает сильнее.</summary>
        public abstract string BindsTighter(string text, string parent, string child);

        /// <summary>Участок не может стоять с этой стороны такого же оператора (ассоциативность).</summary>
        public abstract string CantNest(string text, string parent, string child);

        /// <summary>Участок не может стоять на этом месте родителя: оно закрыто для таких узлов (Except).</summary>
        public abstract string Excluded(string text, string parent, string child);

        public abstract string MissingHandler(string rule);

        public abstract string ArgumentType(string rule, string expected, string text, string actual);

        public abstract string HandlerFailed(string rule, string message);

        public abstract string UnsupportedArgument(string rule, string text);

        public abstract string Ambiguous(int readings);

        /// <summary>Конец ввода сам по себе стоять здесь не может, только начинать что-то длиннее: «5 + true».</summary>
        public abstract string DeadEnd(string text, string name);

        /// <summary>Заголовок списка того, чем такой конец можно продолжить.</summary>
        public abstract string ContinuesWith { get; }
    }

    /// <summary>
    /// Имена элементов языка. Ключ — читаемое имя из описания языка («negation»), поэтому несколько технических
    /// правил с одним читаемым именем (not, negate) переводятся одной строкой.
    /// </summary>
    public abstract class GrammarNames
    {
        public abstract string Of(string readableName);
    }

    /// <summary>
    /// Описания элементов языка для подсказок. Ключ — техническое имя: вариант перегрузки («max&lt;seq&gt;»),
    /// правило («max») или, для общего описания нескольких правил, читаемое имя («condition»).
    /// </summary>
    public abstract class GrammarDescriptions
    {
        public abstract bool TryGet(string key, out string description);
    }
}
