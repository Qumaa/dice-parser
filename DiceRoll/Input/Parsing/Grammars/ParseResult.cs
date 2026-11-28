using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DiceRoll.Input.Parsing.Grammars
{
    public abstract class ParseResult
    {
        public string Input { get; }

        private protected ParseResult(string input) =>
            Input = input;
    }

    /// <summary>Ввод читается ровно одним способом.</summary>
    public sealed class DefiniteResult : ParseResult
    {
        public SyntaxNode Tree { get; }

        internal DefiniteResult(string input, SyntaxNode tree) : base(input) =>
            Tree = tree;

        public override string ToString() =>
            Tree.ToString();
    }

    /// <summary>Ввод читается несколькими способами, и отношения грамматики не выбирают между ними.</summary>
    public sealed class AmbiguousResult : ParseResult
    {
        public IReadOnlyList<SyntaxNode> Trees { get; }

        internal AmbiguousResult(string input, IReadOnlyList<SyntaxNode> trees) : base(input) =>
            Trees = trees;

        public override string ToString() =>
            $"'{Input}' is ambiguous, {Trees.Count} readings:{Environment.NewLine}" +
            string.Join(Environment.NewLine, Trees.Select(x => "  " + x));
    }

    public sealed class ErrorResult : ParseResult
    {
        public ParseError Error { get; }

        internal ErrorResult(string input, ParseError error) : base(input) =>
            Error = error;

        public override string ToString() =>
            Error.ToString();
    }

    public abstract class ParseError
    {
        public string Input { get; }

        /// <summary>Позиция во вводе, к которой относится ошибка.</summary>
        public abstract int Position { get; }

        private protected ParseError(string input) =>
            Input = input;

        /// <summary>Многострочное описание: что произошло, где (с указателем под вводом) и почему.</summary>
        public abstract string Message { get; }

        public override string ToString() =>
            Message;

        /// <summary>Ввод и строка с «^» под участком [position, position + length).</summary>
        private protected string Pointer(int position, int length = 1, string indent = "  ")
        {
            // keep columns aligned: every character of the input takes exactly one column
            string line = new(Input.Select(c => char.IsWhiteSpace(c) ? ' ' : c).ToArray());
            string marks = new string(' ', position) + new string('^', Math.Max(1, length));

            return $"{indent}{line}{Environment.NewLine}{indent}{marks}";
        }
    }

    public sealed class EmptyInputError : ParseError
    {
        public override int Position => 0;

        public override string Message => "Input is empty.";

        internal EmptyInputError(string input) : base(input) { }
    }

    /// <summary>Текст в какой-то позиции не подходит ни под одно продолжение.</summary>
    public sealed class SyntaxError : ParseError
    {
        private readonly string _start;

        public override int Position { get; }

        /// <summary>Что ожидалось в <see cref="Position"/> и какими правилами.</summary>
        public IReadOnlyList<ExpectedTerminal> Expected { get; }

        /// <summary>
        /// Конец самого длинного начала ввода, которое целиком читается как стартовое правило, или -1.
        /// </summary>
        public int ReadablePrefixEnd { get; }

        internal SyntaxError(string input, string start, int position, IReadOnlyList<ExpectedTerminal> expected,
            int readablePrefixEnd) : base(input)
        {
            _start = start;
            Position = position;
            Expected = expected;
            ReadablePrefixEnd = readablePrefixEnd;
        }

        public override string Message
        {
            get
            {
                string found = Position >= Input.Length ? "end of input" : $"'{Input[Position]}'";
                StringBuilder builder = new();

                builder.AppendLine($"Unexpected {found} at position {Position}:");
                builder.Append(Pointer(Position));

                if (Expected.Count > 0)
                {
                    builder.AppendLine();
                    builder.Append($"Expected: {string.Join(", ", Expected)}.");
                }

                if (ReadablePrefixEnd > 0)
                {
                    builder.AppendLine();
                    builder.Append(
                        $"'{Input.Substring(0, ReadablePrefixEnd).Trim()}' alone reads as '{_start}', " +
                        $"but '{Input.Substring(ReadablePrefixEnd).Trim()}' after it doesn't fit.");
                }

                return builder.ToString();
            }
        }
    }

    public sealed class ExpectedTerminal
    {
        public string Description { get; }

        /// <summary>Правила, которые могли бы продолжиться этим терминалом.</summary>
        public IReadOnlyList<string> WantedBy { get; }

        internal ExpectedTerminal(string description, IReadOnlyList<string> wantedBy)
        {
            Description = description;
            WantedBy = wantedBy;
        }

        public override string ToString() =>
            $"{Description} ({string.Join(", ", WantedBy)})";
    }

    /// <summary>Ввод распознаётся, но каждое его прочтение нарушает какое-то отношение грамматики.</summary>
    public sealed class RelationError : ParseError
    {
        private readonly string _start;

        public override int Position => Readings.Count > 0 ? Readings[0].Child.Position : 0;

        /// <summary>Отброшенные прочтения (не больше нескольких) с первым нарушением в каждом.</summary>
        public IReadOnlyList<RejectedReading> Readings { get; }

        internal RelationError(string input, string start, IReadOnlyList<RejectedReading> readings) : base(input)
        {
            _start = start;
            Readings = readings;
        }

        public override string Message
        {
            get
            {
                StringBuilder builder = new();
                builder.Append($"'{Input.Trim()}' reads as '{_start}' only in ways forbidden by the grammar relations:");

                foreach (RejectedReading reading in Readings)
                {
                    builder.AppendLine();
                    builder.AppendLine($"  {reading.Tree}");
                    builder.AppendLine($"    '{reading.Child.Text}' can't be here: {reading.Reason}");
                    builder.Append(Pointer(reading.Child.Position, reading.Child.Length, "    "));
                }

                return builder.ToString();
            }
        }
    }

    public sealed class RejectedReading
    {
        public SyntaxNode Tree { get; }

        public RuleNode Parent { get; }

        public SyntaxNode Child { get; }

        public string Reason { get; }

        internal RejectedReading(SyntaxNode tree, RuleNode parent, SyntaxNode child, string reason)
        {
            Tree = tree;
            Parent = parent;
            Child = child;
            Reason = reason;
        }
    }

    public sealed class GrammarException : Exception
    {
        public IReadOnlyList<string> Errors { get; }

        public GrammarException(IReadOnlyList<string> errors) :
            base("Invalid grammar:" + Environment.NewLine + string.Join(Environment.NewLine, errors.Select(x => " - " + x))) =>
            Errors = errors.ToArray();
    }
}
