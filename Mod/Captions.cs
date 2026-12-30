// SPDX-License-Identifier: GPL-3.0-only
using System.Text;
using System.Globalization;
namespace Island;

public sealed partial class Overlay
{
    // Clean labels at the final display boundary. Protocol values, file names,
    // numbers and game IDs must remain unchanged for save and network checks.
    internal static string Caption(string value, bool chinese)
    {
        StringBuilder? output = null;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool digitAfter = i + 1 < value.Length && char.IsDigit(value[i + 1]);
            bool numeric = c == '.' && i > 0 && char.IsDigit(value[i - 1]) &&
                (digitAfter || i + 1 == value.Length);
            bool pair = char.IsSurrogatePair(value, i);
            bool keep = numeric || (pair ? char.IsLetterOrDigit(value, i) : char.IsLetterOrDigit(c)) ||
                c == ' ' || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
            if (keep)
            {
                if (pair)
                    output?.Append(value, i, 2);
                else
                    output?.Append(c);
            }
            else
            {
                output ??= new StringBuilder(value.Length + 12).Append(value, 0, i);
                if (pair) ++i;
                if (c == '%' && i > 0 && char.IsDigit(value[i - 1]))
                {
                    if (chinese)
                    {
                        int begin = output.Length;
                        while (begin > 0 && (char.IsDigit(output[begin - 1]) || output[begin - 1] == '.')) begin--;
                        output.Insert(begin, "百分之");
                    }
                    else output.Append(" percent");
                }
                else if (c == '-' && digitAfter)
                    output.Append(chinese ? "负" : "minus ");
                else if (c == '+' && digitAfter)
                    output.Append(chinese ? "正" : "plus ");
                else if (output.Length > 0 && output[output.Length - 1] != ' ' && i + 1 < value.Length && value[i + 1] != ' ')
                    output.Append(' ');
                else if (output.Length > 0 && output[output.Length - 1] == ' ' && i + 1 < value.Length && value[i + 1] == ' ')
                    ++i;
                continue;
            }
            if (pair) ++i;
        }
        string result = output == null ? value : output.ToString().Trim();
        return string.IsNullOrWhiteSpace(result) ? (chinese ? "无" : "None") : result;
    }

    string Render(string text) => Caption(TextOf(text), zh);
    string Seat(int slot) => T("Seat ", "队员 ") + slot;
    string PageCount(int number, int pages) => number + T(" of ", " 共 ") + pages;
}
