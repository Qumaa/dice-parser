using System;
using System.Collections.Generic;
using System.IO;
using DiceRoll.Rendering;

namespace DiceRoll.Interactive
{
    /// <summary>Весь экран: по строке на каждый ряд окна (не шире окна) и место курсора.</summary>
    internal sealed class Frame
    {
        public ScreenSize Size { get; }

        public IReadOnlyList<Line> Rows { get; }

        public CursorPosition Cursor { get; }

        public Frame(ScreenSize size, IReadOnlyList<Line> rows, CursorPosition cursor)
        {
            Size = size;
            Rows = rows;
            Cursor = cursor;
        }
    }

    /// <summary>
    /// Рисует кадры, переписывая только изменившиеся ряды, чтобы экран не мерцал. После смены размера окна
    /// терминал мог переразбить старое содержимое, поэтому экран очищается и рисуется заново.
    /// </summary>
    internal sealed class FrameWriter
    {
        private const string Csi = "\u001b[";
        private const string HideCursor = Csi + "?25l";
        private const string ShowCursor = Csi + "?25h";
        private const string ClearScreen = Csi + "2J";
        private const string ClearToLineEnd = Csi + "K";

        private readonly TextWriter _output;
        private readonly SpanFormat _format;

        private IReadOnlyList<Line> _drawn = Array.Empty<Line>();
        private ScreenSize _drawnSize = new(0, 0);

        public FrameWriter(TextWriter output, SpanFormat format)
        {
            _output = output;
            _format = format;
        }

        public void Draw(Frame frame)
        {
            _output.Write(HideCursor);

            if (frame.Size != _drawnSize)
            {
                _output.Write(ClearScreen);
                _drawn = Array.Empty<Line>();
            }

            for (int row = 0; row < frame.Rows.Count; row++)
                if (row >= _drawn.Count || !frame.Rows[row].SameAs(_drawn[row]))
                    DrawRow(row, frame.Rows[row], frame.Size.Width);

            MoveTo(frame.Cursor.Row, frame.Cursor.Column);
            _output.Write(ShowCursor);
            _output.Flush();

            _drawn = frame.Rows;
            _drawnSize = frame.Size;
        }

        private void DrawRow(int row, Line line, int width)
        {
            MoveTo(row, 0);

            foreach (Span span in line.Spans)
                _format.Write(_output, span);

            // a full row leaves the cursor on its last cell, and clearing from there would erase that cell
            if (line.Width < width)
                _output.Write(ClearToLineEnd);
        }

        private void MoveTo(int row, int column) =>
            _output.Write($"{Csi}{row + 1};{column + 1}H");
    }
}
