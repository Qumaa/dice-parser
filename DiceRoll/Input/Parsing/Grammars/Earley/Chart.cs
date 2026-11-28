using System.Collections.Generic;

namespace DiceRoll.Input.Parsing.Grammars
{
    internal sealed class EarleySet
    {
        public readonly int Position;
        public readonly List<Item> Items = new();
        public readonly Dictionary<NonTerminal, List<Item>> Waiting = new();
        public readonly HashSet<NonTerminal> Predicted = new();
        private readonly Dictionary<(int Production, int Dot, int Origin), Item> _index = new();

        public EarleySet(int position) =>
            Position = position;

        public Item GetOrAdd(Production production, int dot, int origin)
        {
            (int, int, int) key = (production.Id, dot, origin);

            if (_index.TryGetValue(key, out Item item))
                return item;

            item = new Item(production, dot, origin);
            _index.Add(key, item);
            Items.Add(item);

            return item;
        }
    }

    /// <summary>Пункт Эрли: «продукция, точка, начало» плюс все способы, которыми до него дошли.</summary>
    internal sealed class Item
    {
        public readonly Production Production;
        public readonly int Dot;
        public readonly int Origin;
        public readonly List<Link> Links = new(1);

        public bool IsComplete => Dot == Production.Length;

        public Symbol Next => Production.Symbols[Dot];

        public Item(Production production, int dot, int origin)
        {
            Production = production;
            Dot = dot;
            Origin = origin;
        }

        public override string ToString()
        {
            List<string> parts = new();

            for (int i = 0; i <= Production.Length; i++)
            {
                if (i == Dot)
                    parts.Add("•");

                if (i < Production.Length)
                    parts.Add(Production.Symbols[i].ToString());
            }

            return $"{Production.Owner.Name} -> {string.Join(" ", parts)} @{Origin}";
        }
    }

    /// <summary>Пункт с точкой на 1 дальше получен из <see cref="Previous"/> распознаванием <see cref="Child"/>.</summary>
    internal readonly struct Link
    {
        public readonly Item Previous;
        public readonly ForestNode Child;

        public Link(Item previous, ForestNode child)
        {
            Previous = previous;
            Child = child;
        }
    }

    internal abstract class ForestNode
    {
        public readonly int Start;
        public readonly int End;

        protected ForestNode(int start, int end)
        {
            Start = start;
            End = end;
        }
    }

    internal sealed class TokenForestNode : ForestNode
    {
        public readonly TerminalSymbol Terminal;

        public TokenForestNode(TerminalSymbol terminal, int start, int end) : base(start, end) =>
            Terminal = terminal;
    }

    /// <summary>Нетерминал, распознанный на участке [Start, End), со всеми продукциями, которые его дали.</summary>
    internal sealed class SymbolForestNode : ForestNode
    {
        public readonly NonTerminal Symbol;
        public readonly List<Item> Completions = new(1);

        public SymbolForestNode(NonTerminal symbol, int start, int end) : base(start, end) =>
            Symbol = symbol;
    }
}
