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

            /// <summary>
            /// Числа от <paramref name="from"/> до <paramref name="to"/> включительно: «1..6» — 1, 2, 3, 4, 5, 6.
            /// Если <paramref name="to"/> меньше, числа идут вниз: «6..1» — 6, 5, 4, 3, 2, 1.
            /// </summary>
            public static INumericSequence Range(int from, int to)
            {
                int step = to >= from ? 1 : -1;
                int count = Math.Abs(to - from) + 1;

                return Sequence(Enumerable.Range(0, count).Select(i => Constant(from + i * step)));
            }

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

            // selections: the kept values as a sequence, and their sum as a number (IComposite)

            /// <summary>Наибольшие <paramref name="count"/> значений, от наибольшего: «4d6 highest 3».</summary>
            public static INumericSequence KeepHighest(INumericSequence source, int count) =>
                new KeepHighest(source, count);

            /// <summary>Наименьшие <paramref name="count"/> значений, от наименьшего: «4d6 lowest 3».</summary>
            public static INumericSequence KeepLowest(INumericSequence source, int count) =>
                new KeepLowest(source, count);

            /// <summary>
            /// Наибольшие <paramref name="count"/> значений: последовательность от наибольшего и их сумма как число,
            /// «4d6 highest 3».
            /// </summary>
            public static IComposite Highest(INumericSequence source, int count) =>
                Total(KeepHighest(source, count));

            /// <summary>Наибольшее значение: «2d20 highest» — это «2d20 highest 1».</summary>
            public static IComposite Highest(INumericSequence source) =>
                Highest(source, 1);
            public static IComposite Highest(IEnumerable<INumeric> sourceNodes) =>
                Highest(Sequence(sourceNodes));
            public static IComposite Highest(INumeric first, INumeric second, params INumeric[] sequence) =>
                Highest(Sequence(first, second, sequence));
            public static IComposite Highest(INumeric numeric, int repetitionCount) =>
                Highest(Sequence(numeric, repetitionCount));

            /// <summary>
            /// Наименьшие <paramref name="count"/> значений: последовательность от наименьшего и их сумма как число,
            /// «4d6 lowest 3».
            /// </summary>
            public static IComposite Lowest(INumericSequence source, int count) =>
                Total(KeepLowest(source, count));

            /// <summary>Наименьшее значение: «2d20 lowest» — это «2d20 lowest 1».</summary>
            public static IComposite Lowest(INumericSequence source) =>
                Lowest(source, 1);
            public static IComposite Lowest(IEnumerable<INumeric> sourceNodes) =>
                Lowest(Sequence(sourceNodes));
            public static IComposite Lowest(INumeric first, INumeric second, params INumeric[] sequence) =>
                Lowest(Sequence(first, second, sequence));
            public static IComposite Lowest(INumeric numeric, int repetitionCount) =>
                Lowest(Sequence(numeric, repetitionCount));

            // conditionals

            /// <summary>«condition ? value»: значение есть, только если условие выполнено.</summary>
            public static IOperation Conditional(INumeric value, IAssertion condition) =>
                new Conditional(condition, value);

            /// <summary>«condition ? value : fallback»: при провале условия — значение запасного узла.</summary>
            public static INumeric Conditional(INumeric value, IAssertion condition, INumeric fallback) =>
                WithFallback(Conditional(value, condition), fallback);

            /// <summary>«condition ? whenTrue : whenFalse» для последовательностей: «(bool ? 4d6 : 2d6) highest».</summary>
            public static INumericSequence ConditionalSequence(IAssertion condition, INumericSequence whenTrue,
                INumericSequence whenFalse) =>
                new ConditionalSequence(condition, whenTrue, whenFalse);

            /// <summary>«condition ? whenTrue» для последовательностей: при провале условия последовательность пуста.</summary>
            public static INumericSequence ConditionalSequence(IAssertion condition, INumericSequence whenTrue) =>
                new ConditionalSequence(condition, whenTrue);

            /// <summary>«condition ? whenTrue : whenFalse» для последовательностей любых элементов.</summary>
            public static ISequence<T> ConditionalSequence<T>(IAssertion condition, ISequence<T> whenTrue,
                ISequence<T> whenFalse) where T : INode =>
                new ConditionalSequence<T>(condition, whenTrue, whenFalse);

            /// <summary>«condition ? whenTrue» для последовательностей любых элементов: при провале — пустая.</summary>
            public static ISequence<T> ConditionalSequence<T>(IAssertion condition, ISequence<T> whenTrue)
                where T : INode =>
                new ConditionalSequence<T>(condition, whenTrue);

            /// <summary>«condition ? whenTrue» для условий: при провале условия — false.</summary>
            public static IAssertion ConditionalAssertion(IAssertion condition, IAssertion whenTrue) =>
                new ConditionalAssertion(condition, whenTrue);

            /// <summary>«condition ? whenTrue : whenFalse» для условий.</summary>
            public static IAssertion ConditionalAssertion(IAssertion condition, IAssertion whenTrue,
                IAssertion whenFalse) =>
                new ConditionalAssertion(condition, whenTrue, whenFalse);

            /// <summary>Значение операции, а если его нет — значение <paramref name="fallback"/>.</summary>
            public static INumeric WithFallback(IOperation operation, INumeric fallback) =>
                new WithFallback(operation, fallback);

            /// <summary>Значение операции как число: 0, если значения нет.</summary>
            public static INumeric OrZero(IOperation operation) =>
                WithFallback(operation, Constant(0));
        }
    }
}
