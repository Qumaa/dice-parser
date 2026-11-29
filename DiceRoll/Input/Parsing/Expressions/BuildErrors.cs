using System;
using System.Text;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing.Expressions
{
    /// <summary>Ввод разобран, но из грамматического дерева не удалось построить узел ядра.</summary>
    public abstract class BuildError
    {
        public string Input { get; }

        /// <summary>Узел грамматического дерева, на котором построение остановилось.</summary>
        public SyntaxNode Syntax { get; }

        public int Position => Syntax.Position;

        /// <summary>Описание с техническими именами.</summary>
        public string Message => Format(ExpressionNames.Technical);

        private protected BuildError(string input, SyntaxNode syntax)
        {
            Input = input;
            Syntax = syntax;
        }

        /// <summary>Что пошло не так, одной строкой.</summary>
        protected abstract string Describe(ExpressionNames names);

        public string Format(ExpressionNames names)
        {
            StringBuilder builder = new();

            builder.AppendLine($"{Describe(names)} At position {Position}:");
            builder.Append(InputPointer.Draw(Input, Position, Syntax.Length));

            return builder.ToString();
        }

        public override string ToString() =>
            Message;
    }

    /// <summary>Для правила не зарегистрирован обработчик.</summary>
    public sealed class MissingHandlerError : BuildError
    {
        public string Rule { get; }

        internal MissingHandlerError(string input, RuleNode syntax) : base(input, syntax) =>
            Rule = syntax.Name;

        protected override string Describe(ExpressionNames names) =>
            $"'{names.Of(Rule)}' is recognized, but there is no handler that turns it into a node.";
    }

    /// <summary>Аргумент обработчика оказался узлом не того типа, и приведения к нужному типу нет.</summary>
    public sealed class ArgumentTypeError : BuildError
    {
        public string Rule { get; }

        public Type Expected { get; }

        public Type Actual { get; }

        internal ArgumentTypeError(string input, SyntaxNode argument, string rule, Type expected, Type actual) :
            base(input, argument)
        {
            Rule = rule;
            Expected = expected;
            Actual = actual;
        }

        protected override string Describe(ExpressionNames names) =>
            $"'{names.Of(Rule)}' expects {names.OfType(Expected)} here, but '{Syntax.Text}' is {names.OfType(Actual)}.";
    }

    /// <summary>Обработчик бросил исключение.</summary>
    public sealed class HandlerFailureError : BuildError
    {
        public string Rule { get; }

        public Exception Exception { get; }

        internal HandlerFailureError(string input, RuleNode syntax, Exception exception) : base(input, syntax)
        {
            Rule = syntax.Name;
            Exception = exception;
        }

        protected override string Describe(ExpressionNames names) =>
            $"'{names.Of(Rule)}' failed: {Exception.Message}";
    }

    /// <summary>Узел дерева не может быть аргументом обработчика этого вида.</summary>
    public sealed class UnsupportedArgumentError : BuildError
    {
        public string Rule { get; }

        internal UnsupportedArgumentError(string input, SyntaxNode argument, string rule) : base(input, argument) =>
            Rule = rule;

        protected override string Describe(ExpressionNames names) =>
            $"'{names.Of(Rule)}' can't take '{Syntax.Text}' ({Syntax.GetType().Name}) as an argument.";
    }
}
