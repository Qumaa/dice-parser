using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Набор объявлений грамматики. Порядок объявлений не важен: все имена разрешаются в <see cref="Build"/>.
    /// </summary>
    public sealed class GrammarBuilder
    {
        private readonly GrammarDefinition _definition;

        public GrammarBuilder() =>
            _definition = new GrammarDefinition();

        internal GrammarBuilder(GrammarDefinition definition) =>
            _definition = definition.Clone();

        /// <summary>Именованное правило. <see cref="Pattern.Any"/> на верхнем уровне задаёт его альтернативы.</summary>
        public GrammarBuilder Rule(string name, Pattern pattern)
        {
            ValidateName(name);
            ArgumentNullException.ThrowIfNull(pattern);

            if (_definition.Rules.Any(x => x.Name == name))
                throw new ArgumentException($"Rule '{name}' is already declared.", nameof(name));

            _definition.Rules.Add((name, pattern));
            return this;
        }

        /// <summary>
        /// Одно правило в нескольких вариантах — по одному на каждый тип из <paramref name="types"/>.
        /// <paramref name="pattern"/> получает тип и строит паттерн, в котором этот тип можно использовать
        /// несколько раз: так все такие места гарантированно будут одного типа (например, обе ветви
        /// «bool ? T : T»).
        /// <para>
        /// Вариант называется <c>name&lt;тип&gt;</c> (см. <see cref="OverloadName"/>) и добавляется в группу
        /// результата — по умолчанию в группу самого типа. Все варианты также собираются в группу
        /// <paramref name="name"/>, так что отношения можно объявлять как для всех вариантов сразу, так и для одного.
        /// </para>
        /// </summary>
        /// <param name="resultGroup">
        /// В какую группу добавить вариант для данного типа; null — не добавлять никуда.
        /// По умолчанию — в группу самого типа.
        /// </param>
        /// <param name="preferInOrder">
        /// Если один и тот же текст читается несколькими вариантами (например, значение входит сразу в два типа),
        /// предпочесть тот, чей тип указан раньше.
        /// </param>
        public GrammarBuilder Overloaded(string name, IEnumerable<string> types, Func<string, Pattern> pattern,
            Func<string, string> resultGroup = null, bool preferInOrder = false)
        {
            ValidateName(name);
            ArgumentNullException.ThrowIfNull(types);
            ArgumentNullException.ThrowIfNull(pattern);

            string[] typeList = types.Distinct().ToArray();

            if (typeList.Length == 0)
                throw new ArgumentException("At least one type is required.", nameof(types));

            string[] overloads = new string[typeList.Length];

            for (int i = 0; i < typeList.Length; i++)
            {
                string type = typeList[i];
                ValidateName(type);

                overloads[i] = OverloadName(name, type);
                Rule(overloads[i], pattern(type) ?? throw new ArgumentException(
                    $"The pattern of '{overloads[i]}' is null.", nameof(pattern)));

                string group = resultGroup is null ? type : resultGroup(type);

                if (group is not null)
                    Group(group, overloads[i]);
            }

            Group(name, overloads);

            if (preferInOrder)
                for (int i = 0; i < overloads.Length; i++)
                for (int j = i + 1; j < overloads.Length; j++)
                    Prefer(overloads[i], overloads[j]);

            return this;
        }

        /// <summary>Имя варианта правила, созданного <see cref="Overloaded"/>.</summary>
        public static string OverloadName(string name, string type) =>
            $"{name}<{type}>";

        /// <summary>
        /// Создаёт группу или добавляет участников в существующую. Участником может быть правило или другая группа.
        /// Группа прозрачна: в дереве разбора её узла нет, есть только узел участника.
        /// </summary>
        public GrammarBuilder Group(string name, params string[] members)
        {
            ValidateName(name);
            ArgumentNullException.ThrowIfNull(members);

            if (!_definition.Groups.TryGetValue(name, out List<string> list))
            {
                list = new List<string>();
                _definition.Groups.Add(name, list);
                _definition.GroupOrder.Add(name);
            }

            foreach (string member in members)
            {
                ValidateName(member);

                if (!list.Contains(member))
                    list.Add(member);
            }

            return this;
        }

        /// <summary>
        /// <paramref name="tighter"/> связывает сильнее, чем <paramref name="looser"/>: узел из
        /// <paramref name="looser"/> не может быть прямым потомком узла из <paramref name="tighter"/>.
        /// Отношение транзитивно. При пересечении объявлений побеждает более специфичное.
        /// </summary>
        public GrammarBuilder Tighter(string tighter, string looser)
        {
            ValidateName(tighter);
            ValidateName(looser);

            _definition.Tighter.Add((tighter, looser));
            return this;
        }

        /// <summary>Сокращение: каждый уровень связывает сильнее следующего (от самого сильного к самому слабому).</summary>
        public GrammarBuilder Precedence(params string[] levels)
        {
            ArgumentNullException.ThrowIfNull(levels);

            for (int i = 0; i + 1 < levels.Length; i++)
                Tighter(levels[i], levels[i + 1]);

            return this;
        }

        /// <summary>
        /// Если один и тот же участок текста читается и как <paramref name="preferred"/>, и как <paramref name="over"/>,
        /// остаётся только <paramref name="preferred"/>.
        /// </summary>
        public GrammarBuilder Prefer(string preferred, string over)
        {
            ValidateName(preferred);
            ValidateName(over);

            _definition.Preferences.Add((preferred, over));
            return this;
        }

        /// <summary>Узел из этого набора не может стоять последним элементом другого узла из этого же набора.</summary>
        public GrammarBuilder LeftAssociative(params string[] names) =>
            Associative(names, left: true);

        /// <summary>Узел из этого набора не может стоять первым элементом другого узла из этого же набора.</summary>
        public GrammarBuilder RightAssociative(params string[] names) =>
            Associative(names, left: false);

        public Grammar Build() =>
            GrammarCompiler.Compile(_definition.Clone());

        private GrammarBuilder Associative(string[] names, bool left)
        {
            ArgumentNullException.ThrowIfNull(names);

            foreach (string name in names)
                ValidateName(name);

            _definition.Associativity.Add((names.ToArray(), left));
            return this;
        }

        private static void ValidateName(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            if (name.Contains('#'))
                throw new ArgumentException($"'{name}': '#' is reserved for generated names.", nameof(name));
        }
    }

    internal sealed class GrammarDefinition
    {
        public readonly List<(string Name, Pattern Pattern)> Rules = new();
        public readonly Dictionary<string, List<string>> Groups = new();
        public readonly List<string> GroupOrder = new();
        public readonly List<(string Over, string Under)> Tighter = new();
        public readonly List<(string Over, string Under)> Preferences = new();
        public readonly List<(string[] Names, bool Left)> Associativity = new();

        public GrammarDefinition Clone()
        {
            GrammarDefinition clone = new();

            clone.Rules.AddRange(Rules);
            clone.GroupOrder.AddRange(GroupOrder);

            foreach ((string name, List<string> members) in Groups)
                clone.Groups.Add(name, members.ToList());

            clone.Tighter.AddRange(Tighter);
            clone.Preferences.AddRange(Preferences);
            clone.Associativity.AddRange(Associativity);

            return clone;
        }
    }
}
