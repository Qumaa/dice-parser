using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>
    /// Обработчики правил одной грамматики: превращают грамматическое дерево в итоговое,
    /// от листьев (операнды получают текст) к корню (операторы получают построенные узлы).
    /// </summary>
    public sealed class HandlersTable
    {
        private readonly Dictionary<string, RuleHandler> _handlers;
        private readonly NodeCaster[] _casters;

        internal HandlersTable(Dictionary<string, RuleHandler> handlers, NodeCaster[] casters)
        {
            _handlers = handlers;
            _casters = casters;
        }

        /// <summary>Правила, для которых есть обработчик.</summary>
        public IEnumerable<string> Rules => _handlers.Keys;

        /// <param name="input">Ввод, из которого получено дерево (для сообщений об ошибках).</param>
        public ExpressionResult Build(string input, SyntaxNode root)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(root);

            try
            {
                ExpressionNode node = new TreeBuilder(this, input).Build(root, parent: null);
                return new BuiltExpression(new ExpressionTree(input, node));
            }
            catch (BuildFailedException exception)
            {
                return new ExpressionError(exception.Error);
            }
        }

        internal bool TryGetHandler(string rule, out RuleHandler handler) =>
            _handlers.TryGetValue(rule, out handler);

        internal bool TryCast(INode source, Type target, out INode result)
        {
            foreach (NodeCaster caster in _casters)
                if (caster.TryCast(source, target, out result))
                    return true;

            result = null;
            return false;
        }
    }

    public sealed class HandlersTableBuilder
    {
        private readonly List<(string Name, RuleHandler Handler)> _handlers = new();
        private readonly List<NodeCaster> _casters = new();

        /// <summary>Сравнение — это и <see cref="IAssertion"/>, поэтому приведение к нему есть по умолчанию.</summary>
        public HandlersTableBuilder() =>
            Cast<IOperation, IAssertion>(x => x.AsAssertion);

        // every registration takes a rule or a group name; a group registers the handler for all its rules

        /// <summary>Лист итогового дерева: обработчик получает текст правила целиком.</summary>
        public HandlersTableBuilder Operand(string name, Func<Substring, INode> parse) =>
            Add(name, new OperandHandler(parse ?? throw new ArgumentNullException(nameof(parse))));

        public HandlersTableBuilder Unary<T>(string name, Func<T, INode> handler) where T : INode =>
            Add(name, new UnaryHandler<T>(handler ?? throw new ArgumentNullException(nameof(handler))));

        public HandlersTableBuilder Binary<T1, T2>(string name, Func<T1, T2, INode> handler)
            where T1 : INode where T2 : INode =>
            Add(name, new BinaryHandler<T1, T2>(handler ?? throw new ArgumentNullException(nameof(handler))));

        public HandlersTableBuilder Ternary<T1, T2, T3>(string name, Func<T1, T2, T3, INode> handler)
            where T1 : INode where T2 : INode where T3 : INode =>
            Add(name, new TernaryHandler<T1, T2, T3>(handler ?? throw new ArgumentNullException(nameof(handler))));

        /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy).</summary>
        public HandlersTableBuilder List<T>(string name, Func<IReadOnlyList<T>, INode> handler) where T : INode =>
            Add(name, new ListHandler<T>(handler ?? throw new ArgumentNullException(nameof(handler))));

        /// <summary>Правило с одним аргументом, которое ничего не строит само (например, скобки).</summary>
        public HandlersTableBuilder PassThrough(string name) =>
            Add(name, PassThroughHandler.Instance);

        /// <summary>Как использовать узел <typeparamref name="TSource"/> там, где ожидается <typeparamref name="TResult"/>.</summary>
        public HandlersTableBuilder Cast<TSource, TResult>(Func<TSource, TResult> cast)
            where TSource : INode where TResult : INode
        {
            ArgumentNullException.ThrowIfNull(cast);

            _casters.Add(new NodeCaster<TSource, TResult>(cast));
            return this;
        }

        /// <summary>
        /// Проверяет таблицу против грамматики: каждое имя существует, ни одно правило не получило два обработчика,
        /// и число аргументов обработчика совпадает с числом элементов правила (без литералов).
        /// </summary>
        public HandlersTable Build(Grammar grammar)
        {
            ArgumentNullException.ThrowIfNull(grammar);

            Dictionary<string, RuleHandler> handlers = new();
            List<string> errors = new();

            foreach ((string name, RuleHandler handler) in _handlers)
            {
                IReadOnlyList<string> rules = grammar.ExpandToRules(name);

                if (rules is null)
                {
                    errors.Add($"'{name}' is neither a rule nor a group of the grammar.");
                    continue;
                }

                foreach (string rule in rules)
                {
                    if (!handlers.TryAdd(rule, handler))
                    {
                        errors.Add($"'{rule}' has more than one handler.");
                        continue;
                    }

                    if (handler.Arity is not { } arity)
                        continue;

                    int[] counts = grammar.ArgumentCounts(rule).ToArray();

                    if (counts.Any(x => x != arity))
                        errors.Add($"The handler of '{rule}' takes {arity} argument(s), " +
                                   $"but the rule has {string.Join(" or ", counts)}.");
                }
            }

            if (errors.Count > 0)
                throw new HandlersTableException(errors);

            return new HandlersTable(handlers, _casters.ToArray());
        }

        private HandlersTableBuilder Add(string name, RuleHandler handler)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);

            _handlers.Add((name, handler));
            return this;
        }
    }

    public sealed class HandlersTableException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public HandlersTableException(IReadOnlyList<string> errors) :
            base("Invalid handlers table:" + Environment.NewLine + string.Join(Environment.NewLine, errors.Select(x => " - " + x))) =>
            Errors = errors.ToArray();
    }
}
