using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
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
        public ExpressionResult Build(string input, SyntaxNode root) =>
            Build(input, root, ExpressionNames.Technical);

        /// <param name="input">Ввод, из которого получено дерево (для сообщений об ошибках).</param>
        /// <param name="names">Имена правил и типов для сообщений об ошибках.</param>
        public ExpressionResult Build(string input, SyntaxNode root, ExpressionNames names)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(root);
            ArgumentNullException.ThrowIfNull(names);

            try
            {
                ExpressionNode node = new TreeBuilder(this, input).Build(root, parent: null);
                return new BuiltExpression(new ExpressionTree(input, node));
            }
            catch (BuildFailedException exception)
            {
                return new BuildFailure(exception.Error, names);
            }
        }

        internal bool TryGetHandler(string rule, out RuleHandler handler) =>
            _handlers.TryGetValue(rule, out handler);

        internal bool TryCast<T>(INode source, out T result) where T : INode
        {
            foreach (NodeCaster caster in _casters)
                if (caster.TryCast(source, out result))
                    return true;

            result = default;
            return false;
        }
    }

    public sealed class HandlersTableBuilder
    {
        private readonly List<HandlerRegistration> _handlers = new();
        private readonly List<NodeCaster> _casters = new();

        public HandlersTableBuilder() { }

        private HandlersTableBuilder(HandlersTableBuilder source)
        {
            _handlers.AddRange(source._handlers);
            _casters.AddRange(source._casters);
        }

        /// <summary>Зарегистрированные приведения (их типы нужны построителям поверх этого).</summary>
        internal IEnumerable<NodeCaster> Casters => _casters;

        // every registration takes a rule or a group name; a group registers the handler for all its rules

        public HandlersTableBuilder Handle(string name, Handler handler)
        {
            ArgumentException.ThrowIfNullOrEmpty(name);
            ArgumentNullException.ThrowIfNull(handler);

            _handlers.Add(new HandlerRegistration(name, handler));
            return this;
        }

        /// <summary>Лист итогового дерева: обработчик получает текст правила целиком.</summary>
        public HandlersTableBuilder Operand(string name, Func<Substring, INode> parse) =>
            Handle(name, Handler.Operand(parse));

        public HandlersTableBuilder Unary<T>(string name, Func<T, INode> handler) where T : INode =>
            Handle(name, Handler.Unary(handler));

        public HandlersTableBuilder Binary<T1, T2>(string name, Func<T1, T2, INode> handler)
            where T1 : INode where T2 : INode =>
            Handle(name, Handler.Binary(handler));

        public HandlersTableBuilder Ternary<T1, T2, T3>(string name, Func<T1, T2, T3, INode> handler)
            where T1 : INode where T2 : INode where T3 : INode =>
            Handle(name, Handler.Ternary(handler));

        /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy).</summary>
        public HandlersTableBuilder List<T>(string name, Func<IReadOnlyList<T>, INode> handler) where T : INode =>
            Handle(name, Handler.List(handler));

        /// <summary>Правило с одним аргументом, которое ничего не строит само (например, скобки).</summary>
        public HandlersTableBuilder PassThrough(string name) =>
            Handle(name, Handler.PassThrough);

        /// <summary>Как использовать узел <typeparamref name="TSource"/> там, где ожидается <typeparamref name="TResult"/>.</summary>
        public HandlersTableBuilder Cast<TSource, TResult>(Func<TSource, TResult> cast)
            where TSource : INode where TResult : INode
        {
            ArgumentNullException.ThrowIfNull(cast);

            _casters.Add(new NodeCaster<TSource, TResult>(cast));
            return this;
        }

        internal HandlersTableBuilder Clone() =>
            new(this);

        /// <summary>
        /// Проверяет таблицу против грамматики: каждое имя существует, ни одно правило не получило два обработчика,
        /// и число аргументов обработчика совпадает с числом элементов правила (без литералов).
        /// </summary>
        public HandlersTable Build(Grammar grammar)
        {
            ArgumentNullException.ThrowIfNull(grammar);

            Dictionary<string, RuleHandler> handlers = new();
            List<string> errors = new();

            foreach (HandlerRegistration registration in _handlers)
            {
                string name = registration.Name;
                RuleHandler handler = registration.Handler.Implementation;

                if (!grammar.TryExpandToRules(name, out IReadOnlyList<string> rules))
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

                    int[] counts = grammar.ArgumentCounts(rule).ToArray();

                    if (counts.Any(x => !handler.Accepts(x)))
                        errors.Add($"The handler of '{rule}' takes {handler.ExpectedArguments}, " +
                                   $"but the rule has {string.Join(" or ", counts)}.");
                }
            }

            if (errors.Count > 0)
                throw new HandlersTableException(errors);

            return new HandlersTable(handlers, _casters.ToArray());
        }

        /// <summary>Обработчик, зарегистрированный для правила или группы.</summary>
        private sealed class HandlerRegistration
        {
            public string Name { get; }

            public Handler Handler { get; }

            public HandlerRegistration(string name, Handler handler)
            {
                Name = name;
                Handler = handler;
            }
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
