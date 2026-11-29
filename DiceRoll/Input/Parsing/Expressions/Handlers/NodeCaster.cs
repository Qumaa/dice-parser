using System;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>
    /// Приведение узла ядра к типу, который он не реализует напрямую
    /// (например, сравнение — <see cref="IOperation"/> — к <see cref="IAssertion"/>).
    /// </summary>
    internal abstract class NodeCaster
    {
        public abstract Type Source { get; }

        public abstract Type Result { get; }

        /// <summary>Приводит <paramref name="source"/>, если это <see cref="Source"/>, а результат подходит как <typeparamref name="T"/>.</summary>
        public abstract bool TryCast<T>(INode source, out T result) where T : INode;
    }

    internal sealed class NodeCaster<TSource, TResult> : NodeCaster where TSource : INode where TResult : INode
    {
        private readonly Func<TSource, TResult> _cast;

        public override Type Source => typeof(TSource);

        public override Type Result => typeof(TResult);

        public NodeCaster(Func<TSource, TResult> cast) =>
            _cast = cast;

        public override bool TryCast<T>(INode source, out T result)
        {
            if (typeof(T).IsAssignableFrom(typeof(TResult)) && source is TSource typed && _cast(typed) is T cast)
            {
                result = cast;
                return true;
            }

            result = default;
            return false;
        }
    }
}
