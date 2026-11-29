using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>
    /// Перегрузка, у каждой сигнатуры которой свой обработчик:
    /// <code>
    /// Overloaded("when_true_false")
    ///     .Signature("int", Handler.Ternary&lt;IAssertion, INumeric, INumeric&gt;(...))
    ///     .Signature("seq", Handler.Ternary&lt;IAssertion, INumericSequence, INumericSequence&gt;(...))
    ///     .CompleteAs(t => Sequence(Reference("bool"), Literal("?"), Reference(t), Literal(":"), Reference(t)))
    /// </code>
    /// Все сигнатуры такой перегрузки объявляются с обработчиком.
    /// </summary>
    public abstract class HandledOverloadSignatures<TEngine, TSelf>
        where TEngine : OverloadSignatures<ExpressionLanguageBuilder, TEngine>
        where TSelf : HandledOverloadSignatures<TEngine, TSelf>
    {
        private readonly List<HandledSignature> _handlers = new();

        private protected TEngine Overload { get; }

        private protected HandledOverloadSignatures(TEngine overload, string[] types, Handler handler)
        {
            Overload = overload;
            Remember(types, handler);
        }

        private protected TSelf Self => (TSelf)this;

        /// <inheritdoc cref="OverloadSignatures{TParent,TSelf}.Returns(string[])"/>
        public TSelf Returns(params string[] groups)
        {
            Overload.Returns(groups);
            return Self;
        }

        /// <inheritdoc cref="OverloadSignatures{TParent,TSelf}.ReturnsNothing"/>
        public TSelf ReturnsNothing()
        {
            Overload.ReturnsNothing();
            return Self;
        }

        /// <inheritdoc cref="OverloadSignatures{TParent,TSelf}.PreferInOrder"/>
        public TSelf PreferInOrder()
        {
            Overload.PreferInOrder();
            return Self;
        }

        /// <summary>Запоминает обработчик сигнатуры, уже добавленной в <see cref="Overload"/>.</summary>
        private protected TSelf Remember(string[] types, Handler handler)
        {
            ArgumentNullException.ThrowIfNull(handler);

            _handlers.Add(new HandledSignature(types, handler));
            return Self;
        }

        private protected ExpressionLanguageBuilder Complete(Func<OverloadSignature, Pattern> pattern) =>
            Overload.Parent.DeclareOverload(Overload.Declare(pattern), new VariantHandlers(HandlerOf));

        private Handler HandlerOf(OverloadSignature signature) =>
            _handlers.First(x => x.Types.SequenceEqual(signature)).Handler;

        private sealed class HandledSignature
        {
            public IReadOnlyList<string> Types { get; }

            public Handler Handler { get; }

            public HandledSignature(IReadOnlyList<string> types, Handler handler)
            {
                Types = types;
                Handler = handler;
            }
        }
    }

    public sealed class HandledOverload1 : HandledOverloadSignatures<Overload1<ExpressionLanguageBuilder>, HandledOverload1>
    {
        internal HandledOverload1(Overload1<ExpressionLanguageBuilder> overload, string type, Handler handler) :
            base(overload, new[] { type }, handler) { }

        public HandledOverload1 Signature(string type, Handler handler)
        {
            Overload.Signature(type);
            return Remember(new[] { type }, handler);
        }

        /// <inheritdoc cref="Overload1{TParent}.Returns(Func{string, IEnumerable{string}})"/>
        public HandledOverload1 Returns(Func<string, IEnumerable<string>> groups)
        {
            Overload.Returns(groups);
            return Self;
        }

        /// <summary>Паттерн варианта по его типу.</summary>
        public ExpressionLanguageBuilder CompleteAs(Func<string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0]));
        }
    }

    public sealed class HandledOverload2 : HandledOverloadSignatures<Overload2<ExpressionLanguageBuilder>, HandledOverload2>
    {
        internal HandledOverload2(Overload2<ExpressionLanguageBuilder> overload, string first, string second,
            Handler handler) : base(overload, new[] { first, second }, handler) { }

        public HandledOverload2 Signature(string first, string second, Handler handler)
        {
            Overload.Signature(first, second);
            return Remember(new[] { first, second }, handler);
        }

        /// <inheritdoc cref="Overload2{TParent}.Returns(Func{string, string, IEnumerable{string}})"/>
        public HandledOverload2 Returns(Func<string, string, IEnumerable<string>> groups)
        {
            Overload.Returns(groups);
            return Self;
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public ExpressionLanguageBuilder CompleteAs(Func<string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1]));
        }
    }

    public sealed class HandledOverload3 : HandledOverloadSignatures<Overload3<ExpressionLanguageBuilder>, HandledOverload3>
    {
        internal HandledOverload3(Overload3<ExpressionLanguageBuilder> overload, string first, string second,
            string third, Handler handler) : base(overload, new[] { first, second, third }, handler) { }

        public HandledOverload3 Signature(string first, string second, string third, Handler handler)
        {
            Overload.Signature(first, second, third);
            return Remember(new[] { first, second, third }, handler);
        }

        /// <inheritdoc cref="Overload3{TParent}.Returns(Func{string, string, string, IEnumerable{string}})"/>
        public HandledOverload3 Returns(Func<string, string, string, IEnumerable<string>> groups)
        {
            Overload.Returns(groups);
            return Self;
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public ExpressionLanguageBuilder CompleteAs(Func<string, string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1], x[2]));
        }
    }

    public sealed class HandledOverload4 : HandledOverloadSignatures<Overload4<ExpressionLanguageBuilder>, HandledOverload4>
    {
        internal HandledOverload4(Overload4<ExpressionLanguageBuilder> overload, string first, string second,
            string third, string fourth, Handler handler) :
            base(overload, new[] { first, second, third, fourth }, handler) { }

        public HandledOverload4 Signature(string first, string second, string third, string fourth, Handler handler)
        {
            Overload.Signature(first, second, third, fourth);
            return Remember(new[] { first, second, third, fourth }, handler);
        }

        /// <inheritdoc cref="Overload4{TParent}.Returns(Func{string, string, string, string, IEnumerable{string}})"/>
        public HandledOverload4 Returns(Func<string, string, string, string, IEnumerable<string>> groups)
        {
            Overload.Returns(groups);
            return Self;
        }

        /// <summary>Паттерн варианта по его типам.</summary>
        public ExpressionLanguageBuilder CompleteAs(Func<string, string, string, string, Pattern> pattern)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            return Complete(x => pattern(x[0], x[1], x[2], x[3]));
        }
    }
}
