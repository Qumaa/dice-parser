using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DiceRoll.Parsing.Grammars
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
        private readonly DisplayNames _names;

        public ParseError Error { get; }

        /// <summary>Описание ошибки с именами языка, которым разбирался ввод.</summary>
        public string Message => Error.Format(_names);

        internal ErrorResult(string input, ParseError error) : this(input, error, DisplayNames.Technical) { }

        internal ErrorResult(string input, ParseError error, DisplayNames names) : base(input)
        {
            Error = error;
            _names = names;
        }

        internal ErrorResult WithNames(DisplayNames names) =>
            new(Input, Error, names);

        public override string ToString() =>
            Message;
    }

    public abstract class ParseError
    {
        public string Input { get; }

        /// <summary>Позиция во вводе, к которой относится ошибка.</summary>
        public abstract int Position { get; }

        private protected ParseError(string input) =>
            Input = input;

        /// <summary>Многострочное описание: что произошло, где (с указателем под вводом) и почему — с техническими именами.</summary>
        public string Message => Format(DisplayNames.Technical);

        /// <summary>То же, что <see cref="Message"/>, но правила, группы и типы названы через <paramref name="names"/>.</summary>
        public abstract string Format(DisplayNames names);

        public override string ToString() =>
            Message;

        private protected string Pointer(int position, int length = 1, string indent = "  ") =>
            InputPointer.Draw(Input, position, length, indent);
    }

    internal static class InputPointer
    {
        /// <summary>Ввод и строка с «^» под участком [position, position + length).</summary>
        public static string Draw(string input, int position, int length = 1, string indent = "  ")
        {
            // keep columns aligned: every character of the input takes exactly one column
            string line = new(input.Select(c => char.IsWhiteSpace(c) ? ' ' : c).ToArray());
            string marks = new string(' ', position) + new string('^', Math.Max(1, length));

            return $"{indent}{line}{Environment.NewLine}{indent}{marks}";
        }
    }

    public sealed class EmptyInputError : ParseError
    {
        public override int Position => 0;

        internal EmptyInputError(string input) : base(input) { }

        public override string Format(DisplayNames names) =>
            "Input is empty.";
    }

    /// <summary>Текст в какой-то позиции не подходит ни под одно продолжение.</summary>
    public sealed class SyntaxError : ParseError
    {
        public override int Position { get; }

        /// <summary>Правило или группа, которой должен был соответствовать ввод.</summary>
        public string Start { get; }

        /// <summary>Что ожидалось в <see cref="Position"/> и какими правилами.</summary>
        public IReadOnlyList<ExpectedTerminal> Expected { get; }

        /// <summary>
        /// Конец самого длинного начала ввода, которое целиком читается как стартовое правило, или -1.
        /// </summary>
        public int ReadablePrefixEnd { get; }

        internal SyntaxError(string input, string start, int position, IReadOnlyList<ExpectedTerminal> expected,
            int readablePrefixEnd) : base(input)
        {
            Start = start;
            Position = position;
            Expected = expected;
            ReadablePrefixEnd = readablePrefixEnd;
        }

        public override string Format(DisplayNames names)
        {
            string found = Position >= Input.Length ? "end of input" : $"'{Input[Position]}'";
            StringBuilder builder = new();

            builder.AppendLine($"Unexpected {found} at position {Position}:");
            builder.Append(Pointer(Position));

            if (Expected.Count > 0)
            {
                builder.AppendLine();
                builder.Append($"Expected:\n{string.Join(",\n", Expected.Select(x => x.Format(names)))}.");
            }

            if (ReadablePrefixEnd > 0)
            {
                builder.AppendLine();
                builder.Append(
                    $"'{Input.Substring(0, ReadablePrefixEnd).Trim()}' alone reads as '{names.Of(Start)}', " +
                    $"but '{Input.Substring(ReadablePrefixEnd).Trim()}' after it doesn't fit.");
            }

            return builder.ToString();
        }
    }

    /// <summary>
    /// Ввод можно было бы продолжить, но то, чем он кончается, само по себе стоять здесь не может — только начинать
    /// что-то длиннее: в «5 + true» true годится для сложения лишь как начало «true ? 1».
    /// </summary>
    public sealed class DeadEndError : ParseError
    {
        public override int Position { get; }

        public int Length => Input.TrimEnd().Length - Position;

        /// <summary>Правило или группа, которой должен был соответствовать ввод.</summary>
        public string Start { get; }

        /// <summary>Правило, которым читается конец ввода.</summary>
        public string Rule { get; }

        internal DeadEndError(string input, string start, int position, string rule) : base(input)
        {
            Start = start;
            Position = position;
            Rule = rule;
        }

        public override string Format(DisplayNames names) =>
            $"'{Input.Substring(Position).Trim()}' ({names.Of(Rule)}) can't stand here by itself, " +
            $"it can only begin something longer:{Environment.NewLine}{Pointer(Position, Length)}";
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

        public string Format(DisplayNames names) =>
            $"{string.Join(", ", WantedBy.Select(names.Of).Distinct())} ({Description})";

        public override string ToString() =>
            Format(DisplayNames.Technical);
    }

    /// <summary>Ввод распознаётся, но каждое его прочтение нарушает какое-то отношение грамматики.</summary>
    public sealed class RelationError : ParseError
    {
        public override int Position => Readings.Count > 0 ? Readings[0].Child.Position : 0;

        /// <summary>Правило или группа, которой должен был соответствовать ввод.</summary>
        public string Start { get; }

        /// <summary>Отброшенные прочтения (не больше нескольких) с первым нарушением в каждом.</summary>
        public IReadOnlyList<RejectedReading> Readings { get; }

        internal RelationError(string input, string start, IReadOnlyList<RejectedReading> readings) : base(input)
        {
            Start = start;
            Readings = readings;
        }

        public override string Format(DisplayNames names)
        {
            StringBuilder builder = new();
            builder.Append($"'{Input.Trim()}' reads as '{names.Of(Start)}' only in ways forbidden by the grammar relations:");

            foreach (RejectedReading reading in Readings)
            {
                builder.AppendLine();
                builder.AppendLine($"  {reading.Tree}");
                builder.AppendLine($"    '{reading.Child.Text}' can't be here: {reading.Violation.Format(names)}");
                builder.Append(Pointer(reading.Child.Position, reading.Child.Length, "    "));
            }

            return builder.ToString();
        }
    }

    public sealed class RejectedReading
    {
        public SyntaxNode Tree { get; }

        public RuleNode Parent { get; }

        public SyntaxNode Child { get; }

        /// <summary>Какое отношение нарушено.</summary>
        public RelationViolation Violation { get; }

        /// <summary>Объяснение нарушения с техническими именами.</summary>
        public string Reason => Violation.ToString();

        internal RejectedReading(SyntaxNode tree, RuleNode parent, SyntaxNode child, RelationViolation violation)
        {
            Tree = tree;
            Parent = parent;
            Child = child;
            Violation = violation;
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
