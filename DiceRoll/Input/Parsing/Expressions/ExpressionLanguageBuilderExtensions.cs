using System;
using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>Перегрузки для <see cref="ExpressionLanguageBuilder"/>: то же, что у движка, плюс обработчик каждого варианта.</summary>
    public static class ExpressionLanguageBuilderExtensions
    {
        /// <summary>
        /// Одно правило в нескольких вариантах по сигнатурам типов (см. <see cref="OverloadBuilder{TParent}"/>).
        /// Обработчики вариантов задаются вторым аргументом <c>CompleteAs</c>; без него варианты только разбираются.
        /// </summary>
        public static OverloadBuilder<ExpressionLanguageBuilder> Overloaded(this ExpressionLanguageBuilder builder,
            string name)
        {
            ArgumentNullException.ThrowIfNull(builder);

            return new OverloadBuilder<ExpressionLanguageBuilder>(builder, name,
                static (parent, declaration) => parent.DeclareOverload(declaration));
        }

        /// <summary>Первая сигнатура перегрузки со своим обработчиком (см. <see cref="HandledOverload1"/>).</summary>
        public static HandledOverload1 Signature(this OverloadBuilder<ExpressionLanguageBuilder> overload,
            string type, Handler handler) =>
            new(overload.Signature(type), type, handler);

        /// <inheritdoc cref="Signature(OverloadBuilder{ExpressionLanguageBuilder}, string, Handler)"/>
        public static HandledOverload2 Signature(this OverloadBuilder<ExpressionLanguageBuilder> overload,
            string first, string second, Handler handler) =>
            new(overload.Signature(first, second), first, second, handler);

        /// <inheritdoc cref="Signature(OverloadBuilder{ExpressionLanguageBuilder}, string, Handler)"/>
        public static HandledOverload3 Signature(this OverloadBuilder<ExpressionLanguageBuilder> overload,
            string first, string second, string third, Handler handler) =>
            new(overload.Signature(first, second, third), first, second, third, handler);

        /// <inheritdoc cref="Signature(OverloadBuilder{ExpressionLanguageBuilder}, string, Handler)"/>
        public static HandledOverload4 Signature(this OverloadBuilder<ExpressionLanguageBuilder> overload,
            string first, string second, string third, string fourth, Handler handler) =>
            new(overload.Signature(first, second, third, fourth), first, second, third, fourth, handler);

        /// <param name="handler">Обработчик варианта по его типу.</param>
        public static ExpressionLanguageBuilder CompleteAs(this Overload1<ExpressionLanguageBuilder> overload,
            Func<string, Pattern> pattern, Func<string, Handler> handler)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(handler);

            return overload.Parent.DeclareOverload(overload.Declare(x => pattern(x[0])),
                new VariantHandlers(x => handler(x[0])));
        }

        /// <param name="handler">Обработчик варианта по его типам.</param>
        public static ExpressionLanguageBuilder CompleteAs(this Overload2<ExpressionLanguageBuilder> overload,
            Func<string, string, Pattern> pattern, Func<string, string, Handler> handler)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(handler);

            return overload.Parent.DeclareOverload(overload.Declare(x => pattern(x[0], x[1])),
                new VariantHandlers(x => handler(x[0], x[1])));
        }

        /// <param name="handler">Обработчик варианта по его типам.</param>
        public static ExpressionLanguageBuilder CompleteAs(this Overload3<ExpressionLanguageBuilder> overload,
            Func<string, string, string, Pattern> pattern, Func<string, string, string, Handler> handler)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(handler);

            return overload.Parent.DeclareOverload(overload.Declare(x => pattern(x[0], x[1], x[2])),
                new VariantHandlers(x => handler(x[0], x[1], x[2])));
        }

        /// <param name="handler">Обработчик варианта по его типам.</param>
        public static ExpressionLanguageBuilder CompleteAs(this Overload4<ExpressionLanguageBuilder> overload,
            Func<string, string, string, string, Pattern> pattern, Func<string, string, string, string, Handler> handler)
        {
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(handler);

            return overload.Parent.DeclareOverload(overload.Declare(x => pattern(x[0], x[1], x[2], x[3])),
                new VariantHandlers(x => handler(x[0], x[1], x[2], x[3])));
        }
    }

    /// <summary>Обработчики вариантов перегрузки: обработчик для сигнатуры каждого варианта.</summary>
    internal sealed class VariantHandlers
    {
        private readonly Func<OverloadSignature, Handler> _factory;

        public VariantHandlers(Func<OverloadSignature, Handler> factory) =>
            _factory = factory;

        public Handler For(OverloadVariant variant) =>
            _factory(variant.Signature) ?? throw new ArgumentException(
                $"The handler of '{variant.Name}' is null; declare the overload without handlers instead.");
    }
}
