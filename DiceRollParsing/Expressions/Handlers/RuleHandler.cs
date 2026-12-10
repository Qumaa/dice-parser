using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Grammars;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>
    /// Превращает узел правила в узел ядра. Аргументы обработчика — дети узла без литералов
    /// (операторов, скобок, ключевых слов), в том порядке, в котором они идут в паттерне правила.
    /// </summary>
    internal abstract class RuleHandler
    {
        /// <summary>Подходит ли обработчик правилу с <paramref name="argumentCount"/> аргументами.</summary>
        public abstract bool Accepts(int argumentCount);

        /// <summary>Сколько аргументов ожидает обработчик — для сообщения о несовпадении.</summary>
        public abstract string ExpectedArguments { get; }

        public abstract ExpressionNode Handle(RuleNode node, TreeBuilder builder);
    }

    /// <summary>Лист итогового дерева: получает текст правила целиком.</summary>
    internal sealed class OperandHandler : RuleHandler
    {
        private readonly Func<Substring, INode> _parse;

        // an operand reads the whole text, whatever its pattern consists of
        public override bool Accepts(int argumentCount) =>
            true;

        public override string ExpectedArguments => "any number of arguments";

        public OperandHandler(Func<Substring, INode> parse) =>
            _parse = parse;

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder) =>
            new(builder.Invoke(node, () => _parse(node.Text)), node, Array.Empty<ExpressionNode>());
    }

    /// <summary>Возвращает свой единственный аргумент как есть (например, скобки).</summary>
    internal sealed class PassThroughHandler : FixedArityHandler
    {
        public static readonly PassThroughHandler Instance = new();

        public override int Arity => 1;

        private PassThroughHandler() { }

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder) =>
            builder.Build(builder.Arguments(node, 1)[0], node.Name);
    }

    /// <summary>Обработчик с постоянным числом аргументов.</summary>
    internal abstract class FixedArityHandler : RuleHandler
    {
        public abstract int Arity { get; }

        public sealed override bool Accepts(int argumentCount) =>
            argumentCount == Arity;

        public sealed override string ExpectedArguments => $"{Arity} argument(s)";
    }

    /// <summary>Оператор, все аргументы которого — узлы ядра.</summary>
    internal abstract class OperatorHandler : FixedArityHandler
    {
        public sealed override ExpressionNode Handle(RuleNode node, TreeBuilder builder)
        {
            ExpressionNode[] arguments = builder.Arguments(node, Arity)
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

        public override int Arity => 1;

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

        public override int Arity => 2;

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

        public override int Arity => 3;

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

    /// <summary>
    /// Повтор: первый аргумент строится заново столько раз, сколько дал второй, и обработчик получает все копии.
    /// Каждая копия — свой узел ядра со своим поддеревом, поэтому её броски независимы и видны в итоговом дереве.
    /// Аргументы узла — копии, а за ними количество.
    /// </summary>
    internal sealed class RepeatHandler<T, TCount> : FixedArityHandler where T : INode where TCount : INode
    {
        private readonly Func<TCount, int> _count;
        private readonly Func<IReadOnlyList<T>, INode> _handler;

        public override int Arity => 2;

        public RepeatHandler(Func<TCount, int> count, Func<IReadOnlyList<T>, INode> handler)
        {
            _count = count;
            _handler = handler;
        }

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder)
        {
            SyntaxNode[] arguments = builder.Arguments(node, Arity);

            ExpressionNode count = builder.Build(arguments[1], node.Name);
            TCount countValue = builder.Convert<TCount>(count, node);
            int times = builder.Compute(node, () => _count(countValue));

            if (times < 1)
                throw builder.Fail(new HandlerFailureError(builder.Input, node, new ArgumentOutOfRangeException(
                    nameof(times), times, "The number of repetitions must be at least 1.")));

            ExpressionNode[] copies = Enumerable.Range(0, times)
                .Select(_ => builder.Build(arguments[0], node.Name))
                .ToArray();
            T[] values = copies.Select(x => builder.Convert<T>(x, node)).ToArray();

            return new ExpressionNode(builder.Invoke(node, () => _handler(values)), node, copies.Append(count).ToArray());
        }
    }

    /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy): получает все элементы.</summary>
    internal sealed class ListHandler<T> : FixedArityHandler where T : INode
    {
        private readonly Func<IReadOnlyList<T>, INode> _handler;

        public override int Arity => 1;

        public ListHandler(Func<IReadOnlyList<T>, INode> handler) =>
            _handler = handler;

        public override ExpressionNode Handle(RuleNode node, TreeBuilder builder)
        {
            SyntaxNode argument = builder.Arguments(node, 1)[0];

            if (argument is not ListNode list)
                throw builder.Fail(new UnsupportedArgumentError(builder.Input, argument, node.Name));

            ExpressionNode[] built = list.Children.Select(x => builder.Build(x, node.Name)).ToArray();
            T[] values = built.Select(x => builder.Convert<T>(x, node)).ToArray();

            // an element is the converted item ("d20 > 10" as a condition), so each item is recorded as it is held
            ExpressionNode[] items = built.Select((x, i) => x.As(values[i])).ToArray();

            return new ExpressionNode(builder.Invoke(node, () => _handler(values)), node, items);
        }
    }
}
