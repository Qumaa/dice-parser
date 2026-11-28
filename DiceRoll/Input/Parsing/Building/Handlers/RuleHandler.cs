using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>
    /// Превращает узел правила в узел ядра. Аргументы обработчика — дети узла без литералов
    /// (операторов, скобок, ключевых слов), в том порядке, в котором они идут в паттерне правила.
    /// </summary>
    internal abstract class RuleHandler
    {
        /// <summary>Сколько аргументов ожидает обработчик; null — не важно (операнд читает текст целиком).</summary>
        public abstract int? Arity { get; }

        public abstract ExpressionNode Handle(RuleNode node, TreeBuilder builder);
    }

    /// <summary>Лист итогового дерева: получает текст правила целиком.</summary>
    internal sealed class OperandHandler : RuleHandler
    {
        private readonly Func<Substring, INode> _parse;

        public override int? Arity => null;

        public OperandHandler(Func<Substring, INode> parse) =>
            _parse = parse;

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder) =>
            new(builder.Invoke(node, () => _parse(node.Text)), node, null);
    }

    /// <summary>Возвращает свой единственный аргумент как есть (например, скобки).</summary>
    internal sealed class PassThroughHandler : RuleHandler
    {
        public static readonly PassThroughHandler Instance = new();

        public override int? Arity => 1;

        private PassThroughHandler() { }

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder) =>
            builder.Build(builder.Arguments(node, 1)[0], node.Name);
    }

    /// <summary>Оператор, все аргументы которого — узлы ядра.</summary>
    internal abstract class OperatorHandler : RuleHandler
    {
        public sealed override ExpressionNode Handle(RuleNode node, TreeBuilder builder)
        {
            ExpressionNode[] arguments = builder.Arguments(node, Arity.Value)
                .Select(x => builder.Build(x, node.Name))
                .ToArray();

            INode result = Invoke(node, arguments, builder);
            return new ExpressionNode(result, node, arguments);
        }

        protected abstract INode Invoke(RuleNode node, ExpressionNode[] arguments, TreeBuilder builder);
    }

    internal sealed class UnaryHandler<T> : OperatorHandler where T : INode
    {
        private readonly Func<T, INode> _handler;

        public override int? Arity => 1;

        public UnaryHandler(Func<T, INode> handler) =>
            _handler = handler;

        protected override INode Invoke(RuleNode node, ExpressionNode[] arguments, TreeBuilder builder)
        {
            T value = builder.Convert<T>(arguments[0], node);

            return builder.Invoke(node, () => _handler(value));
        }
    }

    internal sealed class BinaryHandler<T1, T2> : OperatorHandler where T1 : INode where T2 : INode
    {
        private readonly Func<T1, T2, INode> _handler;

        public override int? Arity => 2;

        public BinaryHandler(Func<T1, T2, INode> handler) =>
            _handler = handler;

        protected override INode Invoke(RuleNode node, ExpressionNode[] arguments, TreeBuilder builder)
        {
            T1 first = builder.Convert<T1>(arguments[0], node);
            T2 second = builder.Convert<T2>(arguments[1], node);

            return builder.Invoke(node, () => _handler(first, second));
        }
    }

    internal sealed class TernaryHandler<T1, T2, T3> : OperatorHandler
        where T1 : INode where T2 : INode where T3 : INode
    {
        private readonly Func<T1, T2, T3, INode> _handler;

        public override int? Arity => 3;

        public TernaryHandler(Func<T1, T2, T3, INode> handler) =>
            _handler = handler;

        protected override INode Invoke(RuleNode node, ExpressionNode[] arguments, TreeBuilder builder)
        {
            T1 first = builder.Convert<T1>(arguments[0], node);
            T2 second = builder.Convert<T2>(arguments[1], node);
            T3 third = builder.Convert<T3>(arguments[2], node);

            return builder.Invoke(node, () => _handler(first, second, third));
        }
    }

    /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy): получает все элементы.</summary>
    internal sealed class ListHandler<T> : RuleHandler where T : INode
    {
        private readonly Func<IReadOnlyList<T>, INode> _handler;

        public override int? Arity => 1;

        public ListHandler(Func<IReadOnlyList<T>, INode> handler) =>
            _handler = handler;

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder)
        {
            SyntaxNode argument = builder.Arguments(node, 1)[0];

            if (argument is not ListNode list)
                throw builder.Fail(new UnsupportedArgumentError(builder.Input, argument, node.Name));

            ExpressionNode[] items = list.Children.Select(x => builder.Build(x, node.Name)).ToArray();
            T[] values = items.Select(x => builder.Convert<T>(x, node)).ToArray();

            return new ExpressionNode(builder.Invoke(node, () => _handler(values)), node, items);
        }
    }
}
