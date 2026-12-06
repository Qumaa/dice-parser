using System;
using System.Collections.Generic;
using System.Linq;
using DiceRoll.Parsing.Grammars;

namespace DiceRoll.Parsing.Expressions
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
            Arguments = arguments;
        }

        /// <summary>
        /// Тот же фрагмент ввода, но как <paramref name="node"/> — узел, к которому его привели для обработчика
        /// (сравнение как условие). Если приведения не было, — сам узел.
        /// </summary>
        internal ExpressionNode As(INode node) =>
            ReferenceEquals(node, Node) ? this : new ExpressionNode(node, Syntax, Arguments);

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

    /// <summary>Выражение не получилось: ввод не разобран (<see cref="ParseFailure"/>) или не построен (<see cref="BuildFailure"/>).</summary>
    public abstract class ExpressionError : ExpressionResult
    {
        private protected ExpressionError() { }

        /// <summary>Описание ошибки с именами языка, которым разбирался ввод.</summary>
        public abstract string Message { get; }

        public override string ToString() =>
            Message;
    }

    public sealed class ParseFailure : ExpressionError
    {
        private readonly DisplayNames _names;

        public ParseError Error { get; }

        public override string Message => Error.Format(_names);

        internal ParseFailure(ParseError error, DisplayNames names)
        {
            Error = error;
            _names = names;
        }
    }

    /// <summary>Ввод читается несколькими способами, и язык не выбирает между ними.</summary>
    public sealed class AmbiguousExpression : ExpressionError
    {
        public string Input { get; }

        /// <summary>Все прочтения ввода (грамматические деревья).</summary>
        public IReadOnlyList<SyntaxNode> Readings { get; }

        public override string Message =>
            $"'{Input}' is ambiguous, {Readings.Count} readings:{Environment.NewLine}" +
            string.Join(Environment.NewLine, Readings.Select(x => "  " + x));

        internal AmbiguousExpression(string input, IReadOnlyList<SyntaxNode> readings)
        {
            Input = input;
            Readings = readings;
        }
    }

    public sealed class BuildFailure : ExpressionError
    {
        private readonly ExpressionNames _names;

        public BuildError Error { get; }

        public override string Message => Error.Format(_names);

        internal BuildFailure(BuildError error, ExpressionNames names)
        {
            Error = error;
            _names = names;
        }
    }
}
