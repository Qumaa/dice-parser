using System;
using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>
    /// Имена правил (из базового языка) и имена типов узлов — последние нужны только ошибкам построения.
    /// </summary>
    public sealed class ExpressionNames : DisplayNames
    {
        public new static readonly ExpressionNames Technical = new(DisplayNames.Technical, Array.Empty<NodeTypeName>());

        private readonly DisplayNames _rules;
        private readonly IReadOnlyList<NodeTypeName> _types;

        /// <param name="types">Именованные типы узлов; при поиске имени побеждает первый подходящий.</param>
        internal ExpressionNames(DisplayNames rules, IReadOnlyList<NodeTypeName> types)
        {
            _rules = rules;
            _types = types;
        }

        public override string Of(string ruleOrGroup) =>
            _rules.Of(ruleOrGroup);

        /// <summary>Имя типа узла: сам тип, если он назван, иначе первый названный тип, который он реализует.</summary>
        public string OfType(Type type)
        {
            foreach (NodeTypeName named in _types)
                if (named.Type == type)
                    return named.Name;

            foreach (NodeTypeName named in _types)
                if (named.Type.IsAssignableFrom(type))
                    return named.Name;

            return type.Name;
        }
    }

    /// <summary>Читаемое имя типа узлов ядра.</summary>
    internal sealed class NodeTypeName
    {
        public Type Type { get; }

        public string Name { get; }

        public NodeTypeName(Type type, string name)
        {
            Type = type;
            Name = name;
        }
    }
}
