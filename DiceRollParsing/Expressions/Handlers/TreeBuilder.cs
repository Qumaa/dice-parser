using System;
using System.Linq;
using DiceRoll.Parsing.Grammars;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>
    /// Один проход построения: от корня грамматического дерева вниз, где каждый обработчик сначала
    /// просит построить свои аргументы, а потом строит свой узел из них.
    /// </summary>
    internal sealed class TreeBuilder
    {
        private readonly HandlersTable _table;

        public string Input { get; }

        public TreeBuilder(HandlersTable table, string input)
        {
            _table = table;
            Input = input;
        }

        /// <summary>Строит узел для <paramref name="syntax"/>, который является аргументом правила <paramref name="parent"/>.</summary>
        public ExpressionNode Build(SyntaxNode syntax, string parent)
        {
            if (syntax is not RuleNode rule)
                throw Fail(new UnsupportedArgumentError(Input, syntax, parent));

            if (!_table.TryGetHandler(rule.Name, out RuleHandler handler))
                throw Fail(new MissingHandlerError(Input, rule));

            return handler.Handle(rule, this);
        }

        /// <summary>Дети узла без литералов — ровно <paramref name="arity"/> штук (проверено при сборке таблицы).</summary>
        public SyntaxNode[] Arguments(RuleNode node, int arity)
        {
            SyntaxNode[] arguments = node.Children.Where(x => x is not TokenNode { IsLiteral: true }).ToArray();

            if (arguments.Length != arity)
                throw new InvalidOperationException(
                    $"'{node.Name}' has {arguments.Length} arguments, but its handler takes {arity}.");

            return arguments;
        }

        public T Convert<T>(ExpressionNode argument, RuleNode parent) where T : INode
        {
            if (argument.Node is T typed)
                return typed;

            if (_table.TryCast(argument.Node, out T cast))
                return cast;

            throw Fail(new ArgumentTypeError(Input, argument.Syntax, parent.Name, typeof(T), argument.Node.GetType()));
        }

        /// <summary>Вызывает обработчик; исключение из него становится ошибкой с указанием на узел.</summary>
        public INode Invoke(RuleNode node, Func<INode> handler) =>
            Compute(node, handler) ?? throw Fail(new HandlerFailureError(Input, node,
                new InvalidOperationException("the handler returned null")));

        /// <summary>Вычисляет значение для обработчика (например, число повторов); исключение — ошибка на узле.</summary>
        public TValue Compute<TValue>(RuleNode node, Func<TValue> compute)
        {
            try
            {
                return compute();
            }
            catch (Exception exception)
            {
                throw Fail(new HandlerFailureError(Input, node, exception));
            }
        }

        public BuildFailedException Fail(BuildError error) =>
            new(error);
    }

    /// <summary>Прерывает построение; перехватывается в <see cref="HandlersTable.Build"/> и превращается в результат.</summary>
    internal sealed class BuildFailedException : Exception
    {
        public BuildError Error { get; }

        public BuildFailedException(BuildError error) : base(error.Message) =>
            Error = error;
    }
}
