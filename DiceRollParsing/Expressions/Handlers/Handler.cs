using System;
using System.Collections.Generic;

namespace DiceRoll.Parsing.Expressions
{
    /// <summary>
    /// Обработчик правила как значение: его можно объявить рядом с правилом (<see cref="ExpressionLanguageBuilder.Rule"/>)
    /// или зарегистрировать отдельно (<see cref="HandlersTableBuilder.Handle"/>).
    /// </summary>
    public sealed class Handler
    {
        internal RuleHandler Implementation { get; }

        private Handler(RuleHandler implementation) =>
            Implementation = implementation;

        /// <summary>Лист итогового дерева: обработчик получает текст правила целиком.</summary>
        public static Handler Operand(Func<Substring, INode> parse) =>
            new(new OperandHandler(parse ?? throw new ArgumentNullException(nameof(parse))));

        public static Handler Unary<T>(Func<T, INode> handler) where T : INode =>
            new(new UnaryHandler<T>(handler ?? throw new ArgumentNullException(nameof(handler))));

        public static Handler Binary<T1, T2>(Func<T1, T2, INode> handler) where T1 : INode where T2 : INode =>
            new(new BinaryHandler<T1, T2>(handler ?? throw new ArgumentNullException(nameof(handler))));

        public static Handler Ternary<T1, T2, T3>(Func<T1, T2, T3, INode> handler)
            where T1 : INode where T2 : INode where T3 : INode =>
            new(new TernaryHandler<T1, T2, T3>(handler ?? throw new ArgumentNullException(nameof(handler))));

        /// <summary>Правило с единственным аргументом-списком (Loop / SeparatedBy).</summary>
        public static Handler List<T>(Func<IReadOnlyList<T>, INode> handler) where T : INode =>
            new(new ListHandler<T>(handler ?? throw new ArgumentNullException(nameof(handler))));

        /// <summary>
        /// Правило «значение, количество»: значение строится заново <paramref name="count"/> раз, и
        /// <paramref name="handler"/> получает все копии — независимые узлы со своими поддеревьями.
        /// </summary>
        public static Handler Repeat<T, TCount>(Func<TCount, int> count, Func<IReadOnlyList<T>, INode> handler)
            where T : INode where TCount : INode =>
            new(new RepeatHandler<T, TCount>(
                count ?? throw new ArgumentNullException(nameof(count)),
                handler ?? throw new ArgumentNullException(nameof(handler))));

        /// <summary>Правило с одним аргументом, которое ничего не строит само (например, скобки).</summary>
        public static readonly Handler PassThrough = new(PassThroughHandler.Instance);
    }
}
