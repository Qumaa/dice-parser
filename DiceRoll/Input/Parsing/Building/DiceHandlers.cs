using System.Collections.Generic;
using System.Linq;
using DiceRoll.FluentExtensions;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>
    /// Обработчики правил <see cref="DiceGrammar"/>, перенесённые из TokensTable. Перегрузки по типам
    /// (equal&lt;int&gt; / equal&lt;bool&gt;) различает грамматика, поэтому у каждой своя запись.
    /// </summary>
    internal static class DiceHandlers
    {
        public static readonly HandlersTable Default = Builder().Build(DiceGrammar.Default);

        public static HandlersTableBuilder Builder() =>
            new HandlersTableBuilder()
                // operands
                .Operand("uscalar", static x => Node.Value.Constant(int.Parse(x.AsSpan())))
                .Operand("scalar", static x => Node.Value.Constant(int.Parse(x.AsSpan())))
                .Operand("boolean", static x => Node.Value.Constant(bool.Parse(x.AsSpan())))

                // the count is always there: a missing one is substituted with "1" by the grammar
                // todo: "d20" is built as Dice(20, 1) (a composite of one die) rather than Die(20), since a die is
                //  both a number and a sequence in the grammar; the handler can't tell a substituted count from "1d20"
                .Binary<INumeric, INumeric>("die",
                    static (count, faces) => Node.Value.Dice(faces.Evaluate(), count.Evaluate()))
                .List<INumeric>("sequence", static items => Node.Value.Sequence(items))
                .PassThrough("paren")

                // aggregates
                .Unary<ISequence<INumeric>>("sum", static nodes => Node.Value.Composite<Total>(nodes))
                .Unary<ISequence<INumeric>>("highest", static nodes => Node.Value.Composite<KeepHighest>(nodes))
                .Unary<ISequence<INumeric>>("lowest", static nodes => Node.Value.Composite<KeepLowest>(nodes))
                // todo: highest_n / lowest_n ("4d6 highest 3") have no handlers: the core has no "keep N highest/lowest"
                //  yet, so they currently end with MissingHandlerError

                // sequence producers
                .Binary<INumeric, INumeric>("times",
                    static (left, right) => Node.Value.Sequence(left, right.Evaluate()))
                .Binary<INumeric, INumeric>("range", static (left, right) =>
                {
                    Outcome lo = left.Evaluate();
                    Outcome ro = right.Evaluate();

                    // todo: ported as is from TokensTable — the upper bound is excluded, so 1..6 gives 1-5;
                    //  should the count be ro - lo + 1?
                    IEnumerable<int> ints = Enumerable.Range(lo, ro - lo);
                    IEnumerable<INumeric> nodes = ints.Select(x => x.AsConstant());

                    return Node.Value.Sequence(nodes);
                })

                // unary
                .Unary<IAssertion>("not", static node => node.Not())
                .Unary<INumeric>("negate", static node => node.Negate())

                // arithmetics
                .Binary<INumeric, INumeric>("multiply", static (left, right) => left.Multiply(right))
                .Binary<INumeric, INumeric>("divide_up", static (left, right) => left.DivideRoundUp(right))
                .Binary<INumeric, INumeric>("divide_down", static (left, right) => left.DivideRoundDown(right))
                .Binary<INumeric, INumeric>("add", static (left, right) => left.Add(right))
                .Binary<INumeric, INumeric>("subtract", static (left, right) => left.Subtract(right))

                // comparison
                .Binary<INumeric, INumeric>("greater_or_equal", static (left, right) => left.GreaterThanOrEqual(right))
                .Binary<INumeric, INumeric>("less_or_equal", static (left, right) => left.LessThanOrEqual(right))
                .Binary<INumeric, INumeric>("greater", static (left, right) => left.GreaterThan(right))
                .Binary<INumeric, INumeric>("less", static (left, right) => left.LessThan(right))

                // equality
                .Binary<INumeric, INumeric>("equal<int>", static (left, right) => left.Equal(right))
                .Binary<IAssertion, IAssertion>("equal<bool>", static (left, right) => left.Equal(right))
                .Binary<INumeric, INumeric>("not_equal<int>", static (left, right) => left.NotEqual(right))
                .Binary<IAssertion, IAssertion>("not_equal<bool>", static (left, right) => left.NotEqual(right))

                // logical
                .Binary<IAssertion, IAssertion>("and", static (left, right) => left.And(right))
                .Binary<IAssertion, IAssertion>("or", static (left, right) => left.Or(right))

                // conditional
                // todo: the result is a Conditional (IOperation), which the grammar also allows as a number, but the core
                //  has no IOperation -> INumeric conversion: "(false ? d4) + 3" fails with ArgumentTypeError;
                //  once there is one, register it with .Cast<IOperation, INumeric>(...)
                .Binary<IAssertion, INumeric>("when_true", static (condition, value) => value.WhenTrue(condition));
                // todo when_true_false
    }
}
