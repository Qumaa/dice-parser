using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Алгоритм Эрли над символами ввода (без отдельного лексера). Для каждой позиции хранится набор пунктов
    /// «продукция, сколько прочитано, где началась». Три операции:
    /// predict — ожидаем нетерминал → добавляем его продукции с текущей позиции;
    /// scan — ожидаем терминал → сопоставляем текст и переходим дальше;
    /// complete — продукция дочитана → продвигаем всех, кто ждал её в позиции её начала.
    /// Каждое продвижение запоминает ссылку (предыдущий пункт, распознанный ребёнок) — из этих ссылок
    /// потом собираются деревья.
    /// </summary>
    internal sealed class EarleyRecognizer
    {
        private readonly string _input;
        private readonly int _length;
        private readonly GrammarContext _context;
        private readonly EarleySet[] _sets;
        private readonly Dictionary<(int Symbol, int Start, int End), SymbolForestNode> _nodes = new();
        private readonly Dictionary<(int Terminal, int Start), TokenForestNode> _tokens = new();

        // terminal description -> rules that wanted it at the furthest failed position
        private readonly Dictionary<string, List<string>> _expected = new();
        private readonly List<string> _expectedOrder = new();
        private int _expectedPosition = -1;

        public int ExpectedPosition => _expectedPosition;

        public IReadOnlyList<ExpectedTerminal> Expected =>
            _expectedOrder.Select(x => new ExpectedTerminal(x, _expected[x].ToArray())).ToArray();

        public EarleyRecognizer(string input, GrammarContext context)
        {
            _input = input;
            _length = input.Length;
            _context = context;
            _sets = new EarleySet[_length + 1];
        }

        private NonTerminal _start;
        private int _from;

        public SymbolForestNode Recognize(NonTerminal start, int from, int to)
        {
            _start = start;
            _from = from;

            Predict(GetSet(from), start);

            for (int position = from; position <= _length; position++)
                if (_sets[position] is { } set)
                    Process(set);

            return Find(start, from, to);
        }

        /// <summary>Конец самого длинного участка, начинающегося в <paramref name="from"/> и читаемого как <paramref name="symbol"/>.</summary>
        public int LongestReading(NonTerminal symbol, int from, int before)
        {
            for (int end = before - 1; end > from; end--)
                if (Find(symbol, from, end) is not null)
                    return end;

            return -1;
        }

        /// <summary>
        /// Терминалы, которые чего-то ждали в позициях с <paramref name="from"/> по <paramref name="to"/> включительно,
        /// удачно или нет, и правила, которые их ждали.
        /// </summary>
        public IEnumerable<PendingScan> PendingScans(int from, int to)
        {
            for (int position = from; position <= to && position <= _length; position++)
            {
                if (_sets[position] is not { } set)
                    continue;

                foreach (Item item in set.Items)
                    if (!item.IsComplete && item.Next is TerminalSymbol terminal)
                        yield return new PendingScan(position, terminal, item.Production.Owner.DeclaredIn,
                            EntryJoins(set, item));
            }
        }

        /// <summary>
        /// Ввод не дочитан, но его конец — законченное правило, которое ни одна начатая раньше конструкция не взяла
        /// себе: оно здесь годится только как начало чего-то длиннее («5 + true» — true может лишь начать «true ? 1»).
        /// </summary>
        public bool TryFindDeadEnd(int to, out int start, out string rule)
        {
            start = -1;
            rule = null;

            foreach (SymbolForestNode node in _nodes.Values)
                if (node.End == to && node.Start > _from && node.Symbol is RuleSymbol symbol &&
                    (start < 0 || node.Start < start))
                {
                    start = node.Start;
                    rule = symbol.Name;
                }

            if (start < 0)
                return false;

            int tail = start;

            for (int position = to; position <= _length; position++)
                if (_sets[position] is { } set && set.Items.Any(x => x.Origin < tail))
                    return false;

            return true;
        }

        /// <summary>Законченные правила из <paramref name="rules"/>: где и как распознан каждый участок.</summary>
        public IEnumerable<RecognizedRule> Recognized(IReadOnlyCollection<string> rules) =>
            _nodes.Values
                .Where(x => x.Symbol is RuleSymbol rule && rules.Contains(rule.Name))
                .Select(x => new RecognizedRule(x.Start, x.End - x.Start, ((RuleSymbol)x.Symbol).Name));

        /// <summary>
        /// Какими стыками можно попасть к следующему символу пункта: стык перед ним в продукции, а для первого
        /// символа — стыки тех мест, откуда правило было предсказано.
        /// </summary>
        private IReadOnlyCollection<Join> EntryJoins(EarleySet set, Item item)
        {
            HashSet<Join> joins = new();
            CollectEntryJoins(set, item, new HashSet<NonTerminal>(), joins);
            return joins;
        }

        /// <summary>
        /// Стык перед следующим символом пункта. Если предыдущий элемент ничего не прочёл (пропущенный Optional
        /// в «-?3»), его стык ни к чему не относится — важен тот, что стоял перед ним.
        /// </summary>
        private void CollectEntryJoins(EarleySet set, Item item, HashSet<NonTerminal> visited, HashSet<Join> joins)
        {
            if (item.Dot is 0)
            {
                CollectOwnerJoins(set, item.Production.Owner, visited, joins);
                return;
            }

            foreach (Link link in item.Links)
                if (link.Child.End > link.Child.Start)
                    joins.Add(item.Production.Joins[item.Dot - 1]);
                else
                    CollectEntryJoins(set, link.Previous, visited, joins);
        }

        /// <summary>Стыки мест, откуда правило было предсказано в этой позиции.</summary>
        private void CollectOwnerJoins(EarleySet set, NonTerminal owner, HashSet<NonTerminal> visited, HashSet<Join> joins)
        {
            if (!visited.Add(owner))
                return;

            if (owner == _start && set.Position == _from)
                joins.Add(Join.Beginning);

            if (!set.Waiting.TryGetValue(owner, out List<Item> waiting))
                return;

            foreach (Item item in waiting)
                CollectEntryJoins(set, item, visited, joins);
        }

        public int SkipLayout(int position)
        {
            while (position < _length && char.IsWhiteSpace(_input[position]))
                position++;

            return position;
        }

        public bool IsWordBoundaryViolated(int position) =>
            position > 0 && position < _length &&
            IsWordChar(_input[position - 1]) && IsWordChar(_input[position]);

        private SymbolForestNode Find(NonTerminal symbol, int start, int end)
        {
            _nodes.TryGetValue((symbol.Index, start, end), out SymbolForestNode node);
            return node;
        }

        private void Process(EarleySet set)
        {
            // the list grows while it's being processed: completions of empty rules and zero-width joins
            // add items to the same set
            for (int i = 0; i < set.Items.Count; i++)
            {
                Item item = set.Items[i];

                if (item.IsComplete)
                    Complete(set, item);
                else if (item.Next is TerminalSymbol terminal)
                    Scan(set, item, terminal);
                else
                    Expect(set, item, (NonTerminal)item.Next);
            }
        }

        private void Predict(EarleySet set, NonTerminal symbol)
        {
            if (!set.Predicted.Add(symbol))
                return;

            foreach (Production production in symbol.Productions)
                set.GetOrAdd(production, 0, set.Position);
        }

        private void Expect(EarleySet set, Item item, NonTerminal symbol)
        {
            if (!set.Waiting.TryGetValue(symbol, out List<Item> waiting))
                set.Waiting[symbol] = waiting = new List<Item>();

            waiting.Add(item);
            Predict(set, symbol);

            // the symbol has already been completed here with zero width — the classic Earley pitfall with
            // empty rules: such a completion won't come again, so advance right away
            if (Find(symbol, set.Position, set.Position) is { } empty)
                Advance(item, empty);
        }

        private void Scan(EarleySet set, Item item, TerminalSymbol terminal)
        {
            int position = set.Position;

            if (!_tokens.TryGetValue((terminal.Index, position), out TokenForestNode token))
            {
                Substring remaining = new(_input, position, _length - position);
                int length = terminal.Matcher.Match(in remaining, _context);

                token = length > 0 ? new TokenForestNode(terminal, position, position + length) : null;
                _tokens[(terminal.Index, position)] = token;
            }

            if (token is null)
            {
                RecordExpected(position, terminal, item);
                return;
            }

            Advance(item, token);
        }

        private void Complete(EarleySet set, Item item)
        {
            NonTerminal owner = item.Production.Owner;

            if (Find(owner, item.Origin, set.Position) is { } existing)
            {
                // the parents have already been advanced over this node; they'll see the new derivation through it
                existing.Completions.Add(item);
                return;
            }

            SymbolForestNode node = new(owner, item.Origin, set.Position);
            node.Completions.Add(item);
            _nodes.Add((owner.Index, item.Origin, set.Position), node);

            if (!_sets[item.Origin].Waiting.TryGetValue(owner, out List<Item> waiting))
                return;

            // indexed loop: for zero-width completions the waiting list belongs to the current set
            for (int i = 0; i < waiting.Count; i++)
                Advance(waiting[i], node);
        }

        private void Advance(Item item, ForestNode child)
        {
            Production production = item.Production;
            int dot = item.Dot + 1;
            int position = child.End;

            // joins between elements; an empty element doesn't introduce a join of its own
            if (dot < production.Length && child.End > child.Start)
            {
                position = production.Joins[item.Dot].Cross(this, position);

                if (position < 0)
                    return;
            }

            Item next = GetSet(position).GetOrAdd(production, dot, item.Origin);
            next.Links.Add(new Link(item, child));
        }

        private static bool IsWordChar(char c) =>
            char.IsLetterOrDigit(c) || c == '_';

        private void RecordExpected(int position, TerminalSymbol terminal, Item item)
        {
            if (position > _expectedPosition)
            {
                _expectedPosition = position;
                _expected.Clear();
                _expectedOrder.Clear();
            }

            if (position != _expectedPosition)
                return;

            string description = terminal.Matcher.Description;

            if (!_expected.TryGetValue(description, out List<string> wantedBy))
            {
                _expected[description] = wantedBy = new List<string>();
                _expectedOrder.Add(description);
            }

            string rule = item.Production.Owner.DeclaredIn;

            if (!wantedBy.Contains(rule))
                wantedBy.Add(rule);
        }

        private EarleySet GetSet(int position) =>
            _sets[position] ??= new EarleySet(position);
    }

    /// <summary>Терминал, который ждали в позиции <see cref="Position"/>, и правило, которое его ждало.</summary>
    internal sealed class PendingScan
    {
        public int Position { get; }

        public TerminalSymbol Terminal { get; }

        public string Rule { get; }

        /// <summary>Стыки, которыми терминал присоединяется к тому, что перед ним.</summary>
        public IReadOnlyCollection<Join> Joins { get; }

        public PendingScan(int position, TerminalSymbol terminal, string rule, IReadOnlyCollection<Join> joins)
        {
            Position = position;
            Terminal = terminal;
            Rule = rule;
            Joins = joins;
        }
    }
}
