using System;

namespace DiceRoll.Input.Parsing
{
    /// <summary>
    /// Приведение узла ядра к типу, который он не реализует напрямую
    /// (например, сравнение — <see cref="IOperation"/> — к <see cref="IAssertion"/>).
    /// </summary>
    internal abstract class NodeCaster
    {
        public abstract bool TryCast(INode source, Type target, out INode result);
    }

    internal sealed class NodeCaster<TSource, TResult> : NodeCaster where TSource : INode where TResult : INode
    {
        private readonly Func<TSource, TResult> _cast;

        public NodeCaster(Func<TSource, TResult> cast) =>
            _cast = cast;

        public override bool TryCast(INode source, Type target, out INode result)
        {
            if (source is TSource typed && target.IsAssignableFrom(typeof(TResult)) && _cast(typed) is { } cast)
            {
                result = cast;
                return true;
            }

            result = null;
            return false;
        }
    }
}
