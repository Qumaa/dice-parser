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

            _definition.Rules.Add(new RuleDeclaration(name, pattern));
            return this;
        }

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

            _definition.Tighter.Add(new OrderDeclaration(tighter, looser));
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

            _definition.Preferences.Add(new OrderDeclaration(preferred, over));
            return this;
        }

        /// <summary>Узел из этого набора не может стоять последним элементом другого узла из этого же набора.</summary>
        public GrammarBuilder LeftAssociative(params string[] names) =>
            Associative(new LeftAssociativity(Validated(names)));

        /// <summary>Узел из этого набора не может стоять первым элементом другого узла из этого же набора.</summary>
        public GrammarBuilder RightAssociative(params string[] names) =>
            Associative(new RightAssociativity(Validated(names)));

        public Grammar Build() =>
            GrammarCompiler.Compile(_definition.Clone());

        internal GrammarBuilder Clone() =>
            new(_definition);

        private GrammarBuilder Associative(AssociativityDeclaration declaration)
        {
            _definition.Associativity.Add(declaration);
            return this;
        }

        private static string[] Validated(string[] names)
        {
            ArgumentNullException.ThrowIfNull(names);

            foreach (string name in names)
                ValidateName(name);

            return names;
        }

        /// <summary>
        /// Имя варианта перегрузки (<see cref="GrammarBuilderExtensions.Overloaded"/>): полная сигнатура или, если все
        /// её места одного типа, только этот тип (так называются варианты, когда все сигнатуры одной длины).
        /// </summary>
        public static string OverloadName(string name, params string[] signature)
        {
            OverloadSignature typed = new(signature);
            return new OverloadNaming(name, new[] { typed }).VariantOf(typed).Name;
        }

        internal static void ValidateName(string name)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            if (name.Contains('#'))
                throw new ArgumentException($"'{name}': '#' is reserved for generated names.", nameof(name));
        }
    }

    internal sealed class GrammarDefinition
    {
        public readonly List<RuleDeclaration> Rules = new();
        public readonly Dictionary<string, List<string>> Groups = new();
        public readonly List<string> GroupOrder = new();
        public readonly List<OrderDeclaration> Tighter = new();
        public readonly List<OrderDeclaration> Preferences = new();
        public readonly List<AssociativityDeclaration> Associativity = new();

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
