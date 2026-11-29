using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace DiceRoll.Input.Parsing.Grammars
{
    /// <summary>
    /// Типы (группы) аргументов одного варианта по порядку мест: <c>seq,int</c>. Пустая — у операнда, у которого
    /// аргументов нет; у перегрузки такой быть не может.
    /// </summary>
    internal sealed class OverloadSignature : IReadOnlyList<string>
    {
        private readonly string[] _types;

        public OverloadSignature(IEnumerable<string> types)
        {
            ArgumentNullException.ThrowIfNull(types);

            _types = types.ToArray();

            foreach (string type in _types)
                GrammarBuilder.ValidateName(type);
        }

        public OverloadSignature(params string[] types) : this((IEnumerable<string>)types) { }

        public int Count => _types.Length;

        public string this[int index] => _types[index];

        /// <summary>Все места одного типа.</summary>
        public bool IsUniform => _types.Distinct().Count() == 1;

        public IEnumerator<string> GetEnumerator() =>
            ((IEnumerable<string>)_types).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() =>
            GetEnumerator();

        public bool SameAs(OverloadSignature other) =>
            _types.SequenceEqual(other._types);

        public override string ToString() =>
            string.Join(",", _types);
    }

    /// <summary>Вариант перегрузки: правило с именем <see cref="Name"/> для сигнатуры <see cref="Signature"/>.</summary>
    internal sealed class OverloadVariant
    {
        public string Name { get; }

        public OverloadSignature Signature { get; }

        public OverloadVariant(string name, OverloadSignature signature)
        {
            Name = name;
            Signature = signature;
        }

        public override string ToString() =>
            Name;
    }

    /// <summary>
    /// Имена вариантов одной перегрузки: полная сигнатура (<c>compare&lt;seq,int&gt;</c>), а если все места одного
    /// типа и все сигнатуры перегрузки одной длины — только этот тип (<c>equal&lt;int&gt;</c>).
    /// </summary>
    internal sealed class OverloadNaming
    {
        private readonly string _name;
        private readonly bool _sameLength;

        public OverloadNaming(string name, IEnumerable<OverloadSignature> signatures)
        {
            _name = name;
            _sameLength = signatures.Select(x => x.Count).Distinct().Count() == 1;
        }

        public OverloadVariant VariantOf(OverloadSignature signature) =>
            new(_sameLength && signature.IsUniform ? $"{_name}<{signature[0]}>" : $"{_name}<{signature}>", signature);

        public static IReadOnlyList<OverloadVariant> Variants(string name, IReadOnlyList<OverloadSignature> signatures)
        {
            OverloadNaming naming = new(name, signatures);
            return signatures.Select(naming.VariantOf).ToArray();
        }
    }
}
