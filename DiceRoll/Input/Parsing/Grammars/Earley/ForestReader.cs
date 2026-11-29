using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Собирает деревья из распознанного леса. Именно здесь применяются отношения:
    /// фильтр «кто может быть чьим прямым потомком» и предпочтения между прочтениями одного участка.
    /// Деревья запоминаются для каждого узла леса, поэтому общие поддеревья строятся один раз.
    /// </summary>
    internal sealed class ForestReader
    {
        /// <summary>Сколько прочтений хранить на узел: дальше это уже неоднозначность, а не полезные варианты.</summary>
        public const int MaxTrees = 32;

        private static readonly List<SyntaxNode[]> EmptyPrefix = new() { Array.Empty<SyntaxNode>() };

        private readonly Grammar _grammar;
        private readonly string _input;
        private readonly bool _enforceRelations;

        private readonly Dictionary<ForestNode, List<SyntaxNode>> _trees = new();
        private readonly Dictionary<Item, List<SyntaxNode[]>> _sequences = new();
        private readonly HashSet<ForestNode> _visitingNodes = new();
        private readonly HashSet<Item> _visitingItems = new();

        /// <param name="enforceRelations">
        /// false — собрать и запрещённые отношениями прочтения (нужно, чтобы объяснить ошибку).
        /// </param>
        public ForestReader(Grammar grammar, string input, bool enforceRelations)
        {
            _grammar = grammar;
            _input = input;
            _enforceRelations = enforceRelations;
        }

        public List<SyntaxNode> Trees(ForestNode node)
        {
            if (_trees.TryGetValue(node, out List<SyntaxNode> cached))
                return cached;

            // a cycle in the grammar (A -> B -> A): don't unroll it
            if (!_visitingNodes.Add(node))
                return new List<SyntaxNode>();

            List<SyntaxNode> result = node switch
            {
                TokenForestNode token => new List<SyntaxNode>
                {
                    new TokenNode(token.Terminal.Matcher, Slice(token.Start, token.End))
                },
                SymbolForestNode symbol => SymbolTrees(symbol),
                _ => throw new ArgumentOutOfRangeException(nameof(node))
            };

            _visitingNodes.Remove(node);
            _trees[node] = result;

            return result;
        }

        public Substring Slice(int start, int end) =>
            new(_input, start, end - start);

        public SyntaxNode GetDefaultTree(OptionalSymbol optional) =>
            _grammar.GetDefaultTree(optional);

        private List<SyntaxNode> SymbolTrees(SymbolForestNode node)
        {
            List<SyntaxNode> result = new();

            foreach (Item completion in node.Completions)
            {
                foreach (SyntaxNode[] children in Sequences(completion))
                {
                    SyntaxNode tree = completion.Production.BuildTree(this, node.Start, node.End, children);

                    // transparent nodes return their child's trees as is, so the same reading
                    // reached through different groups is the same object
                    if (!result.Contains(tree))
                        result.Add(tree);

                    if (result.Count >= MaxTrees)
                        break;
                }

                if (result.Count >= MaxTrees)
                    break;
            }

            ApplyPreferences(result);
            return result;
        }

        /// <summary>Все допустимые наборы детей для пункта с точкой на позиции item.Dot.</summary>
        private List<SyntaxNode[]> Sequences(Item item)
        {
            if (item.Dot == 0)
                return EmptyPrefix;

            if (_sequences.TryGetValue(item, out List<SyntaxNode[]> cached))
                return cached;

            if (!_visitingItems.Add(item))
                return new List<SyntaxNode[]>();

            List<SyntaxNode[]> result = new();
            Production production = item.Production;
            int slot = item.Dot - 1;

            foreach (Link link in item.Links)
            {
                List<SyntaxNode[]> prefixes = Sequences(link.Previous);

                if (prefixes.Count == 0)
                    continue;

                foreach (SyntaxNode child in Trees(link.Child))
                {
                    if (_enforceRelations && !_grammar.Relations.IsAllowed(production, slot, child))
                        continue;

                    foreach (SyntaxNode[] prefix in prefixes)
                    {
                        SyntaxNode[] sequence = new SyntaxNode[item.Dot];
                        Array.Copy(prefix, sequence, slot);
                        sequence[slot] = child;
                        result.Add(sequence);

                        if (result.Count >= MaxTrees)
                            goto done;
                    }
                }
            }

            done:
            _visitingItems.Remove(item);
            _sequences[item] = result;

            return result;
        }

        private void ApplyPreferences(List<SyntaxNode> trees)
        {
            if (trees.Count < 2)
                return;

            List<SyntaxNode> losers = trees
                .Where(t => t is RuleNode loser &&
                            trees.Any(u => u is RuleNode winner && _grammar.Relations.Prefers(winner.RuleId, loser.RuleId)))
                .ToList();

            foreach (SyntaxNode loser in losers)
                trees.Remove(loser);
        }
    }
}
