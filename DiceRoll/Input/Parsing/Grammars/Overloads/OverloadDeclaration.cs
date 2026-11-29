using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Готовая перегрузка: по правилу на сигнатуру, группа с именем перегрузки над всеми вариантами,
    /// группы результата и (по желанию) предпочтение вариантов в порядке объявления.
    /// </summary>
    internal sealed class OverloadDeclaration
    {
        public string Name { get; }

        /// <summary>Варианты в порядке объявления сигнатур (см. <see cref="OverloadNaming"/>).</summary>
        public IReadOnlyList<OverloadVariant> Variants { get; }

        private readonly Func<OverloadSignature, Pattern> _pattern;
        private readonly ResultGroups _resultGroups;
        private readonly bool _preferInOrder;

        public OverloadDeclaration(string name, IReadOnlyList<OverloadSignature> signatures,
            Func<OverloadSignature, Pattern> pattern, ResultGroups resultGroups, bool preferInOrder)
        {
            GrammarBuilder.ValidateName(name);
            ArgumentNullException.ThrowIfNull(signatures);
            ArgumentNullException.ThrowIfNull(pattern);
            ArgumentNullException.ThrowIfNull(resultGroups);

            if (signatures.Count == 0)
                throw new ArgumentException($"Overload '{name}' needs at least one signature.", nameof(signatures));

            if (signatures.Any(x => x.Count == 0))
                throw new ArgumentException($"Overload '{name}' has a signature without types.", nameof(signatures));

            Name = name;
            Variants = OverloadNaming.Variants(name, signatures);
            _pattern = pattern;
            _resultGroups = resultGroups;
            _preferInOrder = preferInOrder;

            if (Variants.Select(x => x.Name).Distinct().Count() != Variants.Count)
                throw new ArgumentException($"Overload '{name}' declares the same signature twice.", nameof(signatures));
        }

        public void DeclareIn(GrammarBuilder builder)
        {
            foreach (OverloadVariant variant in Variants)
            {
                builder.Rule(variant.Name, _pattern(variant.Signature) ?? throw new ArgumentException(
                    $"The pattern of '{variant.Name}' is null."));

                foreach (string group in _resultGroups.Of(variant.Signature))
                    builder.Group(group, variant.Name);
            }

            builder.Group(Name, Variants.Select(x => x.Name).ToArray());

            if (!_preferInOrder)
                return;

            for (int i = 0; i < Variants.Count; i++)
            for (int j = i + 1; j < Variants.Count; j++)
                builder.Prefer(Variants[i].Name, Variants[j].Name);
        }
    }
}
