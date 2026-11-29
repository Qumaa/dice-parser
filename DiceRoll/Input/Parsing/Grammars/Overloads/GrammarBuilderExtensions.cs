using System;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Сокращения, собранные из базовых объявлений <see cref="GrammarBuilder"/> (Rule, Group, Tighter, Prefer),
    /// — сам движок их не знает.
    /// </summary>
    public static class GrammarBuilderExtensions
    {
        /// <summary>Одно правило в нескольких вариантах по сигнатурам типов (см. <see cref="OverloadBuilder{TParent}"/>).</summary>
        public static OverloadBuilder<GrammarBuilder> Overloaded(this GrammarBuilder builder, string name)
        {
            ArgumentNullException.ThrowIfNull(builder);

            return new OverloadBuilder<GrammarBuilder>(builder, name, static (parent, declaration) =>
            {
                declaration.DeclareIn(parent);
                return parent;
            });
        }

        /// <summary>Каждый уровень связывает сильнее следующего (от самого сильного к самому слабому).</summary>
        public static GrammarBuilder Precedence(this GrammarBuilder builder, params string[] levels)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentNullException.ThrowIfNull(levels);

            for (int i = 0; i + 1 < levels.Length; i++)
                builder.Tighter(levels[i], levels[i + 1]);

            return builder;
        }
    }
}
