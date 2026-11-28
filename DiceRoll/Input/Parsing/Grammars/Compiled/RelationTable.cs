using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Отношения между конкретными правилами, вычисленные один раз при сборке грамматики:
    /// объявления над группами раскрываются до правил, конфликты разрешаются по специфичности,
    /// затем строится транзитивное замыкание. Для каждого ограничения запоминается, откуда оно взялось.
    /// </summary>
    internal sealed class RelationTable
    {
        private readonly IReadOnlyList<NonTerminal> _nonTerminals;
        private readonly Ordering _tighter;
        private readonly Ordering _prefer;
        private readonly Dictionary<(int Parent, int Child), string> _forbiddenLast;
        private readonly Dictionary<(int Parent, int Child), string> _forbiddenFirst;

        private RelationTable(IReadOnlyList<NonTerminal> nonTerminals, Ordering tighter, Ordering prefer,
            Dictionary<(int, int), string> forbiddenLast, Dictionary<(int, int), string> forbiddenFirst)
        {
            _nonTerminals = nonTerminals;
            _tighter = tighter;
            _prefer = prefer;
            _forbiddenLast = forbiddenLast;
            _forbiddenFirst = forbiddenFirst;
        }

        /// <summary>Может ли дерево <paramref name="child"/> стоять в позиции <paramref name="slot"/> продукции.</summary>
        public bool IsAllowed(Production parent, int slot, SyntaxNode child) =>
            parent.Owner is not RuleSymbol ||
            child.RuleId < 0 ||
            Explain(parent.Owner.Index, slot, parent.Length, child) is null;

        /// <summary>Почему <paramref name="child"/> не может стоять в позиции <paramref name="slot"/>, или null, если может.</summary>
        public string Explain(int parent, int slot, int slotCount, SyntaxNode child)
        {
            int childId = child.RuleId;
            string parentName = _nonTerminals[parent].Name;
            string childName = _nonTerminals[childId].Name;

            if (_tighter.Has(parent, childId) && CanBeMisread(slot, slotCount, child))
                return $"'{parentName}' binds tighter than '{childName}' ({_tighter.Reason(parent, childId)})";

            if (slot == slotCount - 1 && _forbiddenLast.TryGetValue((parent, childId), out string left))
                return $"'{childName}' can't be the last element of '{parentName}' ({left})";

            if (slot == 0 && _forbiddenFirst.TryGetValue((parent, childId), out string right))
                return $"'{childName}' can't be the first element of '{parentName}' ({right})";

            return null;
        }

        /// <summary>
        /// Более слабый узел можно ошибочно прочесть внутри более сильного, только если он открыт в сторону
        /// оператора родителя: в последней позиции — если начинается с операнда (инфикс, постфикс),
        /// в первой — если заканчивается операндом (инфикс, префикс). Узел в средней позиции окружён токенами
        /// родителя, а закрытый узел (скобки, литералы по краям) разделить нельзя — там отношение не применяется.
        /// Так «2d6 sum : 3» читается, хотя sum слабее «:»: у постфикса справа нечего забрать.
        /// </summary>
        private static bool CanBeMisread(int slot, int slotCount, SyntaxNode child) =>
            (slot == slotCount - 1 && StartsWithOperand(child)) ||
            (slot == 0 && EndsWithOperand(child));

        private static bool StartsWithOperand(SyntaxNode node) =>
            node.Children.Count > 0 && node.Children[0] is not TokenNode;

        private static bool EndsWithOperand(SyntaxNode node) =>
            node.Children.Count > 0 && node.Children[node.Children.Count - 1] is not TokenNode;

        public bool Prefers(int preferred, int other) =>
            _prefer.Has(preferred, other);

        public static RelationTable Build(GrammarDefinition definition, Dictionary<string, NonTerminal> named,
            List<NonTerminal> nonTerminals, List<string> errors)
        {
            Expander expander = new(named, errors);
            string NameOf(int index) => nonTerminals[index].Name;

            Ordering tighter = Ordering.Resolve("Tighter", definition.Tighter, expander, nonTerminals.Count, NameOf, errors);
            Ordering prefer = Ordering.Resolve("Prefer", definition.Preferences, expander, nonTerminals.Count, NameOf, errors);

            Dictionary<(int, int), string> forbiddenLast = new();
            Dictionary<(int, int), string> forbiddenFirst = new();

            foreach ((string[] names, bool left) in definition.Associativity)
            {
                int[] rules = names
                    .Select(expander.Expand)
                    .Where(x => x is not null)
                    .SelectMany(x => x.Keys)
                    .Distinct()
                    .ToArray();

                string declaration = $"{(left ? "LeftAssociative" : "RightAssociative")}({string.Join(", ", names)})";
                Dictionary<(int, int), string> target = left ? forbiddenLast : forbiddenFirst;

                foreach (int parent in rules)
                foreach (int child in rules)
                    target.TryAdd((parent, child), declaration);
            }

            return new RelationTable(nonTerminals, tighter, prefer, forbiddenLast, forbiddenFirst);
        }

        /// <summary>Раскрывает имя до конкретных правил с глубиной вложенности в группы.</summary>
        internal sealed class Expander
        {
            private readonly Dictionary<string, NonTerminal> _named;
            private readonly List<string> _errors;
            private readonly Dictionary<string, Dictionary<int, int>> _cache = new();

            public Expander(Dictionary<string, NonTerminal> named, List<string> errors)
            {
                _named = named;
                _errors = errors;
            }

            public Dictionary<int, int> Expand(string name)
            {
                if (_cache.TryGetValue(name, out Dictionary<int, int> cached))
                    return cached;

                if (!_named.TryGetValue(name, out NonTerminal root))
                {
                    _errors.Add($"Relation references unknown name '{name}'.");
                    return _cache[name] = null;
                }

                Dictionary<int, int> depths = new();
                HashSet<NonTerminal> visited = new() { root };
                Queue<(NonTerminal, int)> queue = new();
                queue.Enqueue((root, 0));

                while (queue.Count > 0)
                {
                    (NonTerminal current, int depth) = queue.Dequeue();

                    if (current is RuleSymbol)
                    {
                        depths.TryAdd(current.Index, depth);
                        continue;
                    }

                    foreach (Production production in current.Productions)
                    foreach (NonTerminal member in production.Symbols.OfType<NonTerminal>())
                        if (visited.Add(member))
                            queue.Enqueue((member, depth + 1));
                }

                return _cache[name] = depths;
            }
        }

        /// <summary>Строгий порядок над правилами: «a над b» вместе с объяснением, откуда это следует.</summary>
        private sealed class Ordering
        {
            private readonly bool[,] _order;
            private readonly string[,] _reasons;

            private Ordering(int size)
            {
                _order = new bool[size, size];
                _reasons = new string[size, size];
            }

            public bool Has(int over, int under) =>
                _order[over, under];

            public string Reason(int over, int under) =>
                _reasons[over, under];

            private readonly struct Candidate
            {
                // depths are oriented by the pair: Low is the rule with the smaller index
                public readonly int LowDepth;
                public readonly int HighDepth;
                public readonly int Winner;
                public readonly string Declaration;

                public Candidate(int lowDepth, int highDepth, int winner, string declaration)
                {
                    LowDepth = lowDepth;
                    HighDepth = highDepth;
                    Winner = winner;
                    Declaration = declaration;
                }

                public bool Dominates(in Candidate other) =>
                    LowDepth <= other.LowDepth && HighDepth <= other.HighDepth &&
                    (LowDepth < other.LowDepth || HighDepth < other.HighDepth);
            }

            public static Ordering Resolve(string relation, List<(string Over, string Under)> declarations,
                Expander expander, int size, Func<int, string> nameOf, List<string> errors)
            {
                Dictionary<(int, int), List<Candidate>> candidates = new();

                foreach ((string over, string under) in declarations)
                {
                    Dictionary<int, int> overRules = expander.Expand(over);
                    Dictionary<int, int> underRules = expander.Expand(under);

                    if (overRules is null || underRules is null)
                        continue;

                    string declaration = $"{relation}({over}, {under})";

                    foreach ((int x, int dx) in overRules)
                    foreach ((int y, int dy) in underRules)
                    {
                        if (x == y)
                            continue;

                        (int, int) key = x < y ? (x, y) : (y, x);
                        Candidate candidate = x < y
                            ? new Candidate(dx, dy, x, declaration)
                            : new Candidate(dy, dx, x, declaration);

                        if (!candidates.TryGetValue(key, out List<Candidate> list))
                            candidates[key] = list = new List<Candidate>();

                        list.Add(candidate);
                    }
                }

                Ordering ordering = new(size);

                foreach (((int low, int high), List<Candidate> list) in candidates)
                {
                    List<Candidate> mostSpecific = list
                        .Where(c => !list.Any(o => o.Dominates(in c)))
                        .ToList();

                    int winner = mostSpecific[0].Winner;

                    if (mostSpecific.Any(c => c.Winner != winner))
                    {
                        string conflicting = string.Join(", ", mostSpecific.Select(c => c.Declaration).Distinct());
                        errors.Add(
                            $"Conflicting {relation} relations between '{nameOf(low)}' and '{nameOf(high)}': " +
                            $"{conflicting}. Declare a more specific relation for this pair.");
                        continue;
                    }

                    int loser = winner == low ? high : low;
                    ordering._order[winner, loser] = true;
                    ordering._reasons[winner, loser] = mostSpecific[0].Declaration;
                }

                ordering.Close(nameOf);

                List<string> cyclic = Enumerable.Range(0, size).Where(i => ordering._order[i, i]).Select(nameOf).ToList();

                if (cyclic.Count > 0)
                    errors.Add($"{relation} relations form a cycle involving: {string.Join(", ", cyclic)}.");

                return ordering;
            }

            /// <summary>Транзитивное замыкание (Уоршелл).</summary>
            private void Close(Func<int, string> nameOf)
            {
                int size = _order.GetLength(0);

                for (int k = 0; k < size; k++)
                for (int i = 0; i < size; i++)
                {
                    if (!_order[i, k])
                        continue;

                    for (int j = 0; j < size; j++)
                    {
                        if (!_order[k, j] || _order[i, j])
                            continue;

                        _order[i, j] = true;
                        _reasons[i, j] = $"transitively: '{nameOf(i)}' over '{nameOf(k)}' over '{nameOf(j)}'";
                    }
                }
            }
        }
    }
}
