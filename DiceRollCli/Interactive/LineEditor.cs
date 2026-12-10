using System;
using System.Collections.Generic;
using System.Text;

namespace DiceRoll.Interactive
{
    /// <summary>Набираемая строка и курсор в ней.</summary>
    internal sealed class LineEditor
    {
        private readonly StringBuilder _text = new();

        public string Text => _text.ToString();

        public int Cursor { get; private set; }

        public void Insert(char c)
        {
            _text.Insert(Cursor, c);
            Cursor++;
        }

        public void Backspace()
        {
            if (Cursor is 0)
                return;

            _text.Remove(Cursor - 1, 1);
            Cursor--;
        }

        public void Delete()
        {
            if (Cursor < _text.Length)
                _text.Remove(Cursor, 1);
        }

        public void Left()
        {
            if (Cursor > 0)
                Cursor--;
        }

        public void Right()
        {
            if (Cursor < _text.Length)
                Cursor++;
        }

        /// <summary>Курсор на место <paramref name="position"/>; за концом текста — в конец.</summary>
        public void MoveTo(int position) =>
            Cursor = Math.Clamp(position, 0, _text.Length);

        public void Home() =>
            Cursor = 0;

        public void End() =>
            Cursor = _text.Length;

        /// <summary>К началу слова слева, как Ctrl+← в большинстве редакторов.</summary>
        public void WordLeft()
        {
            while (Cursor > 0 && _text[Cursor - 1] == ' ')
                Cursor--;

            while (Cursor > 0 && _text[Cursor - 1] != ' ')
                Cursor--;
        }

        /// <summary>К началу следующего слова.</summary>
        public void WordRight()
        {
            while (Cursor < _text.Length && _text[Cursor] != ' ')
                Cursor++;

            while (Cursor < _text.Length && _text[Cursor] == ' ')
                Cursor++;
        }

        /// <summary>Заменяет участок [<paramref name="from"/>, <paramref name="to"/>) на <paramref name="text"/>; курсор — после него.</summary>
        public void ReplaceRange(int from, int to, string text)
        {
            _text.Remove(from, to - from).Insert(from, text);
            Cursor = from + text.Length;
        }

        public void Replace(string text) =>
            Replace(text, text.Length);

        /// <summary>Вся строка и курсор в ней, например из поля ввода, которое редактирует сама система.</summary>
        public void Replace(string text, int cursor)
        {
            _text.Clear().Append(text);
            Cursor = Math.Clamp(cursor, 0, text.Length);
        }

        public void Clear() =>
            Replace(string.Empty);
    }

    /// <summary>
    /// Ранее введённые строки для ↑/↓. Недописанная строка запоминается, когда начинается листание,
    /// и возвращается, когда оно доходит обратно до конца.
    /// </summary>
    internal sealed class InputHistory
    {
        private readonly List<string> _lines = new();

        private int _position;
        private string _draft = string.Empty;

        public void Add(string line)
        {
            if (!string.IsNullOrWhiteSpace(line) && (_lines.Count is 0 || _lines[^1] != line))
                _lines.Add(line);

            _position = _lines.Count;
            _draft = string.Empty;
        }

        public bool TryPrevious(string current, out string line)
        {
            if (_position is 0)
            {
                line = current;
                return false;
            }

            if (_position == _lines.Count)
                _draft = current;

            _position--;
            line = _lines[_position];
            return true;
        }

        public bool TryNext(out string line)
        {
            if (_position >= _lines.Count)
            {
                line = _draft;
                return false;
            }

            _position++;
            line = _position == _lines.Count ? _draft : _lines[_position];
            return true;
        }
    }
}
