using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    public static partial class Node
    {
        private static readonly Random _sharedRandom = new();

        public static class Value
        {
            public static INumeric Constant(int value) =>
                new NumericConstant(value);

            public static IAssertion Constant(bool value) =>
                new BinaryConstant(value);

            public static INumeric Die(int faces) =>
                new Die(_sharedRandom, faces);

            public static IComposite Dice(int faces, int dice) =>
                Dice<Total>(faces, dice);
            public static IComposite Dice<T>(int faces, int dice) where T : Aggregator, new() =>
                Dice(new T(), faces, dice);
            public static IComposite Dice(Aggregator aggregator, int faces, int dice) =>
                Composite(aggregator, Die(faces), dice);

            // sequences

            public static ISequence<T> Sequence<T>(IEnumerable<T> sourceNodes) where T : INode =>
                new Sequence<T>(sourceNodes);
            public static ISequence<T> Sequence<T>(T first, T second, params T[] sequence) where T : INode =>
                new Sequence<T>(sequence.Prepend(second).Prepend(first));
            public static ISequence<T> Sequence<T>(T node, int repetitionCount) where T : INode =>
                new Sequence<T>(node, repetitionCount);

            public static INumericSequence Sequence(IEnumerable<INumeric> sourceNodes) =>
                new NumericSequence(sourceNodes);
            public static INumericSequence Sequence(INumeric first, INumeric second, params INumeric[] sequence) =>
                new NumericSequence(sequence.Prepend(second).Prepend(first));
            public static INumericSequence Sequence(INumeric node, int repetitionCount) =>
                new NumericSequence(node, repetitionCount);

            // composites

            public static IComposite Composite(Aggregator aggregator, INumericSequence source) =>
                new Composite(aggregator, source);
            public static IComposite Composite(Aggregator aggregator, IEnumerable<INumeric> sourceNodes) =>
                Composite(aggregator, Sequence(sourceNodes));
            public static IComposite Composite(Aggregator aggregator, INumeric first, INumeric second,
                params INumeric[] sequence) =>
                Composite(aggregator, Sequence(first, second, sequence));
            public static IComposite Composite(Aggregator aggregator, INumeric numeric, int repetitionCount) =>
                Composite(aggregator, Sequence(numeric, repetitionCount));

            public static IComposite Composite<T>(INumericSequence source) where T : Aggregator, new() =>
                Composite(new T(), source);
            public static IComposite Composite<T>(IEnumerable<INumeric> sourceNodes) where T : Aggregator, new() =>
                Composite(new T(), sourceNodes);
            public static IComposite Composite<T>(INumeric first, INumeric second, params INumeric[] sequence)
                where T : Aggregator, new() =>
                Composite(new T(), first, second, sequence);
            public static IComposite Composite<T>(INumeric numeric, int repetitionCount)
                where T : Aggregator, new() =>
                Composite(new T(), numeric, repetitionCount);

            public static IComposite Total(INumericSequence source) =>
                Composite<Total>(source);
            public static IComposite Total(IEnumerable<INumeric> sourceNodes) =>
                Composite<Total>(sourceNodes);
            public static IComposite Total(INumeric first, INumeric second, params INumeric[] sequence) =>
                Composite<Total>(first, second, sequence);
            public static IComposite Total(INumeric numeric, int repetitionCount) =>
                Composite<Total>(numeric, repetitionCount);

            // selections: several values are a sequence, a single one is a number

            /// <summary>Наибольшие <paramref name="count"/> значений, от наибольшего: «4d6 highest 3».</summary>
            public static INumericSequence KeepHighest(INumericSequence source, int count) =>
                new KeepHighest(source, count);

            /// <summary>Наименьшие <paramref name="count"/> значений, от наименьшего: «4d6 lowest 3».</summary>
            public static INumericSequence KeepLowest(INumericSequence source, int count) =>
                new KeepLowest(source, count);

            /// <summary>Наибольшее значение как число: «2d20 highest».</summary>
            public static IComposite Highest(INumericSequence source) =>
                Composite<OnlyElement>(KeepHighest(source, 1));
            public static IComposite Highest(IEnumerable<INumeric> sourceNodes) =>
                Highest(Sequence(sourceNodes));
            public static IComposite Highest(INumeric first, INumeric second, params INumeric[] sequence) =>
                Highest(Sequence(first, second, sequence));
            public static IComposite Highest(INumeric numeric, int repetitionCount) =>
                Highest(Sequence(numeric, repetitionCount));

            /// <summary>Наименьшее значение как число: «2d20 lowest».</summary>
            public static IComposite Lowest(INumericSequence source) =>
                Composite<OnlyElement>(KeepLowest(source, 1));
            public static IComposite Lowest(IEnumerable<INumeric> sourceNodes) =>
                Lowest(Sequence(sourceNodes));
            public static IComposite Lowest(INumeric first, INumeric second, params INumeric[] sequence) =>
                Lowest(Sequence(first, second, sequence));
            public static IComposite Lowest(INumeric numeric, int repetitionCount) =>
                Lowest(Sequence(numeric, repetitionCount));

            public static IOperation Conditional(INumeric value, IAssertion condition) =>
                new Conditional(condition, value);
        }
    }
}
