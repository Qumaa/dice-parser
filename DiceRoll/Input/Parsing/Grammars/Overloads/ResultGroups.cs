using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>В какие группы попадает каждый вариант перегрузки.</summary>
    internal abstract class ResultGroups
    {
        /// <summary>По умолчанию: группа типа, если все места сигнатуры одного типа, иначе никакая.</summary>
        public static readonly ResultGroups ByType = new ByTypeGroups();

        public static readonly ResultGroups None = new NoGroups();

        public abstract IEnumerable<string> Of(OverloadSignature signature);

        private sealed class ByTypeGroups : ResultGroups
        {
            public override IEnumerable<string> Of(OverloadSignature signature) =>
                signature.IsUniform ? new[] { signature[0] } : Array.Empty<string>();
        }

        private sealed class NoGroups : ResultGroups
        {
            public override IEnumerable<string> Of(OverloadSignature signature) =>
                Array.Empty<string>();
        }
    }

    /// <summary>Одни и те же группы для всех вариантов.</summary>
    internal sealed class FixedResultGroups : ResultGroups
    {
        private readonly string[] _groups;

        public FixedResultGroups(IEnumerable<string> groups)
        {
            ArgumentNullException.ThrowIfNull(groups);

            _groups = groups.ToArray();

            if (_groups.Length == 0)
                throw new ArgumentException("At least one group is required; use ReturnsNothing() for none.",
                    nameof(groups));

            foreach (string group in _groups)
                GrammarBuilder.ValidateName(group);
        }

        public override IEnumerable<string> Of(OverloadSignature signature) =>
            _groups;
    }

    /// <summary>Группы, вычисленные по сигнатуре варианта (пустой набор — никуда).</summary>
    internal sealed class PerSignatureResultGroups : ResultGroups
    {
        private readonly Func<OverloadSignature, IEnumerable<string>> _groups;

        public PerSignatureResultGroups(Func<OverloadSignature, IEnumerable<string>> groups) =>
            _groups = groups ?? throw new ArgumentNullException(nameof(groups));

        public override IEnumerable<string> Of(OverloadSignature signature)
        {
            string[] groups = (_groups(signature) ?? throw new ArgumentException(
                $"The result groups of signature '{signature}' are null; return an empty set for none.")).ToArray();

            foreach (string group in groups)
                GrammarBuilder.ValidateName(group);

            return groups;
        }
    }
}
