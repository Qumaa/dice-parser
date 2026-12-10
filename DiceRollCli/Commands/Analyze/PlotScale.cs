using System.Collections.Generic;
using System.Linq;

namespace DiceRoll
{
    /// <summary>Шкала под столбцами: «|---+---|---+---|» и подписи процентов над её делениями.</summary>
    internal static class PlotScale
    {
        // the scale needs room for its separators: 5 major and 4 minor
        public const int MinLength = 9;

        public static string Create(int length, int segments, int segmentSeparators)
        {
            char[] result = new char[length];

            int majorSeparatorsCount = segments + 1;
            int minorSeparatorsCount = segments * segmentSeparators;

            int totalSeparators = majorSeparatorsCount + minorSeparatorsCount;
            int freeSpace = length - totalSeparators;

            int baseBlockSize = freeSpace / segments;
            int remainder = freeSpace % segments;

            int index = 0;

            for (int i = 0; i < segments; i++)
            {
                result[index++] = '|';

                if (index >= length)
                    goto end;

                int currentBlockSize = baseBlockSize + (i < remainder ? 1 : 0);

                int smallBlockSize = currentBlockSize / (segmentSeparators + 1);
                int smallRemainder = currentBlockSize % (segmentSeparators + 1);

                for (int j = 0; j < segmentSeparators + 1; j++)
                {
                    int size = smallBlockSize + (j < smallRemainder ? 1 : 0);

                    for (int k = 0; k < size; k++)
                    {
                        result[index++] = '-';

                        if (index >= length)
                            goto end;
                    }

                    if (j < segmentSeparators)
                    {
                        result[index++] = '+';

                        if (index >= length)
                            goto end;
                    }
                }
            }

            end:
            result[^1] = '|';
            return new string(result);
        }

        public static string Labels(string scale, double max)
        {
            const string format = "0.#%";

            char[] result = new char[scale.Length];

            List<int> separatorIndices = new();

            for (int i = 0; i < scale.Length; i++)
            {
                result[i] = ' ';

                if (scale[i] == '|')
                    separatorIndices.Add(i);
            }

            int first = separatorIndices.First();
            int last = separatorIndices.Last();

            for (int i = 0; i < separatorIndices.Count; i++)
            {
                int pos = separatorIndices[i];

                double ratio = (double)(pos - first) / (last - first);
                double value = ratio * max;

                string text = value.ToString(format);

                int startIndex;

                if (i == 0)
                {
                    startIndex = pos;
                }
                else if (i == separatorIndices.Count - 1)
                {
                    startIndex = pos - text.Length + 1;
                }
                else
                {
                    int half = text.Length / 2;
                    bool even = text.Length % 2 is 0;

                    startIndex = pos - half;

                    if (even)
                        startIndex++;
                }

                for (int j = 0; j < text.Length; j++)
                {
                    int idx = startIndex + j;
                    if (idx >= 0 && idx < result.Length)
                        result[idx] = text[j];
                }
            }

            return new string(result);
        }
    }
}
