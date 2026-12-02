using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine.TextCore;

// Builds accented letters the font doesn't have, like the ă in Drăgul, out of letters and accents it does have:
// the plain letter with the accent drawn over it. Letters the font has, and ones it can't build, are left alone.
public static class AccentFallback
{
    // Combining accent (what a letter splits into) to the stand-alone accent drawn in its place.
    private static readonly Dictionary<char, char> SpacingAccents = new Dictionary<char, char>
    {
        { '̀', '`' },
        { '́', '´' },
        { '̂', '^' },
        { '̃', '~' },
        { '̆', '˘' },
        { '̈', '¨' },
        { '̌', 'ˇ' },
    };

    public static string Compose(string text, TMP_FontAsset font)
    {
        if (font == null || string.IsNullOrEmpty(text)) return text;

        StringBuilder result = null;
        for (int i = 0; i < text.Length; i++)
        {
            char letter = text[i];
            string built = letter < 128 || Has(font, letter) ? null : Build(letter, font);
            if (built == null)
            {
                result?.Append(letter);
                continue;
            }

            result ??= new StringBuilder(text, 0, i, text.Length + 32);
            result.Append(built);
        }
        return result != null ? result.ToString() : text;
    }

    // The letter, then a step back to centre the accent over it, the accent (raised for capitals), and a step
    // forward to where the next letter starts.
    private static string Build(char letter, TMP_FontAsset font)
    {
        string parts = letter.ToString().Normalize(NormalizationForm.FormD);
        if (parts.Length != 2 || !SpacingAccents.TryGetValue(parts[1], out char accent)) return null;

        char plain = parts[0];
        if (!Has(font, plain) || !Has(font, accent)) return null;

        float letterWidth = Advance(font, plain);
        float accentWidth = Advance(font, accent);
        float back = (letterWidth + accentWidth) * 0.5f;
        float forward = (letterWidth - accentWidth) * 0.5f;

        var built = new StringBuilder();
        built.Append(plain);
        built.Append(Space(-back));
        if (char.IsUpper(plain))
        {
            FaceInfo face = font.faceInfo;
            float raise = (face.capLine - face.meanLine) / face.pointSize;
            built.Append($"<voffset={raise.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}em>{accent}</voffset>");
        }
        else
        {
            built.Append(accent);
        }
        built.Append(Space(forward));
        return built.ToString();
    }

    private static string Space(float em)
    {
        return $"<space={em.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}em>";
    }

    // A dynamic font adds a character from its source font the first time it's asked for.
    private static bool Has(TMP_FontAsset font, char character)
    {
        return font.HasCharacter(character, false, true);
    }

    private static float Advance(TMP_FontAsset font, char character)
    {
        if (!font.characterLookupTable.TryGetValue(character, out TMP_Character found) || found.glyph == null) return 0f;
        return found.glyph.metrics.horizontalAdvance / font.faceInfo.pointSize;
    }
}
