using System;
using System.Collections.Generic;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>Итоговое дерево выражения: узлы ядра, связанные с фрагментами ввода, из которых они построены.</summary>
    public sealed class ExpressionTree
    {
        public string Input { get; }

        public ExpressionNode Root { get; }

        internal ExpressionTree(string input, ExpressionNode root)
        {
            Input = input;
            Root = root;
        }
    }

    public sealed class ExpressionNode
    {
        /// <summary>Узел ядра, построенный обработчиком.</summary>
        public INode Node { get; }

        /// <summary>Узел грамматического дерева, из которого построен <see cref="Node"/>.</summary>
        public RuleNode Syntax { get; }

        /// <summary>Узлы, которые обработчик получил на вход. Пусто для операндов.</summary>
        public IReadOnlyList<ExpressionNode> Arguments { get; }

        public string Rule => Syntax.Name;

        public Substring Text => Syntax.Text;

        public bool IsOperand => Arguments.Count == 0;

        internal ExpressionNode(INode node, RuleNode syntax, IReadOnlyList<ExpressionNode> arguments)
        {
            Node = node;
            Syntax = syntax;
            Arguments = arguments ?? Array.Empty<ExpressionNode>();
        }

        public override string ToString() =>
            $"{Rule} '{Text}'";
    }

    public abstract class ExpressionResult
    {
        private protected ExpressionResult() { }
    }

    public sealed class BuiltExpression : ExpressionResult
    {
        public ExpressionTree Tree { get; }

        internal BuiltExpression(ExpressionTree tree) =>
            Tree = tree;
    }

    /// <summary>Ошибка разбора (<see cref="SyntaxError"/>, <see cref="RelationError"/>...) или построения (<see cref="BuildError"/>).</summary>
    public sealed class ExpressionError : ExpressionResult
    {
        public ParseError Error { get; }

        internal ExpressionError(ParseError error) =>
            Error = error;

        public override string ToString() =>
            Error.Message;
    }
}
