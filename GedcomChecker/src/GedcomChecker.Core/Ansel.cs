using System.Text;

namespace GedcomChecker.Core;

internal static class Ansel
{
    internal static string Decode(ReadOnlySpan<byte> bytes)
    {
        var text = new StringBuilder(bytes.Length);
        var accents = new List<char>();
        foreach (var value in bytes)
        {
            var accent = value switch
            {
                0xe0 => '\u0309', 0xe1 => '\u0300', 0xe2 => '\u0301', 0xe3 => '\u0302',
                0xe4 => '\u0303', 0xe5 => '\u0304', 0xe6 => '\u0306', 0xe7 => '\u0307',
                0xe8 => '\u0308', 0xe9 => '\u030c', 0xea => '\u030a', 0xeb => '\u0361',
                0xec => '\u0000', 0xed => '\u0315', 0xee => '\u030b', 0xef => '\u0310',
                0xf0 => '\u0327', 0xf1 => '\u0328', 0xf2 => '\u0323', 0xf3 => '\u0324',
                0xf4 => '\u0325', 0xf5 => '\u0333', 0xf6 => '\u0332', 0xf7 => '\u0326',
                0xf8 => '\u031c', 0xf9 => '\u032e', 0xfa => '\u0360', 0xfb => '\u0000',
                0xfe => '\u0313', _ => '\uffff'
            };
            if (accent != '\uffff')
            {
                if (accent != '\0')
                    accents.Add(accent);
                continue;
            }
            text.Append(value switch
            {
                < 128 => (char)value,
                0x88 => '\u0098', 0x89 => '\u009c', 0x8d => '\u200d', 0x8e => '\u200c',
                0xa1 => 'Ł', 0xa2 => 'Ø', 0xa3 => 'Đ', 0xa4 => 'Þ', 0xa5 => 'Æ',
                0xa6 => 'Œ', 0xa7 => 'ʹ', 0xa8 => '·', 0xa9 => '♭', 0xaa => '®',
                0xab => '±', 0xac => 'Ơ', 0xad => 'Ư', 0xae => 'ʼ', 0xb0 => 'ʻ',
                0xb1 => 'ł', 0xb2 => 'ø', 0xb3 => 'đ', 0xb4 => 'þ', 0xb5 => 'æ',
                0xb6 => 'œ', 0xb7 => 'ʺ', 0xb8 => 'ı', 0xb9 => '£', 0xba => 'ð',
                0xbc => 'ơ', 0xbd => 'ư', 0xc0 => '°', 0xc1 => 'ℓ', 0xc2 => '℗',
                0xc3 => '©', 0xc4 => '♯', 0xc5 => '¿', 0xc6 => '¡', 0xcd => 'e',
                0xce => 'o', 0xcf => 'ß', _ => '\ufffd'
            });
            for (var i = accents.Count - 1; i >= 0; i--)
                text.Append(accents[i]);
            accents.Clear();
        }
        if (accents.Count > 0)
            text.Append('\ufffd');
        return text.ToString().Normalize();
    }
}
