using System;
using System.Linq;
using System.Reflection;
using System.Text;
using DiceRoll.Input.Parsing.Grammars;

namespace DiceRoll.Input.Parsing
{
    /// <summary>Ввод разобран, но из грамматического дерева не удалось построить узел ядра.</summary>
    public abstract class BuildError : ParseError
    {
        /// <summary>Узел грамматического дерева, на котором построение остановилось.</summary>
        public SyntaxNode Syntax { get; }

        public override int Position => Syntax.Position;

        private protected BuildError(string input, SyntaxNode syntax) : base(input) =>
            Syntax = syntax;

        /// <summary>Что пошло не так, одной строкой.</summary>
        protected abstract string Description { get; }

        public override string Message
        {
            get
            {
                StringBuilder builder = new();

                builder.AppendLine($"{Description} At position {Position}:");
                builder.Append(Pointer(Position, Syntax.Length));

                return builder.ToString();
            }
        }

        /// <summary>Читаемое имя типа узла: из <see cref="BaseTypeAttribute"/>, если он есть.</summary>
        private protected static string NameOf(Type type)
        {
            string ReadableName(Type t) => t.GetCustomAttribute<BaseTypeAttribute>(inherit: true)?.ReadableName;

            return ReadableName(type) ??
                   type.GetInterfaces().Select(ReadableName).FirstOrDefault(x => x is not null) ??
                   type.Name;
        }
    }

    /// <summary>Для правила не зарегистрирован обработчик.</summary>
    public sealed class MissingHandlerError : BuildError
    {
        public string Rule { get; }

        internal MissingHandlerError(string input, RuleNode syntax) : base(input, syntax) =>
            Rule = syntax.Name;

        protected override string Description =>
            $"'{Rule}' is recognized, but there is no handler that turns it into a node.";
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

        protected override string Description =>
            $"'{Rule}' expects {NameOf(Expected)} here, but '{Syntax.Text}' is {NameOf(Actual)}.";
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

        protected override string Description =>
            $"'{Rule}' failed: {Exception.Message}";
    }

    /// <summary>Узел дерева не может быть аргументом обработчика этого вида.</summary>
    public sealed class UnsupportedArgumentError : BuildError
    {
        public string Rule { get; }

        internal UnsupportedArgumentError(string input, SyntaxNode argument, string rule) : base(input, argument) =>
            Rule = rule;

        protected override string Description =>
            $"'{Rule}' can't take '{Syntax.Text}' ({Syntax.GetType().Name}) as an argument.";
    }
}
