using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Languages
{
    /// <summary>
    /// Базовый язык: правила, группы, разрешение неоднозначностей и читаемые имена для сообщений об ошибках.
    /// Результат разбора — грамматическое дерево; что из него строить, решает каждый язык сам
    /// (выражение строится целиком, из конфига можно вынуть только имя параметра и значение).
    /// <para>
    /// Средства, нужные только цепочкам операторов (приоритеты уровнями, ассоциативность, перегрузки по типам),
    /// здесь не показаны: они есть у движка и доступны языкам поверх этого через <see cref="Engine"/>.
    /// </para>
    /// </summary>
    public sealed class LanguageBuilder
    {
        private readonly List<NameDeclaration> _names;

        /// <summary>Движок со всеми его возможностями — для построителей поверх этого.</summary>
        internal GrammarBuilder Engine { get; }

        public LanguageBuilder() : this(new GrammarBuilder(), new List<NameDeclaration>()) { }

        private LanguageBuilder(GrammarBuilder grammar, List<NameDeclaration> names)
        {
            Engine = grammar;
            _names = names;
        }

        /// <inheritdoc cref="GrammarBuilder.Rule"/>
        public LanguageBuilder Rule(string name, Pattern pattern)
        {
            Engine.Rule(name, pattern);
            return this;
        }

        /// <inheritdoc cref="GrammarBuilder.Group"/>
        public LanguageBuilder Group(string name, params string[] members)
        {
            Engine.Group(name, members);
            return this;
        }

        /// <inheritdoc cref="GrammarBuilder.Prefer"/>
        public LanguageBuilder Prefer(string preferred, string over)
        {
            Engine.Prefer(preferred, over);
            return this;
        }

        /// <inheritdoc cref="GrammarBuilder.Tighter"/>
        public LanguageBuilder Tighter(string tighter, string looser)
        {
            Engine.Tighter(tighter, looser);
            return this;
        }

        /// <summary>
        /// Читаемое имя правила или группы для сообщений об ошибках. Имя группы получают правила и группы внутри неё,
        /// у которых нет своего (ближайшая группа побеждает). С <paramref name="inherit"/> = false имя относится
        /// только к самой группе, и через неё имена других групп тоже не передаются.
        /// </summary>
        public LanguageBuilder Name(string ruleOrGroup, string readableName, bool inherit = true)
        {
            System.ArgumentException.ThrowIfNullOrEmpty(ruleOrGroup);
            System.ArgumentException.ThrowIfNullOrEmpty(readableName);

            _names.RemoveAll(x => x.Target == ruleOrGroup);
            _names.Add(new NameDeclaration(ruleOrGroup, readableName, inherit));
            return this;
        }

        internal LanguageBuilder Clone() =>
            new(Engine.Clone(), new List<NameDeclaration>(_names));

        public Language Build()
        {
            Grammar grammar = Engine.Build();
            return new Language(grammar, new ReadableNames(grammar, _names), Clone());
        }

        internal readonly struct NameDeclaration
        {
            public readonly string Target;
            public readonly string Name;
            public readonly bool Inherit;

            public NameDeclaration(string target, string name, bool inherit)
            {
                Target = target;
                Name = name;
                Inherit = inherit;
            }
        }
    }
}
