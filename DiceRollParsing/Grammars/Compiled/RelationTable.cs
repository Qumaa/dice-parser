using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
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
        private readonly Dictionary<(int Parent, int Child), List<AssociativityDeclaration>> _associativity;
        private readonly Dictionary<ProductionSlot, SlotExclusion> _exclusions;

        private RelationTable(IReadOnlyList<NonTerminal> nonTerminals, Ordering tighter, Ordering prefer,
            Dictionary<(int, int), List<AssociativityDeclaration>> associativity,
            Dictionary<ProductionSlot, SlotExclusion> exclusions)
        {
            _nonTerminals = nonTerminals;
            _tighter = tighter;
            _prefer = prefer;
            _associativity = associativity;
            _exclusions = exclusions;
        }

        /// <summary>Может ли дерево <paramref name="child"/> стоять в позиции <paramref name="slot"/> продукции.</summary>
        public bool IsAllowed(Production parent, int slot, SyntaxNode child) =>
            parent is not RuleProduction production ||
            child is not RuleNode rule ||
            !TryExplain(production, slot, rule, out _);

        /// <summary>Почему <paramref name="child"/> не может стоять в позиции <paramref name="slot"/>; false — может.</summary>
        public bool TryExplain(RuleProduction production, int slot, RuleNode child, out RelationViolation violation)
        {
            int parent = production.Owner.Index;
            int slotCount = production.Length;
            int childId = child.RuleId;
            string parentName = _nonTerminals[parent].Name;
            string childName = _nonTerminals[childId].Name;

            if (_tighter.Has(parent, childId) && CanBeMisread(slot, slotCount, child))
            {
                violation = new PrecedenceViolation(parentName, childName, _tighter.Reason(parent, childId));
                return true;
            }

            if (_associativity.TryGetValue((parent, childId), out List<AssociativityDeclaration> declarations) &&
                declarations.FirstOrDefault(x => x.Forbids(slot, slotCount)) is { } declaration)
            {
                violation = new AssociativityViolation(parentName, childName, declaration);
                return true;
            }

            if (_exclusions.TryGetValue(new ProductionSlot(production.Id, slot), out SlotExclusion exclusion) &&
                exclusion.Rules.Contains(childId))
            {
                violation = new ExclusionViolation(parentName, childName, exclusion.Names);
                return true;
            }

            violation = null;
            return false;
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
            List<NonTerminal> nonTerminals, List<ExcludedSlot> excludedSlots, List<string> errors)
        {
            Expander expander = new(named, errors);
            string NameOf(int index) => nonTerminals[index].Name;

            Ordering tighter = Ordering.Resolve("Tighter", definition.Tighter, expander, nonTerminals.Count, NameOf, errors);
            Ordering prefer = Ordering.Resolve("Prefer", definition.Preferences, expander, nonTerminals.Count, NameOf, errors);

            Dictionary<(int, int), List<AssociativityDeclaration>> associativity = new();

            foreach (AssociativityDeclaration declaration in definition.Associativity)
            {
                int[] rules = declaration.Names
                    .SelectMany(x => expander.TryExpand(x, out Dictionary<int, int> depths) ? depths.Keys : Enumerable.Empty<int>())
                    .Distinct()
                    .ToArray();

                foreach (int parent in rules)
                foreach (int child in rules)
                {
                    if (!associativity.TryGetValue((parent, child), out List<AssociativityDeclaration> list))
                        associativity[(parent, child)] = list = new List<AssociativityDeclaration>();

                    list.Add(declaration);
                }
            }

            Dictionary<ProductionSlot, SlotExclusion> exclusions = new();

            foreach (ExcludedSlot excluded in excludedSlots)
            {
                ProductionSlot key = new(excluded.Production.Id, excluded.Slot);
                HashSet<int> rules = excluded.Names
                    .SelectMany(x => expander.TryExpand(x, out Dictionary<int, int> depths) ? depths.Keys : Enumerable.Empty<int>())
                    .ToHashSet();

                exclusions[key] = exclusions.TryGetValue(key, out SlotExclusion existing)
                    ? existing.With(rules, excluded.Names)
                    : new SlotExclusion(rules, excluded.Names);
            }

            return new RelationTable(nonTerminals, tighter, prefer, associativity, exclusions);
        }

        /// <summary>Позиция в конкретной продукции.</summary>
        private readonly struct ProductionSlot : IEquatable<ProductionSlot>
        {
            private readonly int _production;
            private readonly int _slot;

            public ProductionSlot(int production, int slot)
            {
                _production = production;
                _slot = slot;
            }

            public bool Equals(ProductionSlot other) =>
                _production == other._production && _slot == other._slot;

            public override bool Equals(object obj) =>
                obj is ProductionSlot other && Equals(other);

            public override int GetHashCode() =>
                HashCode.Combine(_production, _slot);
        }

        /// <summary>Правила, которые не могут стоять на позиции, и имена, через которые их запретили.</summary>
        private sealed class SlotExclusion
        {
            public IReadOnlySet<int> Rules { get; }

            public IReadOnlyList<string> Names { get; }

            public SlotExclusion(IEnumerable<int> rules, IEnumerable<string> names)
            {
                Rules = rules.ToHashSet();
                Names = names.ToArray();
            }

            public SlotExclusion With(IEnumerable<int> rules, IEnumerable<string> names) =>
                new(Rules.Concat(rules), Names.Concat(names).Distinct());
        }

        /// <summary>Раскрывает имя до конкретных правил с глубиной вложенности в группы.</summary>
        internal sealed class Expander
        {
            private readonly Dictionary<string, NonTerminal> _named;
            private readonly List<string> _errors;
            private readonly Dictionary<string, Dictionary<int, int>> _cache = new();
            private readonly HashSet<string> _unknown = new();

            public Expander(Dictionary<string, NonTerminal> named, List<string> errors)
            {
                _named = named;
                _errors = errors;
            }

            /// <summary>Правила внутри <paramref name="name"/> с глубиной; false (с ошибкой сборки), если имени нет.</summary>
            public bool TryExpand(string name, out Dictionary<int, int> depths)
            {
                if (_cache.TryGetValue(name, out depths))
                    return true;

                if (!_named.TryGetValue(name, out NonTerminal root))
                {
                    if (_unknown.Add(name))
                        _errors.Add($"Relation references unknown name '{name}'.");

                    return false;
                }

                depths = new Dictionary<int, int>();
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

                _cache[name] = depths;
                return true;
            }
        }

        /// <summary>Строгий порядок над правилами: «a над b» вместе с объяснением, откуда это следует.</summary>
        private sealed class Ordering
        {
            private readonly bool[,] _order;
            private readonly OrderReason[,] _reasons;

            private Ordering(int size)
            {
                _order = new bool[size, size];
                _reasons = new OrderReason[size, size];
            }

            public bool Has(int over, int under) =>
                _order[over, under];

            public OrderReason Reason(int over, int under) =>
                _reasons[over, under];

            private readonly struct Candidate
            {
                // depths are oriented by the pair: Low is the rule with the smaller index
                public readonly int LowDepth;
                public readonly int HighDepth;
                public readonly int Winner;
                public readonly DeclaredOrder Declaration;

                public Candidate(int lowDepth, int highDepth, int winner, DeclaredOrder declaration)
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

            public static Ordering Resolve(string relation, List<OrderDeclaration> declarations,
                Expander expander, int size, Func<int, string> nameOf, List<string> errors)
            {
                Dictionary<(int, int), List<Candidate>> candidates = new();

                foreach (OrderDeclaration order in declarations)
                {
                    // both sides are expanded so that each unknown name is reported
                    bool overKnown = expander.TryExpand(order.Over, out Dictionary<int, int> overRules);
                    bool underKnown = expander.TryExpand(order.Under, out Dictionary<int, int> underRules);

                    if (!overKnown || !underKnown)
                        continue;

                    DeclaredOrder declaration = new(relation, order.Over, order.Under);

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
                        string conflicting = string.Join(", ", mostSpecific.Select(c => c.Declaration.Format(DisplayNames.Technical)).Distinct());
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
                        _reasons[i, j] = new TransitiveOrder(nameOf(i), nameOf(k), nameOf(j));
                    }
                }
            }
        }
    }
}
