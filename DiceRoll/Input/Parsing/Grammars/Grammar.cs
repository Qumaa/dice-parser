using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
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
