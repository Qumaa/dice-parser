using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Parsing.Grammars
{
    /// <summary>
    /// Собранная грамматика. Неизменяема: расширение в рантайме делается через <see cref="Extend"/>,
    /// которое возвращает построитель с копией всех объявлений.
    /// </summary>
    public sealed class Grammar
    {
        /// <summary>Сколько отброшенных прочтений показывать в <see cref="RelationError"/>.</summary>
        private const int MaxRejectedReadings = 4;

        private readonly GrammarDefinition _definition;
        private readonly Dictionary<string, NonTerminal> _named;
        private readonly HashSet<OptionalSymbol> _resolvingDefaults = new();

        internal readonly RelationTable Relations;
        internal readonly IReadOnlyList<NonTerminal> NonTerminals;

        public IEnumerable<string> Rules => _named.Values.OfType<RuleSymbol>().Select(x => x.Name);

        public IEnumerable<string> Groups => _named.Values.OfType<GroupSymbol>().Select(x => x.Name);

        internal Grammar(GrammarDefinition definition, Dictionary<string, NonTerminal> named,
            IReadOnlyList<NonTerminal> nonTerminals, RelationTable relations)
        {
            _definition = definition;
            _named = named;
            NonTerminals = nonTerminals;
            Relations = relations;
        }

        /// <summary>Новый построитель, содержащий все объявления этой грамматики. Сама грамматика не меняется.</summary>
        public GrammarBuilder Extend() =>
            new(_definition);

        /// <param name="input">Текст целиком. Пробельные символы по краям игнорируются.</param>
        /// <param name="start">Правило или группа, которой должен соответствовать весь текст.</param>
        /// <param name="context">Источник строк для динамических терминалов.</param>
        public ParseResult Parse(string input, string start, GrammarContext context = null)
        {
            ArgumentNullException.ThrowIfNull(input);

            if (!_named.TryGetValue(start ?? string.Empty, out NonTerminal symbol))
                throw new ArgumentException($"Unknown rule or group '{start}'.", nameof(start));

            return Parse(input, symbol, context);
        }

        private ParseResult Parse(string input, NonTerminal start, GrammarContext context)
        {
            if (input.All(char.IsWhiteSpace))
                return new ErrorResult(input, new EmptyInputError(input));

            EarleyRecognizer recognizer = new(input, context);

            int from = recognizer.SkipLayout(0);
            int to = input.Length;

            while (to > from && char.IsWhiteSpace(input[to - 1]))
                to--;

            SymbolForestNode root = recognizer.Recognize(start, from, to);

            // read up to the end, yet nothing started earlier can take its last part
            if (root is null && recognizer.ExpectedPosition >= to &&
                recognizer.TryFindDeadEnd(to, out int deadEnd, out string rule))
                return new ErrorResult(input, new DeadEndError(input, start.Name, deadEnd, rule));

            if (root is null)
                return new ErrorResult(input, new SyntaxError(
                    input,
                    start.Name,
                    Math.Max(0, recognizer.ExpectedPosition),
                    recognizer.Expected,
                    recognizer.LongestReading(start, from, to)
                    ));

            List<SyntaxNode> trees = new ForestReader(this, input, enforceRelations: true).Trees(root);

            return trees.Count switch
            {
                0 => new ErrorResult(input, ExplainRejection(input, start, root)),
                1 => new DefiniteResult(input, trees[0]),
                _ => new AmbiguousResult(input, trees)
            };
        }

        /// <summary>
        /// Что может стоять в <paramref name="position"/>: токены, которые продолжают ввод до этой позиции
        /// (текст после неё не учитывается), и продолжения слова, начатого перед ней. Отсортированы в порядке
        /// объявления правил, которые их ждут.
        /// </summary>
        public IReadOnlyList<ExpectedToken> Expect(string input, int position, string start,
            GrammarContext context = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentOutOfRangeException.ThrowIfNegative(position);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(position, input.Length);

            if (!_named.TryGetValue(start ?? string.Empty, out NonTerminal symbol))
                throw new ArgumentException($"Unknown rule or group '{start}'.", nameof(start));

            string prefix = input.Substring(0, position);
            EarleyRecognizer recognizer = new(prefix, context);
            recognizer.Recognize(symbol, recognizer.SkipLayout(0), prefix.Length);

            // a word that is being typed may be the beginning of a longer token: "su" of "sum"
            int wordStart = position;
            while (wordStart > 0 && !char.IsWhiteSpace(prefix[wordStart - 1]))
                wordStart--;

            // every rule declares its own literals, so the same '?' of several rules is one token: by position and text
            Dictionary<string, ExpectedTokenBuilder> found = new();

            foreach (PendingScan scan in recognizer.PendingScans(wordStart, position))
            {
                Terminal terminal = scan.Terminal.Matcher;
                IReadOnlyList<string> completions = terminal.Completions(prefix.Substring(scan.Position), context);

                // before the cursor only a token that the typed text can still turn into
                if (scan.Position < position && completions.Count is 0)
                    continue;

                // right after the text, without a space: only what its joins let touch it ("15d", not "15max")
                if (scan.Position == position && position > 0 && !char.IsWhiteSpace(prefix[position - 1]))
                {
                    char before = prefix[position - 1];

                    if (completions.Count > 0)
                    {
                        completions = completions.Where(x => scan.Joins.Any(join => join.CanTouch(before, x[0]))).ToArray();

                        if (completions.Count is 0)
                            continue;
                    }
                    else if (!scan.Joins.Any(join => terminal.MayTouch(join, before)))
                    {
                        continue;
                    }
                }

                string key = $"{scan.Position}:{terminal.Description}";

                if (!found.TryGetValue(key, out ExpectedTokenBuilder builder))
                    found.Add(key, builder = new ExpectedTokenBuilder(scan));

                builder.Want(scan.Rule, RuleOrder(scan.Rule), completions);
            }

            return found.Values.OrderBy(x => x.Order).Select(x => x.Build()).ToArray();
        }

        /// <summary>
        /// Участки ввода, распознанные целиком как правила из <paramref name="rules"/> при разборе от
        /// <paramref name="start"/>: самые длинные, не пересекающиеся. Годится и для недописанного ввода: всё,
        /// что распознано до места ошибки.
        /// </summary>
        public IReadOnlyList<RecognizedRule> Recognize(string input, string start, IReadOnlyCollection<string> rules,
            GrammarContext context = null)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(rules);

            if (!_named.TryGetValue(start ?? string.Empty, out NonTerminal symbol))
                throw new ArgumentException($"Unknown rule or group '{start}'.", nameof(start));

            EarleyRecognizer recognizer = new(input, context);
            recognizer.Recognize(symbol, recognizer.SkipLayout(0), input.Length);

            List<RecognizedRule> chosen = new();

            foreach (RecognizedRule rule in recognizer.Recognized(rules).OrderByDescending(x => x.Length).ThenBy(x => x.Start))
                if (!chosen.Any(x => x.Start < rule.End && rule.Start < x.End))
                    chosen.Add(rule);

            return chosen.OrderBy(x => x.Start).ToArray();
        }

        /// <summary>
        /// Участки ввода, которые читаются как терминалы грамматики: самый длинный терминал с каждой позиции.
        /// Не требует, чтобы ввод разбирался, поэтому годится для подсветки недописанного или ошибочного ввода.
        /// </summary>
        public IReadOnlyList<LexicalToken> Scan(string input, GrammarContext context = null)
        {
            ArgumentNullException.ThrowIfNull(input);

            Terminal[] terminals = NonTerminals
                .SelectMany(x => x.Productions)
                .SelectMany(x => x.Symbols)
                .OfType<TerminalSymbol>()
                .Select(x => x.Matcher)
                .Distinct()
                .ToArray();

            List<LexicalToken> tokens = new();
            int position = 0;

            while (position < input.Length)
            {
                if (char.IsWhiteSpace(input[position]))
                {
                    position++;
                    continue;
                }

                Substring remaining = new(input, position, input.Length - position);
                LexicalToken longest = null;

                foreach (Terminal terminal in terminals)
                {
                    int length = terminal.Match(in remaining, context);

                    if (length > 0 && (longest is null || length > longest.Length))
                        longest = new LexicalToken(position, length, terminal);
                }

                if (longest is null)
                {
                    position++;
                    continue;
                }

                tokens.Add(longest);
                position = longest.End;
            }

            return tokens;
        }

        private int RuleOrder(string rule) =>
            _named.TryGetValue(rule, out NonTerminal symbol) ? symbol.Index : int.MaxValue;

        /// <summary>Один ожидаемый токен (терминал в позиции) и все правила, которые его ждут.</summary>
        private sealed class ExpectedTokenBuilder
        {
            private readonly PendingScan _scan;
            private readonly List<string> _completions = new();
            private readonly List<string> _wantedBy = new();

            public int Order { get; private set; } = int.MaxValue;

            public ExpectedTokenBuilder(PendingScan scan) =>
                _scan = scan;

            /// <summary>Ещё одно правило ждёт этот токен; написания, которые подходят ему, добавляются к прочим.</summary>
            public void Want(string rule, int order, IEnumerable<string> completions)
            {
                if (!_wantedBy.Contains(rule))
                    _wantedBy.Add(rule);

                foreach (string completion in completions)
                    if (!_completions.Contains(completion))
                        _completions.Add(completion);

                Order = Math.Min(Order, order);
            }

            public ExpectedToken Build() =>
                new(_scan.Terminal.Matcher, _scan.Position, _completions.ToArray(), _wantedBy.ToArray());
        }

        /// <summary>Собирает прочтения без учёта отношений и находит в каждом первое нарушение.</summary>
        private RelationError ExplainRejection(string input, NonTerminal start, SymbolForestNode root)
        {
            List<RejectedReading> readings = new();

            foreach (SyntaxNode tree in new ForestReader(this, input, enforceRelations: false).Trees(root))
            {
                if (!TryFindViolation(tree, tree, out RejectedReading reading))
                    continue;

                readings.Add(reading);

                if (readings.Count == MaxRejectedReadings)
                    break;
            }

            return new RelationError(input, start.Name, readings.ToArray());
        }

        private bool TryFindViolation(SyntaxNode tree, SyntaxNode node, out RejectedReading reading)
        {
            for (int i = 0; i < node.Children.Count; i++)
            {
                SyntaxNode child = node.Children[i];

                if (node is RuleNode parent && child is RuleNode rule &&
                    Relations.TryExplain(parent.RuleId, i, parent.Children.Count, rule, out RelationViolation reason))
                {
                    reading = new RejectedReading(tree, parent, child, reason);
                    return true;
                }

                if (TryFindViolation(tree, child, out reading))
                    return true;
            }

            reading = null;
            return false;
        }

        /// <summary>Прямые участники группы (правила и группы); false, если это не группа.</summary>
        internal bool TryGetMembers(string group, out IReadOnlyList<string> members)
        {
            members = _named.TryGetValue(group, out NonTerminal symbol) && symbol is GroupSymbol
                ? symbol.Productions.Select(x => ((NonTerminal)x.Symbols[0]).Name).ToArray()
                : null;

            return members is not null;
        }

        /// <summary>
        /// Правило — само себя, группа — все правила, входящие в неё (в том числе через вложенные группы);
        /// false, если такого имени нет.
        /// </summary>
        internal bool TryExpandToRules(string name, out IReadOnlyList<string> rules)
        {
            if (!_named.TryGetValue(name, out NonTerminal root))
            {
                rules = null;
                return false;
            }

            List<string> found = new();
            HashSet<NonTerminal> visited = new() { root };
            Queue<NonTerminal> queue = new();
            queue.Enqueue(root);

            while (queue.Count > 0)
            {
                NonTerminal current = queue.Dequeue();

                if (current is RuleSymbol)
                {
                    found.Add(current.Name);
                    continue;
                }

                foreach (NonTerminal member in current.Productions.SelectMany(x => x.Symbols).OfType<NonTerminal>())
                    if (visited.Add(member))
                        queue.Enqueue(member);
            }

            rules = found;
            return true;
        }

        /// <summary>
        /// Сколько аргументов (всех элементов, кроме литералов) у каждой альтернативы правила.
        /// Именно столько детей без литералов будет у его <see cref="RuleNode"/>.
        /// </summary>
        internal IEnumerable<int> ArgumentCounts(string rule) =>
            _named.TryGetValue(rule, out NonTerminal symbol) && symbol is RuleSymbol
                ? symbol.Productions
                    .Select(p => p.Symbols.Count(s => s is not TerminalSymbol { Matcher: { IsLiteral: true } }))
                    .Distinct()
                : Enumerable.Empty<int>();

        internal SyntaxNode GetDefaultTree(OptionalSymbol optional) =>
            optional.DefaultTree ?? ResolveDefault(optional, null);

        internal SyntaxNode ResolveDefault(OptionalSymbol optional, List<string> errors)
        {
            if (optional.DefaultTree is not null || optional.DefaultValue is null)
                return optional.DefaultTree;

            if (!_resolvingDefaults.Add(optional))
            {
                errors?.Add($"Default value '{optional.DefaultValue}' in '{optional.DeclaredIn}' depends on itself.");
                return null;
            }

            ParseResult result = Parse(optional.DefaultValue, optional.DefaultSource, null);
            _resolvingDefaults.Remove(optional);

            if (result is not DefiniteResult definite)
            {
                errors?.Add($"Default value '{optional.DefaultValue}' in '{optional.DeclaredIn}' " +
                            $"doesn't match its pattern: {result}");
                return null;
            }

            return optional.DefaultTree = definite.Tree;
        }
    }
}
