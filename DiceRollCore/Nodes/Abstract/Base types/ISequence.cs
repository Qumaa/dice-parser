using System.Collections.Generic;

namespace DiceRoll
{
    public interface ISequence<out T> : ISequence, IReadOnlyList<T> where T : INode { }

    public interface ISequence : INode { }
}
