using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Languages
{
    /// <summary>
    /// Читаемые имена из <see cref="LanguageBuilder.Name"/>. Правило или группа без своего имени получает имя
    /// ближайшей группы, в которую входит; группы с inherit = false своё имя не раздают и не пропускают через себя
    /// чужое. Без имени остаётся техническое.
    /// </summary>
    internal sealed class ReadableNames : DisplayNames
    {
        private readonly Dictionary<string, string> _names = new();

        public ReadableNames(Grammar grammar, IReadOnlyCollection<LanguageBuilder.NameDeclaration> declarations)
        {
            HashSet<string> declared = new(declarations.Select(x => x.Target));
            HashSet<string> boundaries = new(declarations.Where(x => !x.Inherit).Select(x => x.Target));
            Dictionary<string, int> inheritedDepth = new();

            foreach (LanguageBuilder.NameDeclaration declaration in declarations)
                _names[declaration.Target] = declaration.Name;

            foreach (LanguageBuilder.NameDeclaration declaration in declarations.Where(x => x.Inherit))
            foreach (GroupMember member in Members(grammar, declaration.Target, boundaries))
            {
                if (declared.Contains(member.Name))
                    continue;

                if (inheritedDepth.TryGetValue(member.Name, out int existing) && existing <= member.Depth)
                    continue;

                inheritedDepth[member.Name] = member.Depth;
                _names[member.Name] = declaration.Name;
            }
        }

        public override string Of(string ruleOrGroup) =>
            _names.TryGetValue(ruleOrGroup, out string name) ? name : ruleOrGroup;

        /// <summary>Правила и группы внутри группы (с глубиной), не заходя в группы-границы.</summary>
        private static IEnumerable<GroupMember> Members(Grammar grammar, string group,
            IReadOnlySet<string> boundaries)
        {
            HashSet<string> visited = new() { group };
            Queue<GroupMember> queue = new();
            queue.Enqueue(new GroupMember(group, 0));

            while (queue.Count > 0)
            {
                GroupMember current = queue.Dequeue();

                if (!grammar.TryGetMembers(current.Name, out IReadOnlyList<string> members))
                    continue;

                foreach (string member in members)
                {
                    if (boundaries.Contains(member) || !visited.Add(member))
                        continue;

                    GroupMember found = new(member, current.Depth + 1);
                    yield return found;
                    queue.Enqueue(found);
                }
            }
        }

        /// <summary>Правило или группа внутри группы и глубина вложенности (1 — прямой участник).</summary>
        private readonly struct GroupMember
        {
            public readonly string Name;
            public readonly int Depth;

            public GroupMember(string name, int depth)
            {
                Name = name;
                Depth = depth;
            }
        }
    }
}
